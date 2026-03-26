using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class PerspectiveTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<PerspectiveTools> _log;

    public PerspectiveTools(IConfiguration cfg, ILogger<PerspectiveTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Perspectives ────────────────────────────────────────────────────

    [McpServerTool, Description("List all perspectives defined in the model.")]
    public async Task<string> ListPerspectives(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var perspectives = db.Model.Perspectives.Cast<Perspective>().Select(p => new
        {
            name        = p.Name,
            description = p.Description,
            tableCount  = p.PerspectiveTables.Count
        });

        return Serialize(new { perspectives });
    }

    // ── Get Perspective ──────────────────────────────────────────────────────

    [McpServerTool, Description("Get full details of a perspective including all its member tables, columns, measures and hierarchies.")]
    public async Task<string> GetPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var tables = p.PerspectiveTables.Cast<PerspectiveTable>().Select(pt => new
        {
            table      = pt.Name,
            includeAll = pt.IncludeAll,
            columns    = pt.PerspectiveColumns.Cast<PerspectiveColumn>()
                           .Select(c => c.Name).ToList(),
            measures   = pt.PerspectiveMeasures.Cast<PerspectiveMeasure>()
                           .Select(m => m.Name).ToList(),
            hierarchies = pt.PerspectiveHierarchies.Cast<PerspectiveHierarchy>()
                            .Select(h => h.Name).ToList()
        });

        return Serialize(new
        {
            name        = p.Name,
            description = p.Description,
            tables
        });
    }

    // ── Create Perspective ───────────────────────────────────────────────────

    [McpServerTool, Description("Create a new empty perspective in the model.")]
    public async Task<string> CreatePerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Optional description")] string description = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        if (db.Model.Perspectives.Find(perspectiveName) != null)
            throw new Exception($"Perspective '{perspectiveName}' already exists.");

        var perspective = new Perspective
        {
            Name        = perspectiveName,
            Description = description
        };

        db.Model.Perspectives.Add(perspective);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Perspective '{perspectiveName}' created.",
            perspectiveName,
            description
        });
    }

    // ── Update Perspective ───────────────────────────────────────────────────

    [McpServerTool, Description("Update a perspective's name or description.")]
    public async Task<string> UpdatePerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("New description (leave empty to keep current)")] string description = "",
        [Description("New name (leave empty to keep current)")] string newName = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        if (!string.IsNullOrWhiteSpace(description)) p.Description = description;
        if (!string.IsNullOrWhiteSpace(newName))
        {
            if (db.Model.Perspectives.Find(newName) != null)
                throw new Exception($"A perspective named '{newName}' already exists.");
            p.Name = newName;
        }

        db.Model.SaveChanges();

        return Serialize(new
        {
            message     = $"Perspective updated.",
            name        = p.Name,
            description = p.Description
        });
    }

    // ── Delete Perspective ───────────────────────────────────────────────────

    [McpServerTool, Description("Delete a perspective from the model.")]
    public async Task<string> DeletePerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        db.Model.Perspectives.Remove(p);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Perspective '{perspectiveName}' deleted.",
            perspectiveName
        });
    }

    // ── Add Table to Perspective ─────────────────────────────────────────────

    [McpServerTool, Description("Add a table to a perspective. Use includeAll=true to automatically include all columns, measures and hierarchies from that table.")]
    public async Task<string> AddTableToPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Table name to add")] string tableName,
        [Description("If true, all columns/measures/hierarchies from this table are included automatically")] bool includeAll = true)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (p.PerspectiveTables.Find(tableName) != null)
            throw new Exception($"Table '{tableName}' is already in perspective '{perspectiveName}'.");

        var pt = new PerspectiveTable { Name = tableName, IncludeAll = includeAll };
        p.PerspectiveTables.Add(pt);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Table '{tableName}' added to perspective '{perspectiveName}'.",
            perspectiveName,
            tableName,
            includeAll
        });
    }

    // ── Remove Table from Perspective ────────────────────────────────────────

    [McpServerTool, Description("Remove a table and all its members from a perspective.")]
    public async Task<string> RemoveTableFromPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Table name to remove")] string tableName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var pt = p.PerspectiveTables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in perspective '{perspectiveName}'.");

        p.PerspectiveTables.Remove(pt);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Table '{tableName}' removed from perspective '{perspectiveName}'.",
            perspectiveName,
            tableName
        });
    }

    // ── Add Column to Perspective ────────────────────────────────────────────

    [McpServerTool, Description("Add a specific column to a perspective table. The table must already be in the perspective.")]
    public async Task<string> AddColumnToPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Table name")] string tableName,
        [Description("Column name")] string columnName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p  = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var pt = p.PerspectiveTables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in perspective '{perspectiveName}'. Add the table first.");

        // Validate column exists in model
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in model.");
        _ = table.Columns.Find(columnName)
            ?? throw new Exception($"Column '{columnName}' not found in table '{tableName}'.");

        if (pt.PerspectiveColumns.Find(columnName) != null)
            throw new Exception($"Column '{columnName}' is already in perspective '{perspectiveName}'.");

        pt.PerspectiveColumns.Add(new PerspectiveColumn { Name = columnName });
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Column '{columnName}' added to perspective '{perspectiveName}' (table '{tableName}').",
            perspectiveName,
            tableName,
            columnName
        });
    }

    // ── Add Measure to Perspective ───────────────────────────────────────────

    [McpServerTool, Description("Add a specific measure to a perspective table. The table must already be in the perspective.")]
    public async Task<string> AddMeasureToPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Table name that owns the measure")] string tableName,
        [Description("Measure name")] string measureName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p  = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var pt = p.PerspectiveTables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in perspective '{perspectiveName}'. Add the table first.");

        // Validate measure exists in model
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in model.");
        _ = table.Measures.Find(measureName)
            ?? throw new Exception($"Measure '{measureName}' not found in table '{tableName}'.");

        if (pt.PerspectiveMeasures.Find(measureName) != null)
            throw new Exception($"Measure '{measureName}' is already in perspective '{perspectiveName}'.");

        pt.PerspectiveMeasures.Add(new PerspectiveMeasure { Name = measureName });
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Measure '{measureName}' added to perspective '{perspectiveName}' (table '{tableName}').",
            perspectiveName,
            tableName,
            measureName
        });
    }

    // ── Add Hierarchy to Perspective ─────────────────────────────────────────

    [McpServerTool, Description("Add a specific hierarchy to a perspective table. The table must already be in the perspective.")]
    public async Task<string> AddHierarchyToPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Table name that owns the hierarchy")] string tableName,
        [Description("Hierarchy name")] string hierarchyName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p  = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var pt = p.PerspectiveTables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in perspective '{perspectiveName}'. Add the table first.");

        // Validate hierarchy exists in model
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in model.");
        _ = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        if (pt.PerspectiveHierarchies.Find(hierarchyName) != null)
            throw new Exception($"Hierarchy '{hierarchyName}' is already in perspective '{perspectiveName}'.");

        pt.PerspectiveHierarchies.Add(new PerspectiveHierarchy { Name = hierarchyName });
        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"Hierarchy '{hierarchyName}' added to perspective '{perspectiveName}' (table '{tableName}').",
            perspectiveName,
            tableName,
            hierarchyName
        });
    }

    // ── Remove Member from Perspective ───────────────────────────────────────

    [McpServerTool, Description("Remove a specific column, measure, or hierarchy from a perspective table. memberType: 'column', 'measure', or 'hierarchy'.")]
    public async Task<string> RemoveMemberFromPerspective(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Perspective name")] string perspectiveName,
        [Description("Table name")] string tableName,
        [Description("Member name to remove")] string memberName,
        [Description("Member type: 'column', 'measure', or 'hierarchy'")] string memberType)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var p  = db.Model.Perspectives.Find(perspectiveName)
            ?? throw new Exception($"Perspective '{perspectiveName}' not found.");

        var pt = p.PerspectiveTables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found in perspective '{perspectiveName}'.");

        switch (memberType.ToLowerInvariant())
        {
            case "column":
                var col = pt.PerspectiveColumns.Find(memberName)
                    ?? throw new Exception($"Column '{memberName}' not found in perspective table '{tableName}'.");
                pt.PerspectiveColumns.Remove(col);
                break;
            case "measure":
                var msr = pt.PerspectiveMeasures.Find(memberName)
                    ?? throw new Exception($"Measure '{memberName}' not found in perspective table '{tableName}'.");
                pt.PerspectiveMeasures.Remove(msr);
                break;
            case "hierarchy":
                var hier = pt.PerspectiveHierarchies.Find(memberName)
                    ?? throw new Exception($"Hierarchy '{memberName}' not found in perspective table '{tableName}'.");
                pt.PerspectiveHierarchies.Remove(hier);
                break;
            default:
                throw new Exception($"Invalid memberType '{memberType}'. Must be 'column', 'measure', or 'hierarchy'.");
        }

        db.Model.SaveChanges();

        return Serialize(new
        {
            message         = $"{memberType} '{memberName}' removed from perspective '{perspectiveName}' (table '{tableName}').",
            perspectiveName,
            tableName,
            memberName,
            memberType
        });
    }

    // ── Helper ───────────────────────────────────────────────────────────────

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}