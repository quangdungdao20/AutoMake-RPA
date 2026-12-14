using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Engine;

public class VariableService : IVariableService
{
	private sealed class TableState
	{
		public string? Title { get; set; }

		public List<string>? Columns { get; set; }

		public List<List<string?>>? Rows { get; set; }

		public Dictionary<string, CellSpan?>? Spans { get; set; }
	}

	private readonly AsyncLocal<Dictionary<string, object?>> _store = new AsyncLocal<Dictionary<string, object>>();

	private readonly AsyncLocal<TableState?> _tableState = new AsyncLocal<TableState>();

	private static readonly Regex InterpolationRegex = new Regex("\\{\\{(\\w+)\\}\\}", RegexOptions.Compiled);

	private static readonly Dictionary<string, object?> _lastRunVariables = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

	private Dictionary<string, object?> Store
	{
		get
		{
			AsyncLocal<Dictionary<string, object>> store = _store;
			return store.Value ?? (store.Value = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase));
		}
	}

	private TableState CurrentTable
	{
		get
		{
			AsyncLocal<TableState> tableState = _tableState;
			return tableState.Value ?? (tableState.Value = new TableState());
		}
	}

	public void Initialize(JobContext context)
	{
		_store.Value = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		foreach (WorkflowVariable variable in context.Workflow.Variables)
		{
			Store[variable.Name] = variable.DefaultValue;
		}
		foreach (KeyValuePair<string, object> variable2 in context.Variables)
		{
			Store[variable2.Key] = variable2.Value;
			RecordLastRunVariable(variable2.Key, variable2.Value);
		}
		Store["jobId"] = context.JobId;
		Store["workflowName"] = context.WorkflowName;
		Store["timestamp"] = DateTime.Now.ToString("yyyyMMdd_HHmmss");
		Store["date"] = DateTime.Now.ToString("yyyy-MM-dd");
		Store["time"] = DateTime.Now.ToString("HH:mm:ss");
		Store["triggerSource"] = context.TriggerSource ?? "";
		Store["triggerRawJson"] = context.TriggerContent ?? "";
		Dictionary<string, object> store = Store;
		store["triggerContent"] = context.Variables.Count switch
		{
			0 => context.TriggerContent ?? "", 
			1 => context.Variables.Values.First()?.ToString() ?? "", 
			_ => string.Join("\n", context.Variables.Values.Select((object v) => v?.ToString() ?? "")), 
		};
		_tableState.Value = new TableState
		{
			Title = context.TriggerTitle,
			Columns = context.TriggerColumns,
			Rows = context.TriggerRows,
			Spans = context.TriggerTableSpans
		};
		Store["triggerTitle"] = context.TriggerTitle ?? "";
	}

	public (string? title, List<string>? columns, List<List<string?>>? rows) GetTableData()
	{
		return (title: CurrentTable.Title, columns: CurrentTable.Columns, rows: CurrentTable.Rows);
	}

	public void SetTableData(string? title, List<string>? columns, List<List<string?>>? rows)
	{
		CurrentTable.Title = title;
		CurrentTable.Columns = columns;
		CurrentTable.Rows = rows;
	}

	public Dictionary<string, CellSpan?>? GetTableSpans()
	{
		return CurrentTable.Spans;
	}

	public static void RecordLastRunVariable(string name, object? value)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return;
		}
		lock (_lastRunVariables)
		{
			_lastRunVariables[name] = value;
			string key = name.Trim().Trim('{', '}');
			_lastRunVariables[key] = value;
		}
	}

	public static object? GetLastRunVariable(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return null;
		}
		string key = name.Trim().Trim('{', '}');
		lock (_lastRunVariables)
		{
			if (_lastRunVariables.TryGetValue(key, out object value))
			{
				return value;
			}
			if (_lastRunVariables.TryGetValue(name, out object value2))
			{
				return value2;
			}
			return null;
		}
	}

	public static IReadOnlyDictionary<string, object?> GetAllLastRunVariables()
	{
		lock (_lastRunVariables)
		{
			return new Dictionary<string, object>(_lastRunVariables, StringComparer.OrdinalIgnoreCase);
		}
	}

	public void Set(string name, object? value)
	{
		Store[name] = value;
		RecordLastRunVariable(name, value);
	}

	public object? Get(string name)
	{
		if (!Store.TryGetValue(name, out object value))
		{
			return null;
		}
		return value;
	}

	public T? Get<T>(string name)
	{
		object obj = Get(name);
		if (obj == null)
		{
			return default(T);
		}
		try
		{
			return (T)Convert.ChangeType(obj, typeof(T));
		}
		catch
		{
			return default(T);
		}
	}

	public bool Exists(string name)
	{
		return Store.ContainsKey(name);
	}

	public string Resolve(string template)
	{
		if (string.IsNullOrEmpty(template))
		{
			return template;
		}
		return ExpressionEvaluator.EvaluateTemplate(template, Store);
	}
}
