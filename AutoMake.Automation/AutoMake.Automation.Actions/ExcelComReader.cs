using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace AutoMake.Automation.Actions;

public static class ExcelComReader
{
	public static (List<string> columns, List<List<string?>> rows) ReadTable(string filePath, string sheetName, bool hasHeader, string range)
	{
		return Run(filePath, sheetName, delegate(dynamic ws)
		{
			dynamic val = (string.IsNullOrWhiteSpace(range) ? ws.UsedRange : ws.Range[range]);
			List<List<string>> list = ExcelComReader.ToGrid(val);
			Marshal.FinalReleaseComObject(val);
			if (list.Count == 0)
			{
				return (new List<string>(), new List<List<string>>());
			}
			if (hasHeader)
			{
				return (list[0].Select((string c) => c ?? "").ToList(), list.Skip(1).ToList());
			}
			int count = list.Max((List<string> r) => r.Count);
			return (Enumerable.Range(1, count).Select(ExcelColumnName).ToList(), list);
		});
	}

	private static string ExcelColumnName(int column)
	{
		string text = string.Empty;
		while (column > 0)
		{
			column--;
			text = (char)(65 + column % 26) + text;
			column /= 26;
		}
		return text;
	}

	public static string ReadCell(string filePath, string sheetName, string cell)
	{
		return Run(filePath, sheetName, delegate(dynamic ws)
		{
			dynamic val = ws.Range[cell];
			object obj = val.Text;
			object obj2 = val.Value2;
			Marshal.FinalReleaseComObject(val);
			return obj?.ToString() ?? obj2?.ToString() ?? "";
		});
	}

	public static string ReadFirstSheetName(string filePath)
	{
		return Run(filePath, "", (dynamic ws) => ((object)ws.Name)?.ToString() ?? "");
	}

	private static T Run<T>(string filePath, string sheetName, Func<dynamic, T> read)
	{
		int num = 1;
		while (true)
		{
			try
			{
				return RunOnce(filePath, sheetName, read);
			}
			catch (COMException ex) when (num < 3 && ExcelComRetry.IsBusy(ex))
			{
				Thread.Sleep(500 * num);
			}
			num++;
		}
	}

	private static T RunOnce<T>(string filePath, string sheetName, Func<dynamic, T> read)
	{
		T result = default(T);
		Exception error = null;
		Thread thread = new Thread((ThreadStart)delegate
		{
			Type typeFromProgID = Type.GetTypeFromProgID("Excel.Application");
			if (typeFromProgID == null)
			{
				error = new InvalidOperationException("Máy chưa cài Microsoft Excel — không thể đọc file DRM qua Excel.");
				return;
			}
			dynamic val = Activator.CreateInstance(typeFromProgID);
			dynamic val2 = null;
			dynamic val3 = null;
			try
			{
				val.Visible = false;
				val.DisplayAlerts = false;
				val2 = val.Workbooks.Open(filePath, Type.Missing, true);
				val3 = (string.IsNullOrWhiteSpace(sheetName) ? val2.Worksheets[1] : val2.Worksheets[sheetName]);
				result = ((Func<object, T>)read)(val3);
			}
			catch (Exception ex)
			{
				error = ex;
			}
			finally
			{
				if (val3 != null)
				{
					Marshal.FinalReleaseComObject(val3);
				}
				if (val2 != null)
				{
					try
					{
						val2.Close(false);
					}
					catch
					{
					}
					Marshal.FinalReleaseComObject(val2);
				}
				try
				{
					val.Quit();
				}
				catch
				{
				}
				Marshal.FinalReleaseComObject(val);
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
				GC.WaitForPendingFinalizers();
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();
		if (error != null)
		{
			throw error;
		}
		return result;
	}

	private static List<List<string?>> ToGrid(dynamic range)
	{
		object obj = range.Value2;
		List<List<string>> list = new List<List<string>>();
		if (obj == null)
		{
			return list;
		}
		if (obj is object[,] array)
		{
			for (int i = array.GetLowerBound(0); i <= array.GetUpperBound(0); i++)
			{
				List<string> list2 = new List<string>();
				for (int j = array.GetLowerBound(1); j <= array.GetUpperBound(1); j++)
				{
					list2.Add(array[i, j]?.ToString());
				}
				list.Add(list2);
			}
		}
		else
		{
			int num = 1;
			List<string> list3 = new List<string>(num);
			CollectionsMarshal.SetCount(list3, num);
			CollectionsMarshal.AsSpan(list3)[0] = obj.ToString();
			list.Add(list3);
		}
		return list;
	}
}
