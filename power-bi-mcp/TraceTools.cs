using Microsoft.AnalysisServices;
using ModelContextProtocol.Server;
using System.ComponentModel;

[McpServerToolType]
public sealed class TraceTools
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<TraceTools> _log;

    public TraceTools(IConfiguration cfg, ILogger<TraceTools> log)
    {
        _cfg = cfg;
        _log = log;
    }

    // ── List Traces ──────────────────────────────────────────────────────────

    [McpServerTool, Description("List all server traces defined on the Analysis Services instance.")]
    public async Task<string> ListTraces(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName)
    {
        var db = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        var traces = server!.Traces.Cast<Trace>().Select(t => new
        {
            id          = t.ID,
            name        = t.Name,
            isStarted   = t.IsStarted,
            logFileName = t.LogFileName,
            autoRestart = t.AutoRestart,
            eventCount  = t.Events.Count
        });

        return Serialize(new { traces });
    }

    // ── Create Trace ─────────────────────────────────────────────────────────

    [McpServerTool, Description("Create a new server trace with common Analysis Services event classes (QueryBegin, QueryEnd, ProgressReportBegin, ProgressReportEnd, Error).")]
    public async Task<string> CreateTrace(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Unique name for the trace")] string traceName,
        [Description("Optional log file path on the server (leave empty for in-memory)")] string logFileName = "")
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        // Drop if already exists
        var existing = server!.Traces.FindByName(traceName);
        existing?.Drop();

        var trc  = server.Traces.Add(traceName, traceName);
        trc.AutoRestart = false;

        if (!string.IsNullOrWhiteSpace(logFileName))
        {
            trc.LogFileName    = logFileName;
            trc.LogFileSize    = 100;
            trc.LogFileRollover = true;
        }

        // QueryBegin
        var qb = trc.Events.Add(TraceEventClass.QueryBegin);
        qb.Columns.Add(TraceColumn.TextData);
        qb.Columns.Add(TraceColumn.StartTime);
        qb.Columns.Add(TraceColumn.DatabaseName);
        qb.Columns.Add(TraceColumn.NTCanonicalUserName);

        // QueryEnd
        var qe = trc.Events.Add(TraceEventClass.QueryEnd);
        qe.Columns.Add(TraceColumn.TextData);
        qe.Columns.Add(TraceColumn.StartTime);
        qe.Columns.Add(TraceColumn.EndTime);
        qe.Columns.Add(TraceColumn.Duration);
        qe.Columns.Add(TraceColumn.DatabaseName);
        qe.Columns.Add(TraceColumn.NTCanonicalUserName);

        // ProgressReportBegin / End
        var pb = trc.Events.Add(TraceEventClass.ProgressReportBegin);
        pb.Columns.Add(TraceColumn.TextData);
        pb.Columns.Add(TraceColumn.ObjectName);
        pb.Columns.Add(TraceColumn.StartTime);

        var pe = trc.Events.Add(TraceEventClass.ProgressReportEnd);
        pe.Columns.Add(TraceColumn.TextData);
        pe.Columns.Add(TraceColumn.ObjectName);
        pe.Columns.Add(TraceColumn.EndTime);
        pe.Columns.Add(TraceColumn.Duration);

        // Error
        var err = trc.Events.Add(TraceEventClass.Error);
        err.Columns.Add(TraceColumn.TextData);
        err.Columns.Add(TraceColumn.StartTime);
        err.Columns.Add(TraceColumn.DatabaseName);

        trc.Update();

        return Serialize(new
        {
            message    = $"Trace '{traceName}' created successfully.",
            traceName,
            eventCount = trc.Events.Count
        });
    }

    // ── Start Trace ──────────────────────────────────────────────────────────

    [McpServerTool, Description("Start an existing server trace by name.")]
    public async Task<string> StartTrace(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Name of the trace to start")] string traceName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        var trc = server!.Traces.FindByName(traceName)
            ?? throw new Exception($"Trace '{traceName}' not found.");

        if (trc.IsStarted)
            return Serialize(new { message = $"Trace '{traceName}' is already running." });

        trc.Start();

        return Serialize(new { message = $"Trace '{traceName}' started.", isStarted = trc.IsStarted });
    }

    // ── Stop Trace ───────────────────────────────────────────────────────────

    [McpServerTool, Description("Stop a running server trace by name.")]
    public async Task<string> StopTrace(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Name of the trace to stop")] string traceName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        var trc = server!.Traces.FindByName(traceName)
            ?? throw new Exception($"Trace '{traceName}' not found.");

        if (!trc.IsStarted)
            return Serialize(new { message = $"Trace '{traceName}' is not running." });

        trc.Stop();

        return Serialize(new { message = $"Trace '{traceName}' stopped.", isStarted = trc.IsStarted });
    }

    // ── Get Trace ────────────────────────────────────────────────────────────

    [McpServerTool, Description("Get details of a specific trace by name, including its event classes and columns.")]
    public async Task<string> GetTrace(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Name of the trace")] string traceName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        var trc = server!.Traces.FindByName(traceName)
            ?? throw new Exception($"Trace '{traceName}' not found.");

        var events = trc.Events.Cast<TraceEvent>().Select(e => new
        {
            eventClass = e.EventClass.ToString(),
            columns    = e.Columns.Cast<TraceColumn>().Select(c => c.ToString()).ToList()
        });

        return Serialize(new
        {
            id          = trc.ID,
            name        = trc.Name,
            isStarted   = trc.IsStarted,
            logFileName = trc.LogFileName,
            autoRestart = trc.AutoRestart,
            events
        });
    }

    // ── Drop Trace ───────────────────────────────────────────────────────────

    [McpServerTool, Description("Delete a server trace by name.")]
    public async Task<string> DropTrace(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("Name of the trace to delete")] string traceName)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        var trc = server!.Traces.FindByName(traceName)
            ?? throw new Exception($"Trace '{traceName}' not found.");

        if (trc.IsStarted)
            trc.Stop();

        trc.Drop();

        return Serialize(new { message = $"Trace '{traceName}' dropped successfully." });
    }

    // ── Run Session Trace ────────────────────────────────────────────────────

    [McpServerTool, Description("Run a short-lived session trace while executing a DAX query, and return captured events. Useful for query performance diagnostics.")]
    public async Task<string> RunSessionTrace(
        [Description("Workspace name")] string workspaceName,
        [Description("Dataset name")] string datasetName,
        [Description("DAX query to execute while tracing")] string daxQuery,
        [Description("Max number of trace events to capture")] int maxEvents = 50)
    {
        var db     = await ConnectionHelper.ConnectDatabaseAsync(_cfg, workspaceName, datasetName);
        var server = db.Parent as Server;

        var capturedEvents = new System.Collections.Concurrent.ConcurrentBag<object>();

        server!.SessionTrace.OnEvent += (sender, e) =>
        {
            if (capturedEvents.Count < maxEvents)
            {
                capturedEvents.Add(new
                {
                    eventClass = e.EventClass.ToString(),
                    textData   = e.TextData,
                    startTime  = e.StartTime,
                    endTime    = e.EndTime,
                    duration   = e.Duration,
                    objectName = e.ObjectName,
                    databaseName = e.DatabaseName
                });
            }
        };

        server.SessionTrace.Start();

        try
        {
            // Execute the DAX query to generate trace events
            var connStr = await ConnectionHelper.BuildAdomdConnectionStringAsync(_cfg, workspaceName, datasetName);
            using var conn = new Microsoft.AnalysisServices.AdomdClient.AdomdConnection(connStr);
            conn.Open();
            using var cmd    = new Microsoft.AnalysisServices.AdomdClient.AdomdCommand(daxQuery, conn);
            using var reader = cmd.ExecuteReader();
            // drain reader
            while (reader.Read()) { }
        }
        finally
        {
            server.SessionTrace.Stop();
        }

        return Serialize(new
        {
            daxQuery,
            eventsCapured = capturedEvents.Count,
            events        = capturedEvents.OrderBy(e => e.ToString()).ToList()
        });
    }

    // ── Helper ───────────────────────────────────────────────────────────────

    private static string Serialize(object obj) =>
        System.Text.Json.JsonSerializer.Serialize(obj, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
}