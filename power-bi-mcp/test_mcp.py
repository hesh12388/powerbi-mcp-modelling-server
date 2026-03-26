# — Trace tools ————————————————————————————————————————————————
async def test_trace_tools(session: ClientSession):
    ws      = "Dashboards Generator ppu"
    dataset = "ETIC - Demand & Fulfilment"
    trace   = "_TEST_Trace"

    print("\n=== TraceTools ===")

    # ListTraces (before)
    try:
        result = await call_tool(session, "ListTraces", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListTraces (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListTraces failed:", e)

    # CreateTrace
    try:
        result = await call_tool(session, "CreateTrace", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "traceName":     trace
        })
        print("CreateTrace:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateTrace failed:", e)

    # GetTrace
    try:
        result = await call_tool(session, "GetTrace", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "traceName":     trace
        })
        print("GetTrace:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetTrace failed:", e)

    # StartTrace
    try:
        result = await call_tool(session, "StartTrace", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "traceName":     trace
        })
        print("StartTrace:", json.dumps(result, indent=2))
    except Exception as e:
        print("StartTrace failed:", e)

    # StopTrace
    try:
        result = await call_tool(session, "StopTrace", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "traceName":     trace
        })
        print("StopTrace:", json.dumps(result, indent=2))
    except Exception as e:
        print("StopTrace failed:", e)

    # RunSessionTrace
    try:
        result = await call_tool(session, "RunSessionTrace", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "daxQuery":      "EVALUATE TOPN(5, 'Date', 'Date'[Date], ASC)",
            "maxEvents":     20
        })
        print("RunSessionTrace:", json.dumps(result, indent=2))
    except Exception as e:
        print("RunSessionTrace failed:", e)

    # ListTraces (after — verify trace still exists)
    try:
        result = await call_tool(session, "ListTraces", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListTraces (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListTraces failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    try:
        result = await call_tool(session, "DropTrace", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "traceName":     trace
        })
        print("DropTrace:", json.dumps(result, indent=2))
    except Exception as e:
        print("DropTrace failed:", e)

# — Partition tools ————————————————————————————————————————————

async def test_partition_tools(session: ClientSession):
    ws        = "Dashboards Generator ppu"
    dataset   = "ETIC - Demand & Fulfilment"
    table     = "_TEST_PartitionTable"
    part_a    = "_TEST_Partition_A"
    part_b    = "_TEST_Partition_B"
    part_renamed = "_TEST_Partition_B_Renamed"

    print("\n=== PartitionTools ===")

    # Create a dummy calculated table to test partitions against
    try:
        result = await call_tool(session, "CreateTable", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "daxExpression": "DATATABLE(\"ID\", INTEGER, {{1},{2},{3}})",
            "description":   "Temporary table for partition tests"
        })
        print("CreateTable (for partitions):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateTable failed:", e)

    # ListPartitions (before — expect 1 auto-created partition)
    try:
        result = await call_tool(session, "ListPartitions", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table
        })
        print("ListPartitions (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListPartitions failed:", e)

    # CreatePartition (part_a)
    try:
        result = await call_tool(session, "CreatePartition", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "partitionName": part_a,
            "mExpression":   'let Source = #table({"ID"}, {{1},{2}}) in Source',
            "description":   "Test partition A"
        })
        print("CreatePartition (A):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreatePartition (A) failed:", e)

    # CreatePartition (part_b)
    try:
        result = await call_tool(session, "CreatePartition", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "partitionName": part_b,
            "mExpression":   'let Source = #table({"ID"}, {{3},{4}}) in Source',
            "description":   "Test partition B"
        })
        print("CreatePartition (B):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreatePartition (B) failed:", e)

    # GetPartition
    try:
        result = await call_tool(session, "GetPartition", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "partitionName": part_a
        })
        print("GetPartition:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetPartition failed:", e)

    # UpdatePartition
    try:
        result = await call_tool(session, "UpdatePartition", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "partitionName": part_a,
            "mExpression":   'let Source = #table({"ID"}, {{10},{20}}) in Source',
            "description":   "Test partition A - updated"
        })
        print("UpdatePartition:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdatePartition failed:", e)

    # RenamePartition
    try:
        result = await call_tool(session, "RenamePartition", {
            "workspaceName":    ws,
            "datasetName":      dataset,
            "tableName":        table,
            "partitionName":    part_b,
            "newPartitionName": part_renamed
        })
        print("RenamePartition:", json.dumps(result, indent=2))
    except Exception as e:
        print("RenamePartition failed:", e)

    # RefreshPartition
    try:
        result = await call_tool(session, "RefreshPartition", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "partitionName": part_a,
            "refreshType":   "Full"
        })
        print("RefreshPartition:", json.dumps(result, indent=2))
    except Exception as e:
        print("RefreshPartition failed:", e)

    # ListPartitions (after)
    try:
        result = await call_tool(session, "ListPartitions", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table
        })
        print("ListPartitions (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListPartitions failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    try:
        result = await call_tool(session, "DeleteTable", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table
        })
        print("DeleteTable (partition test table):", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteTable failed:", e)

# — User Hierarchy tools ———————————————————————————————————————

async def test_user_hierarchy_tools(session: ClientSession):
    ws          = "Dashboards Generator ppu"
    dataset     = "ETIC - Demand & Fulfilment"
    table       = "_TEST_HierarchyTable"
    hierarchy   = "_TEST_Hierarchy"
    h_renamed   = "_TEST_Hierarchy_Renamed"

    print("\n=== UserHierarchyTools ===")

    # Create a temp table with enough columns to build a hierarchy from
    try:
        result = await call_tool(session, "CreateTable", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "daxExpression": 'DATATABLE("Year", INTEGER, "Quarter", STRING, "Month", STRING, {{2024,"Q1","Jan"},{2024,"Q1","Feb"}})',
            "description":   "Temporary table for hierarchy tests"
        })
        print("CreateTable:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateTable failed:", e)

    # ListHierarchies (before)
    try:
        result = await call_tool(session, "ListHierarchies", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table
        })
        print("ListHierarchies (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListHierarchies failed:", e)

    # CreateHierarchy
    try:
        result = await call_tool(session, "CreateHierarchy", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "hierarchyName": hierarchy,
            "levelColumns":  "Year,Quarter,Month",
            "description":   "Test date hierarchy",
            "displayFolder": "Test Folder"
        })
        print("CreateHierarchy:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateHierarchy failed:", e)

    # GetHierarchy
    try:
        result = await call_tool(session, "GetHierarchy", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "hierarchyName": hierarchy
        })
        print("GetHierarchy:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetHierarchy failed:", e)

    # UpdateHierarchy
    try:
        result = await call_tool(session, "UpdateHierarchy", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "hierarchyName": hierarchy,
            "description":   "Updated test date hierarchy",
            "isHidden":      "false"
        })
        print("UpdateHierarchy:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateHierarchy failed:", e)

    # ReorderLevels (reverse: Month, Quarter, Year)
    try:
        result = await call_tool(session, "ReorderLevels", {
            "workspaceName":    ws,
            "datasetName":      dataset,
            "tableName":        table,
            "hierarchyName":    hierarchy,
            "orderedLevelNames": "Month,Quarter,Year"
        })
        print("ReorderLevels:", json.dumps(result, indent=2))
    except Exception as e:
        print("ReorderLevels failed:", e)

    # AddLevel
    try:
        result = await call_tool(session, "AddLevel", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "hierarchyName": hierarchy,
            "columnName":    "Year",
            "levelName":     "FiscalYear",
            "ordinal":       0,
            "description":   "Fiscal year level"
        })
        print("AddLevel:", json.dumps(result, indent=2))
    except Exception as e:
        print("AddLevel failed:", e)

    # DeleteLevel
    try:
        result = await call_tool(session, "DeleteLevel", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "hierarchyName": hierarchy,
            "levelName":     "FiscalYear"
        })
        print("DeleteLevel:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteLevel failed:", e)

    # RenameHierarchy
    try:
        result = await call_tool(session, "RenameHierarchy", {
            "workspaceName":    ws,
            "datasetName":      dataset,
            "tableName":        table,
            "hierarchyName":    hierarchy,
            "newHierarchyName": h_renamed
        })
        print("RenameHierarchy:", json.dumps(result, indent=2))
    except Exception as e:
        print("RenameHierarchy failed:", e)

    # DeleteHierarchy
    try:
        result = await call_tool(session, "DeleteHierarchy", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table,
            "hierarchyName": h_renamed
        })
        print("DeleteHierarchy:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteHierarchy failed:", e)

    # ListHierarchies (after)
    try:
        result = await call_tool(session, "ListHierarchies", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table
        })
        print("ListHierarchies (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListHierarchies failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    try:
        result = await call_tool(session, "DeleteTable", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     table
        })
        print("DeleteTable:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteTable failed:", e)

# — Calculation Group tools ————————————————————————————————————

async def test_calculation_group_tools(session: ClientSession):
    ws       = "Dashboards Generator ppu"
    dataset  = "ETIC - Demand & Fulfilment"
    cg_table = "_TEST_CalcGroup"
    col_name = "Time Intelligence"

    print("\n=== CalculationGroupTools ===")

    # ListCalculationGroups (before)
    try:
        result = await call_tool(session, "ListCalculationGroups", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListCalculationGroups (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListCalculationGroups failed:", e)

    # CreateCalculationGroup
    try:
        result = await call_tool(session, "CreateCalculationGroup", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "columnName":    col_name,
            "precedence":    10,
            "description":   "Test time intelligence calculation group"
        })
        print("CreateCalculationGroup:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateCalculationGroup failed:", e)

    # GetCalculationGroup
    try:
        result = await call_tool(session, "GetCalculationGroup", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table
        })
        print("GetCalculationGroup:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetCalculationGroup failed:", e)

    # CreateCalculationItem — YTD
    try:
        result = await call_tool(session, "CreateCalculationItem", {
            "workspaceName":        ws,
            "datasetName":          dataset,
            "tableName":            cg_table,
            "itemName":             "YTD",
            "expression":           "CALCULATE(SELECTEDMEASURE(), DATESYTD('Date'[Date]))",
            "ordinal":              0,
            "formatStringExpression": "\"#,0\"",
            "description":          "Year to date"
        })
        print("CreateCalculationItem (YTD):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateCalculationItem (YTD) failed:", e)

    # CreateCalculationItem — MTD
    try:
        result = await call_tool(session, "CreateCalculationItem", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "itemName":      "MTD",
            "expression":    "CALCULATE(SELECTEDMEASURE(), DATESMTD('Date'[Date]))",
            "ordinal":       1,
            "description":   "Month to date"
        })
        print("CreateCalculationItem (MTD):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateCalculationItem (MTD) failed:", e)

    # CreateCalculationItem — PY
    try:
        result = await call_tool(session, "CreateCalculationItem", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "itemName":      "PY",
            "expression":    "CALCULATE(SELECTEDMEASURE(), SAMEPERIODLASTYEAR('Date'[Date]))",
            "ordinal":       2,
            "description":   "Prior year"
        })
        print("CreateCalculationItem (PY):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateCalculationItem (PY) failed:", e)

    # ListCalculationItems
    try:
        result = await call_tool(session, "ListCalculationItems", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table
        })
        print("ListCalculationItems:", json.dumps(result, indent=2))
    except Exception as e:
        print("ListCalculationItems failed:", e)

    # GetCalculationItem
    try:
        result = await call_tool(session, "GetCalculationItem", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "itemName":      "YTD"
        })
        print("GetCalculationItem:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetCalculationItem failed:", e)

    # UpdateCalculationItem
    try:
        result = await call_tool(session, "UpdateCalculationItem", {
            "workspaceName":        ws,
            "datasetName":          dataset,
            "tableName":            cg_table,
            "itemName":             "YTD",
            "expression":           "CALCULATE(SELECTEDMEASURE(), DATESYTD('Date'[Date], \"6-30\"))",
            "formatStringExpression": "\"#,0.00\"",
            "description":          "Year to date (fiscal, ending Jun 30)"
        })
        print("UpdateCalculationItem:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateCalculationItem failed:", e)

    # RenameCalculationItem
    try:
        result = await call_tool(session, "RenameCalculationItem", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "itemName":      "PY",
            "newItemName":   "Prior Year"
        })
        print("RenameCalculationItem:", json.dumps(result, indent=2))
    except Exception as e:
        print("RenameCalculationItem failed:", e)

    # UpdateCalculationGroup (bump precedence)
    try:
        result = await call_tool(session, "UpdateCalculationGroup", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "precedence":    20,
            "description":   "Updated test time intelligence group"
        })
        print("UpdateCalculationGroup:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateCalculationGroup failed:", e)

    # DeleteCalculationItem
    try:
        result = await call_tool(session, "DeleteCalculationItem", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table,
            "itemName":      "MTD"
        })
        print("DeleteCalculationItem:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteCalculationItem failed:", e)

    # ListCalculationGroups (after)
    try:
        result = await call_tool(session, "ListCalculationGroups", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListCalculationGroups (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListCalculationGroups failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    try:
        result = await call_tool(session, "DeleteCalculationGroup", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "tableName":     cg_table
        })
        print("DeleteCalculationGroup:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteCalculationGroup failed:", e)

# — Perspective tools ——————————————————————————————————————————

async def test_perspective_tools(session: ClientSession):
    ws          = "Dashboards Generator ppu"
    dataset     = "ETIC - Demand & Fulfilment"
    perspective = "_TEST_Perspective"
    p_renamed   = "_TEST_Perspective_Renamed"

    # Use a real table/column/measure from your model to test member ops.
    # Adjust these to names that actually exist in your dataset.
    real_table   = "Date"
    real_column  = "Date"
    real_measure = "Total Sales"   # change to any existing measure

    print("\n=== PerspectiveTools ===")

    # ListPerspectives (before)
    try:
        result = await call_tool(session, "ListPerspectives", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListPerspectives (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListPerspectives failed:", e)

    # CreatePerspective
    try:
        result = await call_tool(session, "CreatePerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "description":    "Test perspective"
        })
        print("CreatePerspective:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreatePerspective failed:", e)

    # GetPerspective (empty)
    try:
        result = await call_tool(session, "GetPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective
        })
        print("GetPerspective (empty):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetPerspective failed:", e)

    # AddTableToPerspective (includeAll=True)
    try:
        result = await call_tool(session, "AddTableToPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "tableName":      real_table,
            "includeAll":     True
        })
        print("AddTableToPerspective (includeAll):", json.dumps(result, indent=2))
    except Exception as e:
        print("AddTableToPerspective failed:", e)

    # AddTableToPerspective (explicit members, includeAll=False)
    try:
        result = await call_tool(session, "AddTableToPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "tableName":      real_table,
            "includeAll":     False
        })
        print("AddTableToPerspective (explicit):", json.dumps(result, indent=2))
    except Exception as e:
        # expected to fail — table already added above
        print("AddTableToPerspective (duplicate — expected fail):", e)

    # AddColumnToPerspective
    try:
        result = await call_tool(session, "AddColumnToPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "tableName":      real_table,
            "columnName":     real_column
        })
        print("AddColumnToPerspective:", json.dumps(result, indent=2))
    except Exception as e:
        print("AddColumnToPerspective failed:", e)

    # AddMeasureToPerspective
    try:
        result = await call_tool(session, "AddMeasureToPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "tableName":      real_table,
            "measureName":    real_measure
        })
        print("AddMeasureToPerspective:", json.dumps(result, indent=2))
    except Exception as e:
        print("AddMeasureToPerspective failed:", e)

    # GetPerspective (populated)
    try:
        result = await call_tool(session, "GetPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective
        })
        print("GetPerspective (populated):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetPerspective failed:", e)

    # RemoveMemberFromPerspective (column)
    try:
        result = await call_tool(session, "RemoveMemberFromPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "tableName":      real_table,
            "memberName":     real_column,
            "memberType":     "column"
        })
        print("RemoveMemberFromPerspective (column):", json.dumps(result, indent=2))
    except Exception as e:
        print("RemoveMemberFromPerspective failed:", e)

    # RemoveTableFromPerspective
    try:
        result = await call_tool(session, "RemoveTableFromPerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "tableName":      real_table
        })
        print("RemoveTableFromPerspective:", json.dumps(result, indent=2))
    except Exception as e:
        print("RemoveTableFromPerspective failed:", e)

    # UpdatePerspective (rename + description)
    try:
        result = await call_tool(session, "UpdatePerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": perspective,
            "description":    "Updated test perspective",
            "newName":        p_renamed
        })
        print("UpdatePerspective:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdatePerspective failed:", e)

    # ListPerspectives (after)
    try:
        result = await call_tool(session, "ListPerspectives", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListPerspectives (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListPerspectives failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    try:
        result = await call_tool(session, "DeletePerspective", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "perspectiveName": p_renamed
        })
        print("DeletePerspective:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeletePerspective failed:", e)

# — Named Expression tools —————————————————————————————————————

async def test_named_expression_tools(session: ClientSession):
    ws         = "Dashboards Generator ppu"
    dataset    = "ETIC - Demand & Fulfilment"
    expr_name  = "_TEST_SharedExpr"
    param_name = "_TEST_Param"
    expr_renamed = "_TEST_SharedExpr_Renamed"

    print("\n=== NamedExpressionTools ===")

    # ListNamedExpressions (before)
    try:
        result = await call_tool(session, "ListNamedExpressions", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListNamedExpressions (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListNamedExpressions failed:", e)

    # CreateNamedExpression (shared M query)
    try:
        result = await call_tool(session, "CreateNamedExpression", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "expressionName": expr_name,
            "expression":     'let\n    Source = #table({"ID"}, {{1},{2},{3}})\nin\n    Source',
            "kind":           "M",
            "description":    "Test shared M expression"
        })
        print("CreateNamedExpression:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateNamedExpression failed:", e)

    # CreateParameter
    try:
        result = await call_tool(session, "CreateParameter", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "parameterName": param_name,
            "value":         '"2024"',
            "description":   "Test year parameter"
        })
        print("CreateParameter:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateParameter failed:", e)

    # GetNamedExpression
    try:
        result = await call_tool(session, "GetNamedExpression", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "expressionName": expr_name
        })
        print("GetNamedExpression:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetNamedExpression failed:", e)

    # UpdateNamedExpression
    try:
        result = await call_tool(session, "UpdateNamedExpression", {
            "workspaceName":  ws,
            "datasetName":    dataset,
            "expressionName": expr_name,
            "expression":     'let\n    Source = #table({"ID"}, {{10},{20},{30}})\nin\n    Source',
            "description":    "Test shared M expression - updated"
        })
        print("UpdateNamedExpression:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateNamedExpression failed:", e)

    # UpdateParameterValue
    try:
        result = await call_tool(session, "UpdateParameterValue", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "parameterName": param_name,
            "newValue":      '"2025"'
        })
        print("UpdateParameterValue:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateParameterValue failed:", e)

    # RenameNamedExpression
    try:
        result = await call_tool(session, "RenameNamedExpression", {
            "workspaceName":      ws,
            "datasetName":        dataset,
            "expressionName":     expr_name,
            "newExpressionName":  expr_renamed
        })
        print("RenameNamedExpression:", json.dumps(result, indent=2))
    except Exception as e:
        print("RenameNamedExpression failed:", e)

    # ListNamedExpressions (after)
    try:
        result = await call_tool(session, "ListNamedExpressions", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListNamedExpressions (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListNamedExpressions failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    for name in [expr_renamed, param_name]:
        try:
            result = await call_tool(session, "DeleteNamedExpression", {
                "workspaceName":  ws,
                "datasetName":    dataset,
                "expressionName": name
            })
            print(f"DeleteNamedExpression ({name}):", json.dumps(result, indent=2))
        except Exception as e:
            print(f"DeleteNamedExpression ({name}) failed:", e)

# — Function (DAX UDF) tools ———————————————————————————————————

async def test_function_tools(session: ClientSession):
    ws          = "Dashboards Generator ppu"
    dataset     = "ETIC - Demand & Fulfilment"
    fn_name     = "_TEST_AddTax"
    fn_name2    = "_TEST_ClampValue"
    fn_renamed  = "_TEST_AddTax_Renamed"

    print("\n=== FunctionTools ===")

    # ListFunctions (before) — will fail if compat < 1702, which is expected
    try:
        result = await call_tool(session, "ListFunctions", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListFunctions (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListFunctions failed (may be compat level issue):", e)

    # CreateFunction — simple scalar
    try:
        result = await call_tool(session, "CreateFunction", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "functionName":  fn_name,
            "expression":    "( amount: NUMERIC ) => amount * 1.1",
            "description":   "Adds 10% tax to a numeric amount"
        })
        print("CreateFunction (AddTax):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateFunction (AddTax) failed:", e)

    # CreateFunction — two params
    try:
        result = await call_tool(session, "CreateFunction", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "functionName":  fn_name2,
            "expression":    "( value: NUMERIC, minVal: NUMERIC, maxVal: NUMERIC ) => MAX(minVal, MIN(maxVal, value))",
            "description":   "Clamps a value between min and max"
        })
        print("CreateFunction (ClampValue):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateFunction (ClampValue) failed:", e)

    # GetFunction
    try:
        result = await call_tool(session, "GetFunction", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "functionName":  fn_name
        })
        print("GetFunction:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetFunction failed:", e)

    # UpdateFunction
    try:
        result = await call_tool(session, "UpdateFunction", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "functionName":  fn_name,
            "expression":    "( amount: NUMERIC ) => amount * 1.15",
            "description":   "Adds 15% tax to a numeric amount"
        })
        print("UpdateFunction:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateFunction failed:", e)

    # GetFunctionCallers (should be empty — no measures reference it yet)
    try:
        result = await call_tool(session, "GetFunctionCallers", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "functionName":  fn_name
        })
        print("GetFunctionCallers:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetFunctionCallers failed:", e)

    # RenameFunction
    try:
        result = await call_tool(session, "RenameFunction", {
            "workspaceName":   ws,
            "datasetName":     dataset,
            "functionName":    fn_name,
            "newFunctionName": fn_renamed
        })
        print("RenameFunction:", json.dumps(result, indent=2))
    except Exception as e:
        print("RenameFunction failed:", e)

    # ListFunctions (after)
    try:
        result = await call_tool(session, "ListFunctions", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListFunctions (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListFunctions failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    for name in [fn_renamed, fn_name2]:
        try:
            result = await call_tool(session, "DeleteFunction", {
                "workspaceName": ws,
                "datasetName":   dataset,
                "functionName":  name
            })
            print(f"DeleteFunction ({name}):", json.dumps(result, indent=2))
        except Exception as e:
            print(f"DeleteFunction ({name}) failed:", e)

# — Culture tools ——————————————————————————————————————————————

async def test_culture_tools(session: ClientSession):
    ws          = "Dashboards Generator ppu"
    dataset     = "ETIC - Demand & Fulfilment"
    test_culture = "fr-FR"

    print("\n=== CultureTools ===")

    # GetValidCultureNames — search for French cultures
    try:
        result = await call_tool(session, "GetValidCultureNames", {
            "filter": "fr"
        })
        print("GetValidCultureNames (fr):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetValidCultureNames failed:", e)

    # GetValidCultureNames — search for Arabic cultures
    try:
        result = await call_tool(session, "GetValidCultureNames", {
            "filter": "ar"
        })
        print("GetValidCultureNames (ar):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetValidCultureNames failed:", e)

    # ListCultures (before)
    try:
        result = await call_tool(session, "ListCultures", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListCultures (before):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListCultures failed:", e)

    # CreateCulture
    try:
        result = await call_tool(session, "CreateCulture", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "cultureName":   test_culture
        })
        print("CreateCulture:", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateCulture failed:", e)

    # GetCulture (freshly created — empty translations)
    try:
        result = await call_tool(session, "GetCulture", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "cultureName":   test_culture
        })
        print("GetCulture:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetCulture failed:", e)

    # GetCultureCoverage (should show 0% — no translations yet)
    try:
        result = await call_tool(session, "GetCultureCoverage", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "cultureName":   test_culture
        })
        print("GetCultureCoverage:", json.dumps(result, indent=2))
    except Exception as e:
        print("GetCultureCoverage failed:", e)

    # UpdateLinguisticMetadata
    try:
        result = await call_tool(session, "UpdateLinguisticMetadata", {
            "workspaceName":        ws,
            "datasetName":          dataset,
            "cultureName":          test_culture,
            "linguisticMetadataJson": '{"Version":1,"Language":"fr-FR"}'
        })
        print("UpdateLinguisticMetadata:", json.dumps(result, indent=2))
    except Exception as e:
        print("UpdateLinguisticMetadata failed:", e)

    # CreateCulture — invalid name (should fail cleanly)
    try:
        result = await call_tool(session, "CreateCulture", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "cultureName":   "not-a-real-culture"
        })
        print("CreateCulture (invalid — unexpected success):", json.dumps(result, indent=2))
    except Exception as e:
        print("CreateCulture (invalid — expected fail):", e)

    # ListCultures (after)
    try:
        result = await call_tool(session, "ListCultures", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("ListCultures (after):", json.dumps(result, indent=2))
    except Exception as e:
        print("ListCultures failed:", e)

    # ── Cleanup ──────────────────────────────────────────────────────────────
    print("\n--- Cleanup ---")

    try:
        result = await call_tool(session, "DeleteCulture", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "cultureName":   test_culture
        })
        print("DeleteCulture:", json.dumps(result, indent=2))
    except Exception as e:
        print("DeleteCulture failed:", e)
# — Transaction tools ——————————————————————————————————————————

async def test_transaction_tools(session: ClientSession):
    ws      = "Dashboards Generator ppu"
    dataset = "ETIC - Demand & Fulfilment"

    print("\n=== TransactionTools ===")

    # GetTransactionStatus (baseline — should show no active transaction)
    try:
        result = await call_tool(session, "GetTransactionStatus", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("GetTransactionStatus (baseline):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetTransactionStatus failed:", e)

    # BeginTransaction
    try:
        result = await call_tool(session, "BeginTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("BeginTransaction:", json.dumps(result, indent=2))
    except Exception as e:
        print("BeginTransaction failed:", e)

    # GetTransactionStatus (should show active transaction, count=1)
    try:
        result = await call_tool(session, "GetTransactionStatus", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("GetTransactionStatus (after begin):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetTransactionStatus failed:", e)

    # BeginTransaction again (increments reference count to 2)
    try:
        result = await call_tool(session, "BeginTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("BeginTransaction (nested, count=2):", json.dumps(result, indent=2))
    except Exception as e:
        print("BeginTransaction (nested) failed:", e)

    # CommitTransaction (decrements to 1 — not fully committed yet)
    try:
        result = await call_tool(session, "CommitTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("CommitTransaction (count->1):", json.dumps(result, indent=2))
    except Exception as e:
        print("CommitTransaction failed:", e)

    # CommitTransaction (decrements to 0 — fully committed)
    try:
        result = await call_tool(session, "CommitTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("CommitTransaction (count->0, committed):", json.dumps(result, indent=2))
    except Exception as e:
        print("CommitTransaction failed:", e)

    # GetTransactionStatus (should show no active transaction again)
    try:
        result = await call_tool(session, "GetTransactionStatus", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("GetTransactionStatus (after commit):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetTransactionStatus failed:", e)

    # Test rollback path: begin then rollback
    try:
        result = await call_tool(session, "BeginTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("BeginTransaction (for rollback test):", json.dumps(result, indent=2))
    except Exception as e:
        print("BeginTransaction failed:", e)

    try:
        result = await call_tool(session, "RollbackTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("RollbackTransaction:", json.dumps(result, indent=2))
    except Exception as e:
        print("RollbackTransaction failed:", e)

    # GetTransactionStatus (should be clean again)
    try:
        result = await call_tool(session, "GetTransactionStatus", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("GetTransactionStatus (after rollback):", json.dumps(result, indent=2))
    except Exception as e:
        print("GetTransactionStatus failed:", e)

    # CommitTransaction with no active transaction (should fail cleanly)
    try:
        result = await call_tool(session, "CommitTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset
        })
        print("CommitTransaction (no txn — unexpected success):", json.dumps(result, indent=2))
    except Exception as e:
        print("CommitTransaction (no txn — expected fail):", e)

    # ExecuteInTransaction — a lightweight XMLA that should succeed
    # ClearCache is a safe read-only-ish operation to test with
    try:
        result = await call_tool(session, "ExecuteInTransaction", {
            "workspaceName": ws,
            "datasetName":   dataset,
            "xmlaCommand":   f'<ClearCache xmlns="http://schemas.microsoft.com/analysisservices/2003/engine"><Object><DatabaseID>{dataset}</DatabaseID></Object></ClearCache>'
        })
        print("ExecuteInTransaction (ClearCache):", json.dumps(result, indent=2))
    except Exception as e:
        print("ExecuteInTransaction failed:", e)