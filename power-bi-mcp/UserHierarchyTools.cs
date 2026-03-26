using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class UserHierarchyTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<UserHierarchyTools> _log;

    public UserHierarchyTools(IConfiguration cfg, ILogger<UserHierarchyTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Hierarchies ─────────────────────────────────────────────────────

    [McpServerTool, Description("List all user-defined hierarchies in a table.")]
    public async Task<string> ListHierarchies(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var hierarchies = table.Hierarchies.Cast<Hierarchy>().Select(h => new
        {
            name          = h.Name,
            description   = h.Description,
            isHidden      = h.IsHidden,
            displayFolder = h.DisplayFolder,
            levelCount    = h.Levels.Count,
            levels        = h.Levels.Cast<Level>()
                             .OrderBy(l => l.Ordinal)
                             .Select(l => new
                             {
                                 ordinal    = l.Ordinal,
                                 name       = l.Name,
                                 column     = l.Column?.Name,
                                 description = l.Description
                             })
        });

        return Serialize(new { tableName, hierarchies });
    }

    // ── Get Hierarchy ────────────────────────────────────────────────────────

    [McpServerTool, Description("Get full details of a specific hierarchy including all its levels.")]
    public async Task<string> GetHierarchy(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        return Serialize(new
        {
            name          = h.Name,
            description   = h.Description,
            isHidden      = h.IsHidden,
            displayFolder = h.DisplayFolder,
            levels        = h.Levels.Cast<Level>()
                             .OrderBy(l => l.Ordinal)
                             .Select(l => new
                             {
                                 ordinal     = l.Ordinal,
                                 name        = l.Name,
                                 column      = l.Column?.Name,
                                 description = l.Description
                             })
        });
    }

    // ── Create Hierarchy ─────────────────────────────────────────────────────

    [McpServerTool, Description("Create a new user-defined hierarchy in a table. Provide levels as an ordered comma-separated list of column names, e.g. 'Year,Quarter,Month,Day'.")]
    public async Task<string> CreateHierarchy(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName,
        [Description("Ordered comma-separated column names for each level, top to bottom e.g. 'Year,Quarter,Month'")] string levelColumns,
        [Description("Optional description")] string description = "",
        [Description("Optional display folder")] string displayFolder = "",
        [Description("Whether to hide the hierarchy")] bool isHidden = false)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.Hierarchies.Find(hierarchyName) != null)
            throw new Exception($"Hierarchy '{hierarchyName}' already exists in table '{tableName}'.");

        var columnNames = levelColumns
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (columnNames.Length == 0)
            throw new Exception("At least one level column must be specified.");

        var hierarchy = new Hierarchy
        {
            Name          = hierarchyName,
            Description   = description,
            DisplayFolder = displayFolder,
            IsHidden      = isHidden
        };

        for (int i = 0; i < columnNames.Length; i++)
        {
            var col = table.Columns.Find(columnNames[i])
                ?? throw new Exception($"Column '{columnNames[i]}' not found in table '{tableName}'.");

            hierarchy.Levels.Add(new Level
            {
                Ordinal     = i,
                Name        = columnNames[i],
                Column      = col
            });
        }

        table.Hierarchies.Add(hierarchy);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Hierarchy '{hierarchyName}' created in table '{tableName}'.",
            hierarchyName,
            tableName,
            levelCount    = hierarchy.Levels.Count,
            levels        = hierarchy.Levels.Cast<Level>()
                             .OrderBy(l => l.Ordinal)
                             .Select(l => new { l.Ordinal, l.Name, column = l.Column?.Name })
        });
    }

    // ── Update Hierarchy ─────────────────────────────────────────────────────

    [McpServerTool, Description("Update hierarchy metadata: description, display folder, or hidden state.")]
    public async Task<string> UpdateHierarchy(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName,
        [Description("New description (leave empty to keep current)")] string description = "",
        [Description("New display folder (leave empty to keep current)")] string displayFolder = "",
        [Description("New hidden state (use 'true' or 'false', leave empty to keep current)")] string isHidden = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        if (!string.IsNullOrWhiteSpace(description))   h.Description   = description;
        if (!string.IsNullOrWhiteSpace(displayFolder)) h.DisplayFolder = displayFolder;
        if (!string.IsNullOrWhiteSpace(isHidden) && bool.TryParse(isHidden, out var hidden))
            h.IsHidden = hidden;

        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Hierarchy '{hierarchyName}' updated.",
            hierarchyName,
            tableName,
            description   = h.Description,
            displayFolder = h.DisplayFolder,
            isHidden      = h.IsHidden
        });
    }

    // ── Rename Hierarchy ─────────────────────────────────────────────────────

    [McpServerTool, Description("Rename an existing hierarchy in a table.")]
    public async Task<string> RenameHierarchy(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Current hierarchy name")] string hierarchyName,
        [Description("New hierarchy name")] string newHierarchyName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        if (table.Hierarchies.Find(newHierarchyName) != null)
            throw new Exception($"A hierarchy named '{newHierarchyName}' already exists in table '{tableName}'.");

        h.Name = newHierarchyName;
        db.Model.SaveChanges();

        return Serialize(new
        {
            message          = $"Hierarchy renamed from '{hierarchyName}' to '{newHierarchyName}'.",
            oldHierarchyName = hierarchyName,
            newHierarchyName,
            tableName
        });
    }

    // ── Delete Hierarchy ─────────────────────────────────────────────────────

    [McpServerTool, Description("Delete a user-defined hierarchy from a table.")]
    public async Task<string> DeleteHierarchy(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        table.Hierarchies.Remove(h);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Hierarchy '{hierarchyName}' deleted from table '{tableName}'.",
            hierarchyName,
            tableName
        });
    }

    // ── Add Level ────────────────────────────────────────────────────────────

    [McpServerTool, Description("Add a new level to an existing hierarchy. The level is appended at the bottom by default, or inserted at a specific ordinal position.")]
    public async Task<string> AddLevel(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName,
        [Description("Column name to use for this level")] string columnName,
        [Description("Display name for this level (defaults to column name if empty)")] string levelName = "",
        [Description("Ordinal position (0-based). Defaults to appending at end if -1")] int ordinal = -1,
        [Description("Optional description")] string description = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        var col = table.Columns.Find(columnName)
            ?? throw new Exception($"Column '{columnName}' not found in table '{tableName}'.");

        var name           = string.IsNullOrWhiteSpace(levelName) ? columnName : levelName;
        var insertOrdinal  = ordinal < 0 ? h.Levels.Count : ordinal;

        // Shift existing levels up to make room
        foreach (var existing in h.Levels.Cast<Level>().Where(l => l.Ordinal >= insertOrdinal))
            existing.Ordinal++;

        h.Levels.Add(new Level
        {
            Ordinal     = insertOrdinal,
            Name        = name,
            Column      = col,
            Description = description
        });

        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Level '{name}' added to hierarchy '{hierarchyName}' at ordinal {insertOrdinal}.",
            hierarchyName,
            tableName,
            levelName     = name,
            ordinal       = insertOrdinal,
            totalLevels   = h.Levels.Count
        });
    }

    // ── Delete Level ─────────────────────────────────────────────────────────

    [McpServerTool, Description("Remove a level from a hierarchy by level name.")]
    public async Task<string> DeleteLevel(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName,
        [Description("Level name to remove")] string levelName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        if (h.Levels.Count <= 1)
            throw new Exception($"Cannot delete the only remaining level in hierarchy '{hierarchyName}'. A hierarchy must have at least one level.");

        var level = h.Levels.Find(levelName)
            ?? throw new Exception($"Level '{levelName}' not found in hierarchy '{hierarchyName}'.");

        var removedOrdinal = level.Ordinal;
        h.Levels.Remove(level);

        // Re-compact ordinals after removal
        foreach (var l in h.Levels.Cast<Level>().Where(l => l.Ordinal > removedOrdinal))
            l.Ordinal--;

        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Level '{levelName}' removed from hierarchy '{hierarchyName}'.",
            hierarchyName,
            tableName,
            remainingLevels = h.Levels.Count
        });
    }

    // ── Reorder Levels ───────────────────────────────────────────────────────

    [McpServerTool, Description("Reorder levels in a hierarchy. Provide the full ordered list of level names top to bottom, e.g. 'Year,Quarter,Month,Day'.")]
    public async Task<string> ReorderLevels(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Table name")] string tableName,
        [Description("Hierarchy name")] string hierarchyName,
        [Description("Comma-separated level names in desired order, top to bottom")] string orderedLevelNames)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        var h = table.Hierarchies.Find(hierarchyName)
            ?? throw new Exception($"Hierarchy '{hierarchyName}' not found in table '{tableName}'.");

        var names = orderedLevelNames
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (names.Length != h.Levels.Count)
            throw new Exception($"Expected {h.Levels.Count} level names but got {names.Length}. All levels must be included.");

        for (int i = 0; i < names.Length; i++)
        {
            var level = h.Levels.Find(names[i])
                ?? throw new Exception($"Level '{names[i]}' not found in hierarchy '{hierarchyName}'.");
            level.Ordinal = i;
        }

        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Levels in hierarchy '{hierarchyName}' reordered.",
            hierarchyName,
            tableName,
            newOrder      = names
        });
    }

    // ── Helper ───────────────────────────────────────────────────────────────

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}