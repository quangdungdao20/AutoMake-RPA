using System;
using System.Collections.Generic;

namespace AutoMake.Automation.Actions;

public sealed class UiaGridTableReadResult
{
	public IReadOnlyList<string> Columns { get; }

	public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

	public string? Error { get; }

	public bool IsSuccess
	{
		get
		{
			if (string.IsNullOrWhiteSpace(Error) && Columns.Count >= 2)
			{
				return Rows.Count > 0;
			}
			return false;
		}
	}

	private UiaGridTableReadResult(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows, string? error)
	{
		Columns = columns;
		Rows = rows;
		Error = error;
	}

	public static UiaGridTableReadResult Success(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows)
	{
		return new UiaGridTableReadResult(columns, rows, null);
	}

	public static UiaGridTableReadResult Failure(string error)
	{
		return new UiaGridTableReadResult(Array.Empty<string>(), Array.Empty<IReadOnlyList<string>>(), error);
	}
}
