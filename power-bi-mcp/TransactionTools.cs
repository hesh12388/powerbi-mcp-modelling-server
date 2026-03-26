using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class TransactionTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<TransactionTools> _log;

    public TransactionTools(IConfiguration cfg, ILogger<TransactionTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── Get Transaction Status ───────────────────────────────────────────────

    [McpServerTool, Description("Get the current transaction status for the server session connected to this dataset.")]
    public async Task<string> GetTransactionStatus(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server
            ?? throw new Exception("Could not resolve server from database.");

        return Serialize(new
        {
            connected              = server.Connected,
            transactionReferenceCount = server.TransactionCount,
            hasActiveTransaction   = server.TransactionCount > 0,
            sessionId              = server.SessionID,
            serverVersion          = server.ProductVersion
        });
    }

    // ── Begin Transaction ────────────────────────────────────────────────────

    [McpServerTool, Description(
        "Begin an explicit transaction on the current server session. " +
        "All subsequent model changes will be batched until CommitTransaction or RollbackTransaction is called. " +
        "Each BeginTransaction increments the reference count by one.")]
    public async Task<string> BeginTransaction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server
            ?? throw new Exception("Could not resolve server from database.");

        server.BeginTransaction();

        return Serialize(new
        {
            message                   = "Transaction begun.",
            transactionReferenceCount = server.TransactionCount,
            hasActiveTransaction      = server.TransactionCount > 0
        });
    }

    // ── Commit Transaction ───────────────────────────────────────────────────

    [McpServerTool, Description(
        "Commit the active transaction. Each CommitTransaction decrements the reference count by one. " +
        "The transaction is fully committed when the reference count reaches zero.")]
    public async Task<string> CommitTransaction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server
            ?? throw new Exception("Could not resolve server from database.");

        if (server.TransactionCount == 0)
            throw new Exception(
                "No active transaction to commit. Call BeginTransaction first.");

        server.CommitTransaction();

        return Serialize(new
        {
            message                   = "Transaction committed.",
            transactionReferenceCount = server.TransactionCount,
            hasActiveTransaction      = server.TransactionCount > 0
        });
    }

    // ── Rollback Transaction ─────────────────────────────────────────────────

    [McpServerTool, Description(
        "Roll back the active transaction regardless of the reference count. " +
        "Resets the reference count to zero and syncs the local model tree with the server state.")]
    public async Task<string> RollbackTransaction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server
            ?? throw new Exception("Could not resolve server from database.");

        if (server.TransactionCount == 0)
            throw new Exception(
                "No active transaction to roll back. Call BeginTransaction first.");

        server.RollbackTransaction();

        // AMO 19.61.1.4+ requires a full DB refresh after rollback to resync
        // the local TOM tree with server state
        db.Refresh(true);

        return Serialize(new
        {
            message                   = "Transaction rolled back and local model synced.",
            transactionReferenceCount = server.TransactionCount,
            hasActiveTransaction      = server.TransactionCount > 0
        });
    }

    // ── Execute In Transaction ───────────────────────────────────────────────

    [McpServerTool, Description(
        "Execute a raw XMLA command string inside an explicit transaction, then commit. " +
        "Rolls back automatically on failure. Useful for atomic batch operations.")]
    public async Task<string> ExecuteInTransaction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Raw XMLA command string to execute (will be wrapped in <Command> tags)")] string xmlaCommand)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server
            ?? throw new Exception("Could not resolve server from database.");

        server.BeginTransaction();

        try
        {
            var result = db.Model.ExecuteXmla(xmlaCommand);

            var hasErrors = result.ContainsErrors;
            if (hasErrors)
            {
                server.RollbackTransaction();
                db.Refresh(true);

                return Serialize(new
                {
                    message    = "XMLA execution failed — transaction rolled back.",
                    success    = false,
                    hasErrors,
                    messages   = result.ToString()
                });
            }

            server.CommitTransaction();

            return Serialize(new
            {
                message  = "XMLA executed and transaction committed.",
                success  = true,
                hasErrors,
                messages = result.ToString()
            });
        }
        catch (Exception ex)
        {
            if (server.TransactionCount > 0)
            {
                server.RollbackTransaction();
                db.Refresh(true);
            }

            throw new Exception($"XMLA execution failed — transaction rolled back. Error: {ex.Message}");
        }
    }

    // ── Helper ───────────────────────────────────────────────────────────────

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}