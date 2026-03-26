using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class CalculationGroupTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<CalculationGroupTools> _log;

    public CalculationGroupTools(IConfiguration cfg, ILogger<CalculationGroupTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Calculation Groups ──────────────────────────────────────────────

    [McpServerTool, Description("List all calculation groups in the model. Each calculation group is stored as a special table.")]
    public async Task<string> ListCalculationGroups(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var groups = db.Model.Tables
            .Cast<Table>()
            .Where(t => t.CalculationGroup != null)
            .Select(t => new
            {
                tableName   = t.Name,
                description = t.Description,
                isHidden    = t.IsHidden,
                precedence  = t.CalculationGroup!.Precedence,
                itemCount   = t.CalculationGroup.CalculationItems.Count,
                items       = t.CalculationGroup.CalculationItems
                               .Cast<CalculationItem>()
                               .OrderBy(i => i.Ordinal)
                               .Select(i => new { i.Name, i.Ordinal })
            });

        return Serialize(new { calculationGroups = groups });
    }

    // ── Get Calculation Group ────────────────────────────────────────────────

    [McpServerTool, Description("Get full details of a specific calculation group including all its calculation items.")]
    public async Task<string> GetCalculationGroup(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        var cg = table.CalculationGroup;

        return Serialize(new
        {
            tableName   = table.Name,
            description = table.Description,
            isHidden    = table.IsHidden,
            precedence  = cg.Precedence,
            items       = cg.CalculationItems
                           .Cast<CalculationItem>()
                           .OrderBy(i => i.Ordinal)
                           .Select(i => new
                           {
                               i.Name,
                               i.Ordinal,
                               i.Description,
                               i.Expression,
                               formatStringExpression = i.FormatStringDefinition?.Expression
                           })
        });
    }

    // ── Create Calculation Group ─────────────────────────────────────────────

    [McpServerTool, Description("Create a new calculation group table in the model. Sets DiscourageImplicitMeasures on the model automatically.")]
    public async Task<string> CreateCalculationGroup(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Name for the calculation group table")] string tableName,
        [Description("Name for the selection column (shown in visuals, e.g. 'Time Intelligence')")] string columnName,
        [Description("Precedence value - higher values take priority when multiple groups apply")] int precedence = 0,
        [Description("Optional description")] string description = "",
        [Description("Whether to hide the table")] bool isHidden = false)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        if (db.Model.Tables.Find(tableName) != null)
            throw new Exception($"A table named '{tableName}' already exists.");

        // Required by TOM for calculation groups to work
        db.Model.DiscourageImplicitMeasures = true;

        var calcGroup = new CalculationGroup { Precedence = precedence };

        var table = new Table
        {
            Name             = tableName,
            Description      = description,
            IsHidden         = isHidden,
            CalculationGroup = calcGroup
        };

        // Every calculation group needs a string column for the item name
        table.Columns.Add(new DataColumn
        {
            Name          = columnName,
            DataType      = DataType.String,
            SourceColumn  = "Name",
            SummarizeBy   = AggregateFunction.None,
            IsHidden      = false
        });

        // Hidden ordinal column for sorting
        table.Columns.Add(new DataColumn
        {
            Name         = "Ordinal",
            DataType     = DataType.Int64,
            SourceColumn = "Ordinal",
            SummarizeBy  = AggregateFunction.Sum,
            IsHidden     = true
        });

        // Calculation group partition
        table.Partitions.Add(new Partition
        {
            Name   = "Partition",
            Source = new CalculationGroupSource()
        });

        db.Model.Tables.Add(table);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message    = $"Calculation group '{tableName}' created.",
            tableName,
            columnName,
            precedence
        });
    }

    // ── Update Calculation Group ─────────────────────────────────────────────

    [McpServerTool, Description("Update a calculation group's precedence, description, or hidden state.")]
    public async Task<string> UpdateCalculationGroup(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName,
        [Description("New precedence value (leave -1 to keep current)")] int precedence = -1,
        [Description("New description (leave empty to keep current)")] string description = "",
        [Description("New hidden state ('true' or 'false', leave empty to keep current)")] string isHidden = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        if (precedence >= 0)                     table.CalculationGroup.Precedence = precedence;
        if (!string.IsNullOrWhiteSpace(description)) table.Description = description;
        if (!string.IsNullOrWhiteSpace(isHidden) && bool.TryParse(isHidden, out var hidden))
            table.IsHidden = hidden;

        db.Model.SaveChanges();

        return Serialize(new
        {
            message    = $"Calculation group '{tableName}' updated.",
            tableName,
            precedence = table.CalculationGroup.Precedence,
            description = table.Description,
            isHidden   = table.IsHidden
        });
    }

    // ── Delete Calculation Group ─────────────────────────────────────────────

    [McpServerTool, Description("Delete a calculation group table from the model.")]
    public async Task<string> DeleteCalculationGroup(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        db.Model.Tables.Remove(table);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message   = $"Calculation group '{tableName}' deleted.",
            tableName
        });
    }

    // ── List Calculation Items ───────────────────────────────────────────────

    [McpServerTool, Description("List all calculation items in a calculation group.")]
    public async Task<string> ListCalculationItems(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        var items = table.CalculationGroup.CalculationItems
            .Cast<CalculationItem>()
            .OrderBy(i => i.Ordinal)
            .Select(i => new
            {
                i.Name,
                i.Ordinal,
                i.Description,
                i.Expression,
                formatStringExpression = i.FormatStringDefinition?.Expression
            });

        return Serialize(new { tableName, items });
    }

    // ── Get Calculation Item ─────────────────────────────────────────────────

    [McpServerTool, Description("Get details of a specific calculation item by name.")]
    public async Task<string> GetCalculationItem(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName,
        [Description("Calculation item name")] string itemName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        var item = table.CalculationGroup.CalculationItems.Find(itemName)
            ?? throw new Exception($"Calculation item '{itemName}' not found in '{tableName}'.");

        return Serialize(new
        {
            item.Name,
            item.Ordinal,
            item.Description,
            item.Expression,
            formatStringExpression = item.FormatStringDefinition?.Expression
        });
    }

    // ── Create Calculation Item ──────────────────────────────────────────────

    [McpServerTool, Description("Add a new calculation item to an existing calculation group.")]
    public async Task<string> CreateCalculationItem(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName,
        [Description("Calculation item name (shown as a slicer value)")] string itemName,
        [Description("DAX expression, typically using SELECTEDMEASURE()")] string expression,
        [Description("Ordinal position (controls sort order). Defaults to next available if -1")] int ordinal = -1,
        [Description("Optional DAX format string expression, e.g. '\"#,0.00\"'")] string formatStringExpression = "",
        [Description("Optional description")] string description = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        if (table.CalculationGroup.CalculationItems.Find(itemName) != null)
            throw new Exception($"Calculation item '{itemName}' already exists in '{tableName}'.");

        var resolvedOrdinal = ordinal < 0
            ? table.CalculationGroup.CalculationItems.Count
            : ordinal;

        var item = new CalculationItem
        {
            Name        = itemName,
            Expression  = expression,
            Ordinal     = resolvedOrdinal,
            Description = description
        };

        if (!string.IsNullOrWhiteSpace(formatStringExpression))
            item.FormatStringDefinition = new FormatStringDefinition { Expression = formatStringExpression };

        table.CalculationGroup.CalculationItems.Add(item);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message  = $"Calculation item '{itemName}' added to '{tableName}'.",
            tableName,
            itemName,
            ordinal  = resolvedOrdinal,
            expression
        });
    }

    // ── Update Calculation Item ──────────────────────────────────────────────

    [McpServerTool, Description("Update an existing calculation item's expression, ordinal, format string, or description.")]
    public async Task<string> UpdateCalculationItem(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName,
        [Description("Calculation item name")] string itemName,
        [Description("New DAX expression (leave empty to keep current)")] string expression = "",
        [Description("New ordinal (leave -1 to keep current)")] int ordinal = -1,
        [Description("New DAX format string expression (leave empty to keep current)")] string formatStringExpression = "",
        [Description("New description (leave empty to keep current)")] string description = "")
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        var item = table.CalculationGroup.CalculationItems.Find(itemName)
            ?? throw new Exception($"Calculation item '{itemName}' not found in '{tableName}'.");

        if (!string.IsNullOrWhiteSpace(expression))         item.Expression  = expression;
        if (ordinal >= 0)                                   item.Ordinal     = ordinal;
        if (!string.IsNullOrWhiteSpace(description))        item.Description = description;
        if (!string.IsNullOrWhiteSpace(formatStringExpression))
            item.FormatStringDefinition = new FormatStringDefinition { Expression = formatStringExpression };

        db.Model.SaveChanges();

        return Serialize(new
        {
            message    = $"Calculation item '{itemName}' updated.",
            tableName,
            itemName,
            expression = item.Expression,
            ordinal    = item.Ordinal,
            formatStringExpression = item.FormatStringDefinition?.Expression
        });
    }

    // ── Delete Calculation Item ──────────────────────────────────────────────

    [McpServerTool, Description("Delete a calculation item from a calculation group.")]
    public async Task<string> DeleteCalculationItem(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName,
        [Description("Calculation item name")] string itemName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        var item = table.CalculationGroup.CalculationItems.Find(itemName)
            ?? throw new Exception($"Calculation item '{itemName}' not found in '{tableName}'.");

        table.CalculationGroup.CalculationItems.Remove(item);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message   = $"Calculation item '{itemName}' deleted from '{tableName}'.",
            tableName,
            itemName,
            remainingItems = table.CalculationGroup.CalculationItems.Count
        });
    }

    // ── Rename Calculation Item ──────────────────────────────────────────────

    [McpServerTool, Description("Rename a calculation item within a calculation group.")]
    public async Task<string> RenameCalculationItem(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Calculation group table name")] string tableName,
        [Description("Current calculation item name")] string itemName,
        [Description("New calculation item name")] string newItemName)
    {
        var db    = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var table = db.Model.Tables.Find(tableName)
            ?? throw new Exception($"Table '{tableName}' not found.");

        if (table.CalculationGroup == null)
            throw new Exception($"Table '{tableName}' is not a calculation group.");

        var item = table.CalculationGroup.CalculationItems.Find(itemName)
            ?? throw new Exception($"Calculation item '{itemName}' not found in '{tableName}'.");

        if (table.CalculationGroup.CalculationItems.Find(newItemName) != null)
            throw new Exception($"A calculation item named '{newItemName}' already exists in '{tableName}'.");

        item.Name = newItemName;
        db.Model.SaveChanges();

        return Serialize(new
        {
            message     = $"Calculation item renamed from '{itemName}' to '{newItemName}'.",
            tableName,
            oldItemName = itemName,
            newItemName
        });
    }

    // ── Helper ───────────────────────────────────────────────────────────────

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}