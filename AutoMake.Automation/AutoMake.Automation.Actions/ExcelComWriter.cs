using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace AutoMake.Automation.Actions;

public static class ExcelComWriter
{
	public static void WriteCell(string filePath, string sheetName, string cell, string value)
	{
		Run(filePath, sheetName, delegate(dynamic ws)
		{
			ws.Range[cell].Value2 = value;
		});
	}

	public static void WriteTable(string filePath, string sheetName, bool includeHeader, List<string> columns, List<List<string?>> rows)
	{
		Run(filePath, sheetName, delegate(dynamic ws)
		{
			ws.Cells.Clear();
			int num = (includeHeader ? 1 : 0);
			int num2 = rows.Count + num;
			if (num2 != 0 && columns.Count != 0)
			{
				object[,] array = new object[num2, columns.Count];
				if (includeHeader)
				{
					for (int i = 0; i < columns.Count; i++)
					{
						array[0, i] = columns[i];
					}
				}
				for (int j = 0; j < rows.Count; j++)
				{
					for (int k = 0; k < columns.Count; k++)
					{
						array[j + num, k] = ((k < rows[j].Count) ? (rows[j][k] ?? "") : "");
					}
				}
				dynamic val = ws.Range[ws.Cells[1, 1], ws.Cells[num2, columns.Count]];
				val.Value2 = array;
				Marshal.FinalReleaseComObject(val);
				ws.Columns.AutoFit();
			}
		});
	}

	private static void Run(string filePath, string sheetName, Action<dynamic> write)
	{
		int num = 1;
		while (true)
		{
			try
			{
				RunOnce(filePath, sheetName, write);
				break;
			}
			catch (COMException ex) when (num < 3 && ExcelComRetry.IsBusy(ex))
			{
				Thread.Sleep(500 * num);
			}
			num++;
		}
	}

	private static void RunOnce(string filePath, string sheetName, Action<dynamic> write)
	{
		Exception error = null;
		Thread thread = new Thread((ThreadStart)delegate
		{
			Type typeFromProgID = Type.GetTypeFromProgID("Excel.Application");
			if (typeFromProgID == null)
			{
				error = new InvalidOperationException("Máy chưa cài Microsoft Excel — không thể ghi file DRM qua Excel.");
				return;
			}
			string fullPath = Path.GetFullPath(filePath);
			bool flag = File.Exists(fullPath);
			dynamic val = Activator.CreateInstance(typeFromProgID);
			dynamic val2 = null;
			dynamic val3 = null;
			try
			{
				val.Visible = false;
				val.DisplayAlerts = false;
				val2 = (flag ? val.Workbooks.Open(fullPath) : val.Workbooks.Add());
				val3 = ExcelComWriter.GetOrAddSheet(val2, sheetName);
				((Action<object>)write)(val3);
				if (flag)
				{
					val2.Save();
				}
				else
				{
					val2.SaveAs(fullPath, 51);
				}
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
	}

	private static dynamic GetOrAddSheet(dynamic wb, string sheetName)
	{
		if (string.IsNullOrWhiteSpace(sheetName))
		{
			return wb.Worksheets[1];
		}
		try
		{
			return wb.Worksheets[sheetName];
		}
		catch (COMException)
		{
			dynamic val = wb.Worksheets.Add();
			val.Name = sheetName;
			return val;
		}
	}
}
