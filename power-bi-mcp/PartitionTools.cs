using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class PartitionTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<PartitionTools> _log;

    public PartitionTools(IConfiguration cfg, ILogger<PartitionTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Partitions ──────────────────────────────────────────────────────

    [McpServerTool, Description("List all partitions in a table.")]
    public async Task<string> ListPartitions(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var partitions = table.Partitions.Cast<Partition>().Select(p => new
        {
            name          = p.Name,
            sourceType    = p.SourceType.ToString(),
            mode          = p.Mode.ToString(),
            state         = p.State.ToString(),
            description   = p.Description,
            refreshedTime = p.RefreshedTime,
            modifiedTime  = p.ModifiedTime,
            expression    = GetExpression(p)
        });

        return Serialize(new { tableName, partitions });
    }

    // ── Get Partition ────────────────────────────────────────────────────────

    [McpServerTool, Description("Get details of a specific partition in a table.")]
    public async Task<string> GetPartition(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Partition name")] string partitionName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var p = table.Partitions.Find(partitionName)
            ?? throw new Exception($"Partition '{partitionName}' not found in table '{tableName}'.");

        return Serialize(new
        {
            name          = p.Name,
            sourceType    = p.SourceType.ToString(),
            mode          = p.Mode.ToString(),
            state         = p.State.ToString(),
            description   = p.Description,
            expression    = GetExpression(p),
            refreshedTime = p.RefreshedTime,
            modifiedTime  = p.ModifiedTime,
            errorMessage  = p.ErrorMessage
        });
    }

    // ── Create Partition ─────────────────────────────────────────────────────

    [McpServerTool, Description("Create a new M (Power Query) partition in a table.")]
    public async Task<string> CreatePartition(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Partition name")] string partitionName,
        [Description("M (Power Query) expression for the partition")] string mExpression,
        [Description("Optional description")] string description = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.Partitions.Find(partitionName) != null)
            throw new Exception($"Partition '{partitionName}' already exists in table '{tableName}'.");

        var partition = new Partition
        {
            Name        = partitionName,
            Description = description,
            Source      = new MPartitionSource { Expression = mExpression }
        };

        table.Partitions.Add(partition);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Partition '{partitionName}' created in table '{tableName}'.",
            partitionName,
            tableName,
            sourceType    = partition.SourceType.ToString()
        });
    }

    // ── Update Partition ─────────────────────────────────────────────────────

    [McpServerTool, Description("Update the M expression and/or description of an existing partition.")]
    public async Task<string> UpdatePartition(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Partition name")] string partitionName,
        [Description("New M (Power Query) expression (leave empty to keep current)")] string mExpression = "",
        [Description("New description (leave empty to keep current)")] string description = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var p = table.Partitions.Find(partitionName)
            ?? throw new Exception($"Partition '{partitionName}' not found in table '{tableName}'.");

        if (!string.IsNullOrWhiteSpace(mExpression))
        {
            if (p.SourceType != PartitionSourceType.M)
                throw new Exception($"Partition '{partitionName}' is not an M partition (type: {p.SourceType}). Only M partitions can be updated via this tool.");

            ((MPartitionSource)p.Source).Expression = mExpression;
        }

        if (!string.IsNullOrWhiteSpace(description))
            p.Description = description;

        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Partition '{partitionName}' updated.",
            partitionName,
            tableName,
            expression    = GetExpression(p),
            description   = p.Description
        });
    }

    // ── Rename Partition ─────────────────────────────────────────────────────

    [McpServerTool, Description("Rename an existing partition in a table.")]
    public async Task<string> RenamePartition(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Current partition name")] string partitionName,
        [Description("New partition name")] string newPartitionName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var p = table.Partitions.Find(partitionName)
            ?? throw new Exception($"Partition '{partitionName}' not found in table '{tableName}'.");

        if (table.Partitions.Find(newPartitionName) != null)
            throw new Exception($"A partition named '{newPartitionName}' already exists in table '{tableName}'.");

        p.Name = newPartitionName;
        db.Model.SaveChanges();

        return Serialize(new
        {
            message          = $"Partition renamed from '{partitionName}' to '{newPartitionName}'.",
            oldPartitionName = partitionName,
            newPartitionName,
            tableName
        });
    }

    // ── Delete Partition ─────────────────────────────────────────────────────

    [McpServerTool, Description("Delete a partition from a table. Cannot delete the last remaining partition.")]
    public async Task<string> DeletePartition(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Partition name")] string partitionName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.Partitions.Count <= 1)
            throw new Exception($"Cannot delete the only remaining partition in table '{tableName}'. A table must have at least one partition.");

        var p = table.Partitions.Find(partitionName)
            ?? throw new Exception($"Partition '{partitionName}' not found in table '{tableName}'.");

        p.RequestRefresh(RefreshType.ClearValues);
        table.Partitions.Remove(p);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Partition '{partitionName}' deleted from table '{tableName}'.",
            partitionName,
            tableName,
            remainingPartitions = table.Partitions.Count
        });
    }

    // ── Refresh Partition ────────────────────────────────────────────────────

    [McpServerTool, Description("Refresh (process) a specific partition in a table. RefreshType: Full, ClearValues, Calculate, DataOnly, Automatic, Add.")]
    public async Task<string> RefreshPartition(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Partition name")] string partitionName,
        [Description("Refresh type: Full, ClearValues, Calculate, DataOnly, Automatic, Add")] string refreshType = "Full")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var p = table.Partitions.Find(partitionName)
            ?? throw new Exception($"Partition '{partitionName}' not found in table '{tableName}'.");

        if (!Enum.TryParse<RefreshType>(refreshType, ignoreCase: true, out var parsedRefreshType))
            throw new Exception($"Invalid refresh type '{refreshType}'. Valid values: Full, ClearValues, Calculate, DataOnly, Automatic, Add.");

        p.RequestRefresh(parsedRefreshType);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Partition '{partitionName}' in table '{tableName}' refreshed ({parsedRefreshType}).",
            partitionName,
            tableName,
            refreshType   = parsedRefreshType.ToString(),
            state         = p.State.ToString(),
            refreshedTime = p.RefreshedTime
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string? GetExpression(Partition p) => p.SourceType switch
    {
        PartitionSourceType.M          => (p.Source as MPartitionSource)?.Expression,
        PartitionSourceType.Calculated => (p.Source as CalculatedPartitionSource)?.Expression,
        PartitionSourceType.Query      => (p.Source as QueryPartitionSource)?.Query,
        _                              => null
    };

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}