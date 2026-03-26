using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class FunctionTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<FunctionTools> _log;

    public FunctionTools(IConfiguration cfg, ILogger<FunctionTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Functions ───────────────────────────────────────────────────────

    [McpServerTool, Description("List all DAX user-defined functions (UDFs) in the model. Requires compatibility level 1702+.")]
    public async Task<string> ListFunctions(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);

        var functions = db.Model.Functions.Cast<ModelFunction>().Select(f => new
        {
            name        = f.Name,
            description = f.Description,
            expression  = f.Expression
        });

        return Serialize(new
        {
            compatibilityLevel = db.CompatibilityLevel,
            functions
        });
    }

    // ── Get Function ─────────────────────────────────────────────────────────

    [McpServerTool, Description("Get details of a specific DAX user-defined function by name.")]
    public async Task<string> GetFunction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Function name")] string functionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);

        var fn = db.Model.Functions.Find(functionName)
            ?? throw new Exception($"Function '{functionName}' not found.");

        return Serialize(new
        {
            name        = fn.Name,
            description = fn.Description,
            expression  = fn.Expression
        });
    }

    // ── Create Function ──────────────────────────────────────────────────────

    [McpServerTool, Description(
        "Create a new DAX user-defined function. The expression must be the full function signature plus body, " +
        "e.g. '( amount: NUMERIC ) => amount * 1.1' or '( x: NUMERIC, y: NUMERIC ) => x + y'. " +
        "Naming rules: alphanumeric, underscores, and dots only — no spaces or special characters. " +
        "Requires model compatibility level 1702+.")]
    public async Task<string> CreateFunction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Function name (alphanumeric, underscores, dots only — no spaces)")] string functionName,
        [Description("Full DAX function expression including signature and body, e.g. '( amount: NUMERIC ) => amount * 1.1'")] string expression,
        [Description("Optional description")] string description = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);
        ValidateFunctionName(functionName);

        if (db.Model.Functions.Find(functionName) != null)
            throw new Exception($"Function '{functionName}' already exists.");

        var fn = new ModelFunction
        {
            Name        = functionName,
            Expression  = expression,
            Description = description
        };

        db.Model.Functions.Add(fn);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message      = $"Function '{functionName}' created.",
            functionName,
            expression,
            description
        });
    }

    // ── Update Function ──────────────────────────────────────────────────────

    [McpServerTool, Description("Update the expression and/or description of an existing DAX user-defined function.")]
    public async Task<string> UpdateFunction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Function name")] string functionName,
        [Description("New full DAX function expression including signature (leave empty to keep current)")] string expression = "",
        [Description("New description (leave empty to keep current)")] string description = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);

        var fn = db.Model.Functions.Find(functionName)
            ?? throw new Exception($"Function '{functionName}' not found.");

        if (!string.IsNullOrWhiteSpace(expression))  fn.Expression  = expression;
        if (!string.IsNullOrWhiteSpace(description)) fn.Description = description;

        db.Model.SaveChanges();

        return Serialize(new
        {
            message      = $"Function '{functionName}' updated.",
            functionName,
            expression   = fn.Expression,
            description  = fn.Description
        });
    }

    // ── Rename Function ──────────────────────────────────────────────────────

    [McpServerTool, Description("Rename an existing DAX user-defined function. Note: any measures or columns calling the old name will need to be updated manually.")]
    public async Task<string> RenameFunction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Current function name")] string functionName,
        [Description("New function name")] string newFunctionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);
        ValidateFunctionName(newFunctionName);

        var fn = db.Model.Functions.Find(functionName)
            ?? throw new Exception($"Function '{functionName}' not found.");

        if (db.Model.Functions.Find(newFunctionName) != null)
            throw new Exception($"A function named '{newFunctionName}' already exists.");

        // Scan measures and calculated columns for references to the old name
        var callers = FindCallers(db, functionName);

        fn.Name = newFunctionName;
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Function renamed from '{functionName}' to '{newFunctionName}'.",
            oldFunctionName = functionName,
            newFunctionName,
            warning         = callers.Count > 0
                ? $"{callers.Count} DAX expression(s) still reference '{functionName}' by old name and must be updated manually."
                : null,
            callers         = callers.Count > 0 ? callers : null
        });
    }

    // ── Delete Function ──────────────────────────────────────────────────────

    [McpServerTool, Description("Delete a DAX user-defined function from the model. Checks for callers first.")]
    public async Task<string> DeleteFunction(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Function name")] string functionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);

        var fn = db.Model.Functions.Find(functionName)
            ?? throw new Exception($"Function '{functionName}' not found.");

        var callers = FindCallers(db, functionName);

        db.Model.Functions.Remove(fn);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message      = $"Function '{functionName}' deleted.",
            functionName,
            warning      = callers.Count > 0
                ? $"{callers.Count} DAX expression(s) referenced '{functionName}' and will now be broken."
                : null,
            callers      = callers.Count > 0 ? callers : null
        });
    }

    // ── Get Function Callers ─────────────────────────────────────────────────

    [McpServerTool, Description("Find all measures, calculated columns, and other functions that reference a given DAX user-defined function by name.")]
    public async Task<string> GetFunctionCallers(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Function name to search for")] string functionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        EnsureUdfCompatibility(db);

        _ = db.Model.Functions.Find(functionName)
            ?? throw new Exception($"Function '{functionName}' not found.");

        var callers = FindCallers(db, functionName);

        return Serialize(new
        {
            functionName,
            callerCount = callers.Count,
            callers
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void EnsureUdfCompatibility(Database db)
    {
        if (db.CompatibilityLevel < 1702)
            throw new Exception(
                $"DAX user-defined functions require compatibility level 1702 or higher. " +
                $"Current level: {db.CompatibilityLevel}.");
    }

    private static void ValidateFunctionName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new Exception("Function name cannot be empty.");

        if (name.StartsWith('.') || name.EndsWith('.') || name.Contains(".."))
            throw new Exception("Function name cannot start or end with a period, or contain consecutive periods.");

        foreach (var ch in name)
        {
            if (!char.IsLetterOrDigit(ch) && ch != '_' && ch != '.')
                throw new Exception(
                    $"Invalid character '{ch}' in function name '{name}'. " +
                    "Only alphanumeric characters, underscores, and dots are allowed.");
        }
    }

    private static List<object> FindCallers(Database db, string functionName)
    {
        var callers = new List<object>();

        foreach (var table in db.Model.Tables.Cast<Table>())
        {
            // Measures
            foreach (var m in table.Measures.Cast<Measure>())
            {
                if (m.Expression?.Contains(functionName, StringComparison.OrdinalIgnoreCase) == true)
                    callers.Add(new { type = "measure", table = table.Name, name = m.Name });
            }

            // Calculated columns
            foreach (var col in table.Columns.Cast<Column>()
                .Where(c => c.Type == ColumnType.Calculated))
            {
                var calcCol = (CalculatedColumn)col;
                if (calcCol.Expression?.Contains(functionName, StringComparison.OrdinalIgnoreCase) == true)
                    callers.Add(new { type = "calculatedColumn", table = table.Name, name = col.Name });
            }
        }

        // Other functions that call this one
        foreach (var fn in db.Model.Functions.Cast<ModelFunction>()
            .Where(f => f.Name != functionName))
        {
            if (fn.Expression?.Contains(functionName, StringComparison.OrdinalIgnoreCase) == true)
                callers.Add(new { type = "function", table = (string?)null, name = fn.Name });
        }

        return callers;
    }

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}