using System.Collections.Generic;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface IVariableService
{
	void Initialize(JobContext context);

	void Set(string name, object? value);

	object? Get(string name);

	T? Get<T>(string name);

	string Resolve(string template);

	bool Exists(string name);

	(string? title, List<string>? columns, List<List<string?>>? rows) GetTableData();

	void SetTableData(string? title, List<string>? columns, List<List<string?>>? rows);

	Dictionary<string, CellSpan?>? GetTableSpans();
}
