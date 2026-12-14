using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;

namespace AutoMake.App.ViewModels;

public class LogLineViewModel : ObservableObject
{
	private string _message = string.Empty;
	private AutoMakeLogLevel _level;
	private DateTime _timestamp;
	private string? _stepName;

	private string _tableTsv = string.Empty;

	public DataView? TableView { get; private set; }

	public bool HasTable => TableView != null;

	public string TableHeading => FormatHeading();

	public string TableFooter { get; private set; } = string.Empty;

	public Brush TextBrush => Level switch
	{
		AutoMakeLogLevel.Error => new SolidColorBrush(Color.FromRgb(244, 67, 54)), 
		AutoMakeLogLevel.Warning => new SolidColorBrush(Color.FromRgb(byte.MaxValue, 193, 7)), 
		AutoMakeLogLevel.Success => new SolidColorBrush(Color.FromRgb(76, 175, 80)), 
		AutoMakeLogLevel.Debug => new SolidColorBrush(Color.FromRgb(128, 128, 128)), 
		_ => new SolidColorBrush(Color.FromRgb(224, 224, 224)), 
	};

	public string FormattedMessage
	{
		get
		{
			if (!HasTable)
			{
				return FormatHeading();
			}
			return FormatHeading() + Environment.NewLine + _tableTsv;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Message
	{
		get
		{
			return _message;
		}
		[MemberNotNull("_message")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_message, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Message);
				_message = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Message);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public AutoMakeLogLevel Level
	{
		get
		{
			return _level;
		}
		set
		{
			if (!EqualityComparer<AutoMakeLogLevel>.Default.Equals(_level, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Level);
				_level = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Level);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public DateTime Timestamp
	{
		get
		{
			return _timestamp;
		}
		set
		{
			if (!EqualityComparer<DateTime>.Default.Equals(_timestamp, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Timestamp);
				_timestamp = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Timestamp);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string? StepName
	{
		get
		{
			return _stepName;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_stepName, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StepName);
				_stepName = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StepName);
			}
		}
	}

	public static LogLineViewModel FromEntry(LogEntry e)
	{
		LogLineViewModel logLineViewModel = new LogLineViewModel
		{
			Message = e.Message,
			Level = e.Level,
			Timestamp = e.Timestamp,
			StepName = e.StepName
		};
		IReadOnlyList<string> tableColumns = e.TableColumns;
		if (tableColumns != null && tableColumns.Count > 0)
		{
			logLineViewModel.SetTable(e.TableColumns, e.TableRows ?? Array.Empty<IReadOnlyList<string>>());
		}
		return logLineViewModel;
	}

	private string FormatHeading()
	{
		return $"[{Timestamp:HH:mm:ss.fff}] [{Level.ToString().ToUpper(),-7}] {((StepName != null) ? ("[" + StepName + "] ") : "")}{Message}";
	}

	public void SetTable(IReadOnlyList<string> sourceColumns, IReadOnlyList<IReadOnlyList<string>> sourceRows)
	{
		List<string> list = sourceColumns.Select((string value, int index) => string.IsNullOrWhiteSpace(value) ? $"Column {index + 1}" : value.Trim()).ToList();
		DataTable dataTable = new DataTable();
		List<string> list2 = new List<string>(list.Count);
		for (int num = 0; num < list.Count; num++)
		{
			string text = list[num];
			string text2 = text;
			int num2 = 2;
			while (dataTable.Columns.Contains(text2))
			{
				text2 = $"{text} ({num2++})";
			}
			dataTable.Columns.Add(text2, typeof(string));
			list2.Add(text2);
		}
		foreach (IReadOnlyList<string> sourceRow in sourceRows)
		{
			DataRow dataRow = dataTable.NewRow();
			for (int num3 = 0; num3 < list2.Count; num3++)
			{
				dataRow[num3] = ((num3 < sourceRow.Count) ? (sourceRow[num3] ?? string.Empty) : string.Empty);
			}
			dataTable.Rows.Add(dataRow);
		}
		TableView = dataTable.DefaultView;
		TableFooter = $"{sourceRows.Count} row(s) x {list.Count} column(s) | Select cells and press Ctrl+C to copy with headers.";
		_tableTsv = ToTsv(list, sourceRows);
	}

	private static string ToTsv(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine(string.Join('\t', columns.Select(EscapeTsv)));
		foreach (IReadOnlyList<string> row in rows)
		{
			IEnumerable<string> values = from index in Enumerable.Range(0, columns.Count)
				select EscapeTsv((index < row.Count) ? (row[index] ?? string.Empty) : string.Empty);
			stringBuilder.AppendLine(string.Join('\t', values));
		}
		return stringBuilder.ToString().TrimEnd('\r', '\n');
	}

	private static string EscapeTsv(string value)
	{
		return value.Replace("\t", " ", StringComparison.Ordinal).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
	}
}
