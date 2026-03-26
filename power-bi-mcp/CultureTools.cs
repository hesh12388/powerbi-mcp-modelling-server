using Microsoft.AnalysisServices.Tabular;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Globalization;

[McpServerToolType]
public sealed class CultureTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<CultureTools> _log;

    public CultureTools(IConfiguration cfg, ILogger<CultureTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Cultures ────────────────────────────────────────────────────────

    [McpServerTool, Description("List all cultures defined in the model.")]
    public async Task<string> ListCultures(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var cultures = db.Model.Cultures.Cast<Culture>().Select(c => new
        {
            name               = c.Name,
            translationCount   = c.ObjectTranslations.Count,
            hasLinguisticMetadata = c.LinguisticMetadata != null
        });

        return Serialize(new
        {
            modelCulture = db.Model.Culture,
            cultures
        });
    }

    // ── Get Culture ──────────────────────────────────────────────────────────

    [McpServerTool, Description("Get details of a specific culture including its translation count and linguistic metadata presence.")]
    public async Task<string> GetCulture(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Culture name (BCP-47 tag, e.g. 'fr-FR', 'ar-SA')")] string cultureName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var culture = db.Model.Cultures.Find(cultureName)
            ?? throw new Exception($"Culture '{cultureName}' not found.");

        var translations = culture.ObjectTranslations.Cast<ObjectTranslation>().Select(t => new
        {
            objectType  = t.Object?.ObjectType.ToString(),
            objectName  = (t.Object as NamedMetadataObject)?.Name,
            property    = t.Property.ToString(),
            value       = t.Value
        }).ToList();

        return Serialize(new
        {
            name                  = culture.Name,
            translationCount      = culture.ObjectTranslations.Count,
            hasLinguisticMetadata = culture.LinguisticMetadata != null,
            linguisticMetadata    = culture.LinguisticMetadata?.Content,
            translations
        });
    }

    // ── Create Culture ───────────────────────────────────────────────────────

    [McpServerTool, Description("Add a new culture to the model. The culture name must be a valid BCP-47 tag (e.g. 'fr-FR', 'de-DE', 'ar-SA', 'zh-Hans').")]
    public async Task<string> CreateCulture(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Culture name as a BCP-47 tag, e.g. 'fr-FR'")] string cultureName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        if (db.Model.Cultures.Find(cultureName) != null)
            throw new Exception($"Culture '{cultureName}' already exists.");

        ValidateCultureName(cultureName);

        var culture = new Culture { Name = cultureName };
        db.Model.Cultures.Add(culture);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message     = $"Culture '{cultureName}' created.",
            cultureName,
            displayName = GetDisplayName(cultureName)
        });
    }

    // ── Delete Culture ───────────────────────────────────────────────────────

    [McpServerTool, Description("Delete a culture and all its translations from the model.")]
    public async Task<string> DeleteCulture(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Culture name to delete, e.g. 'fr-FR'")] string cultureName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var culture = db.Model.Cultures.Find(cultureName)
            ?? throw new Exception($"Culture '{cultureName}' not found.");

        var translationCount = culture.ObjectTranslations.Count;
        db.Model.Cultures.Remove(culture);
        db.Model.SaveChanges();

        return Serialize(new
        {
            message             = $"Culture '{cultureName}' deleted.",
            cultureName,
            translationsRemoved = translationCount
        });
    }

    // ── Update Linguistic Metadata ───────────────────────────────────────────

    [McpServerTool, Description("Set or replace the linguistic metadata (Q&A synonyms JSON) for a culture.")]
    public async Task<string> UpdateLinguisticMetadata(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Culture name, e.g. 'en-US'")] string cultureName,
        [Description("Linguistic metadata JSON content string")] string linguisticMetadataJson)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var culture = db.Model.Cultures.Find(cultureName)
            ?? throw new Exception($"Culture '{cultureName}' not found.");

        culture.LinguisticMetadata = new LinguisticMetadata
        {
            Content = linguisticMetadataJson
        };

        db.Model.SaveChanges();

        return Serialize(new
        {
            message     = $"Linguistic metadata updated for culture '{cultureName}'.",
            cultureName
        });
    }

    // ── Get Valid Culture Names ──────────────────────────────────────────────

    [McpServerTool, Description("Return a list of valid BCP-47 culture names that can be used when creating cultures, optionally filtered by a search term.")]
    public Task<string> GetValidCultureNames(
        [Description("Optional filter string, e.g. 'fr' returns all French cultures")] string filter = "")
    {
        var cultures = CultureInfo.GetCultures(CultureTypes.AllCultures)
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .Where(c => string.IsNullOrWhiteSpace(filter)
                        || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                        || c.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                        || c.EnglishName.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                name        = c.Name,
                displayName = c.DisplayName,
                englishName = c.EnglishName
            })
            .ToList();

        return Task.FromResult(Serialize(new
        {
            filter      = string.IsNullOrWhiteSpace(filter) ? null : filter,
            count       = cultures.Count,
            cultures
        }));
    }

    // ── List Culture Translations Summary ────────────────────────────────────

    [McpServerTool, Description("Get a summary of what is and isn't translated for a given culture, broken down by table.")]
    public async Task<string> GetCultureCoverage(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Culture name, e.g. 'fr-FR'")] string cultureName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);

        var culture = db.Model.Cultures.Find(cultureName)
            ?? throw new Exception($"Culture '{cultureName}' not found.");

        // Build a lookup: (objectName, property) -> translatedValue
        var translationLookup = culture.ObjectTranslations
            .Cast<ObjectTranslation>()
            .Where(t => t.Object is NamedMetadataObject)
            .ToDictionary(
                t => ($"{(t.Object as NamedMetadataObject)!.Name}::{t.Property}"),
                t => t.Value
            );

        var tableCoverage = db.Model.Tables.Cast<Table>()
            .Where(t => t.CalculationGroup == null) // skip calc group tables
            .Select(t => new
            {
                table           = t.Name,
                tableCaption    = translationLookup.GetValueOrDefault($"{t.Name}::Caption"),
                measures        = t.Measures.Cast<Measure>().Select(m => new
                {
                    name            = m.Name,
                    translated      = translationLookup.ContainsKey($"{m.Name}::Caption"),
                    translatedValue = translationLookup.GetValueOrDefault($"{m.Name}::Caption")
                }).ToList(),
                columns = t.Columns.Cast<Column>()
                    .Where(c => c.Type != ColumnType.RowNumber)
                    .Select(c => new
                    {
                        name            = c.Name,
                        translated      = translationLookup.ContainsKey($"{c.Name}::Caption"),
                        translatedValue = translationLookup.GetValueOrDefault($"{c.Name}::Caption")
                    }).ToList()
            }).ToList();

        var totalObjects    = tableCoverage.Sum(t => 1 + t.measures.Count + t.columns.Count);
        var translatedCount = tableCoverage.Sum(t =>
            (t.tableCaption != null ? 1 : 0) +
            t.measures.Count(m => m.translated) +
            t.columns.Count(c => c.translated));

        return Serialize(new
        {
            cultureName,
            totalObjects,
            translatedCount,
            coveragePercent = totalObjects > 0
                ? Math.Round((double)translatedCount / totalObjects * 100, 1)
                : 0,
            tables = tableCoverage
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void ValidateCultureName(string name)
    {
        try
        {
            var ci = new CultureInfo(name);
            if (ci.Name != name)
                throw new Exception(
                    $"'{name}' is not a recognised BCP-47 culture tag. " +
                    $"Did you mean '{ci.Name}'? Use GetValidCultureNames to search.");
        }
        catch (CultureNotFoundException)
        {
            throw new Exception(
                $"'{name}' is not a valid BCP-47 culture tag. " +
                "Use GetValidCultureNames to find valid options.");
        }
    }

    private static string GetDisplayName(string cultureName)
    {
        try { return new CultureInfo(cultureName).DisplayName; }
        catch { return cultureName; }
    }

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}