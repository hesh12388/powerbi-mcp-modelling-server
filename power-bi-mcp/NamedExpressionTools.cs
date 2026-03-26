using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class NamedExpressionTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<NamedExpressionTools> _log;

    public NamedExpressionTools(IConfiguration cfg, ILogger<NamedExpressionTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Named Expressions ───────────────────────────────────────────────

    [McpServerTool, Description("List all named expressions (shared M queries and Power Query parameters) in the model.")]
    public async Task<string> ListNamedExpressions(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var expressions = db.Model.Expressions.Cast<NamedExpression>().Select(e => new
        {
            name        = e.Name,
            kind        = e.Kind.ToString(),
            description = e.Description,
            expression  = e.Expression
        });

        return Serialize(new { expressions });
    }

    // ── Get Named Expression ─────────────────────────────────────────────────

    [McpServerTool, Description("Get details of a specific named expression or Power Query parameter by name.")]
    public async Task<string> GetNamedExpression(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Named expression name")] string expressionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var expr = db.Model.Expressions.Find(expressionName)
            ?? throw new Exception($"Named expression '{expressionName}' not found.");

        return Serialize(new
        {
            name        = expr.Name,
            kind        = expr.Kind.ToString(),
            description = expr.Description,
            expression  = expr.Expression
        });
    }

    // ── Create Named Expression ──────────────────────────────────────────────

    [McpServerTool, Description("Create a new shared M expression (reusable Power Query query). Use kind='M' for shared queries, kind='None' for Power Query parameters.")]
    public async Task<string> CreateNamedExpression(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Expression name")] string expressionName,
        [Description("M expression body (full let...in block or a literal value for parameters)")] string expression,
        [Description("Kind: 'M' for shared query, 'None' for parameter")] string kind = "M",
        [Description("Optional description")] string description = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        if (db.Model.Expressions.Find(expressionName) != null)
            throw new Exception($"Named expression '{expressionName}' already exists.");

        if (!Enum.TryParse<ExpressionKind>(kind, ignoreCase: true, out var parsedKind))
            throw new Exception($"Invalid kind '{kind}'. Valid values: M, None.");

        var namedExpr = new NamedExpression
        {
            Name        = expressionName,
            Kind        = parsedKind,
            Description = description,
            Expression  = expression
        };

        db.Model.Expressions.Add(namedExpr);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message        = $"Named expression '{expressionName}' created.",
            expressionName,
            kind           = parsedKind.ToString(),
            description
        });
    }

    // ── Update Named Expression ──────────────────────────────────────────────

    [McpServerTool, Description("Update the M expression body and/or description of an existing named expression.")]
    public async Task<string> UpdateNamedExpression(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Expression name")] string expressionName,
        [Description("New M expression body (leave empty to keep current)")] string expression = "",
        [Description("New description (leave empty to keep current)")] string description = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var expr = db.Model.Expressions.Find(expressionName)
            ?? throw new Exception($"Named expression '{expressionName}' not found.");

        if (!string.IsNullOrWhiteSpace(expression))  expr.Expression  = expression;
        if (!string.IsNullOrWhiteSpace(description)) expr.Description = description;

        db.Model.SaveChanges();

        return Serialize(new
        {
            message        = $"Named expression '{expressionName}' updated.",
            expressionName,
            kind           = expr.Kind.ToString(),
            expression     = expr.Expression,
            description    = expr.Description
        });
    }

    // ── Rename Named Expression ──────────────────────────────────────────────

    [McpServerTool, Description("Rename an existing named expression. Note: partitions referencing this expression by name will need to be updated separately.")]
    public async Task<string> RenameNamedExpression(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Current expression name")] string expressionName,
        [Description("New expression name")] string newExpressionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var expr = db.Model.Expressions.Find(expressionName)
            ?? throw new Exception($"Named expression '{expressionName}' not found.");

        if (db.Model.Expressions.Find(newExpressionName) != null)
            throw new Exception($"A named expression '{newExpressionName}' already exists.");

        expr.Name = newExpressionName;
        db.Model.SaveChanges();

        return Serialize(new
        {
            message           = $"Named expression renamed from '{expressionName}' to '{newExpressionName}'.",
            oldExpressionName = expressionName,
            newExpressionName
        });
    }

    // ── Delete Named Expression ──────────────────────────────────────────────

    [McpServerTool, Description("Delete a named expression from the model. Ensure no partitions still reference it before deleting.")]
    public async Task<string> DeleteNamedExpression(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Expression name")] string expressionName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var expr = db.Model.Expressions.Find(expressionName)
            ?? throw new Exception($"Named expression '{expressionName}' not found.");

        // Warn if any M partition expressions reference this named expression
        var referencingPartitions = db.Model.Tables
            .Cast<Table>()
            .SelectMany(t => t.Partitions.Cast<Partition>()
                .Where(p => p.SourceType == PartitionSourceType.M)
                .Where(p => ((MPartitionSource)p.Source).Expression
                             .Contains(expressionName, StringComparison.OrdinalIgnoreCase))
                .Select(p => $"{t.Name}/{p.Name}"))
            .ToList();

        db.Model.Expressions.Remove(expr);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message               = $"Named expression '{expressionName}' deleted.",
            expressionName,
            referencingPartitions = referencingPartitions.Count > 0
                ? referencingPartitions
                : null,
            warning = referencingPartitions.Count > 0
                ? $"{referencingPartitions.Count} partition(s) may still reference this expression by name and will fail on refresh."
                : null
        });
    }

    // ── Create Power Query Parameter ─────────────────────────────────────────

    [McpServerTool, Description("Create a Power Query parameter as a named expression. The value becomes the M literal (e.g. '\"2024\"' for text, '100' for number, 'true' for logical).")]
    public async Task<string> CreateParameter(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Parameter name")] string parameterName,
        [Description("Parameter value as an M literal, e.g. '\"MyServer\"' for text, '2024' for number")] string value,
        [Description("Optional description")] string description = "")
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        if (db.Model.Expressions.Find(parameterName) != null)
            throw new Exception($"A named expression '{parameterName}' already exists.");

        var param = new NamedExpression
        {
            Name        = parameterName,
            Kind        = ExpressionKind.M,
            Description = description,
            Expression  = value
        };

        db.Model.Expressions.Add(param);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Parameter '{parameterName}' created.",
            parameterName,
            value,
            description
        });
    }

    // ── Update Parameter Value ───────────────────────────────────────────────

    [McpServerTool, Description("Update the value of an existing Power Query parameter.")]
    public async Task<string> UpdateParameterValue(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Parameter name")] string parameterName,
        [Description("New parameter value as an M literal, e.g. '\"NewServer\"' or '2025'")] string newValue)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var param = db.Model.Expressions.Find(parameterName)
            ?? throw new Exception($"Named expression '{parameterName}' not found.");

        var oldValue     = param.Expression;
        param.Expression = newValue;
        db.Model.SaveChanges();

        return Serialize(new
        {
            message       = $"Parameter '{parameterName}' updated.",
            parameterName,
            oldValue,
            newValue
        });
    }

    // ── Helper ───────────────────────────────────────────────────────────────

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}