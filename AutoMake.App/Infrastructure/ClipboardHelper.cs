using System;
using System.Data;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows;

namespace AutoMake.App.Infrastructure;

public static class ClipboardHelper
{
	private const int CLIPBRD_E_CANT_OPEN = -2147221040;

	private const uint CF_UNICODETEXT = 13u;

	private const uint GMEM_MOVEABLE = 2u;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool OpenClipboard(nint hWndNewOwner);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool CloseClipboard();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool EmptyClipboard();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetClipboardData(uint uFormat, nint hMem);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalLock(nint hMem);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GlobalUnlock(nint hMem);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalFree(nint hMem);

	public static bool TrySetTextWin32(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		if (!OpenClipboard(IntPtr.Zero))
		{
			return false;
		}
		nint num = IntPtr.Zero;
		try
		{
			if (!EmptyClipboard())
			{
				return false;
			}
			int num2 = (text.Length + 1) * 2;
			num = GlobalAlloc(2u, (nuint)num2);
			if (num == IntPtr.Zero)
			{
				return false;
			}
			nint num3 = GlobalLock(num);
			if (num3 == IntPtr.Zero)
			{
				GlobalFree(num);
				num = IntPtr.Zero;
				return false;
			}
			try
			{
				Marshal.Copy(text.ToCharArray(), 0, num3, text.Length);
				Marshal.WriteInt16(num3 + text.Length * 2, 0);
			}
			finally
			{
				GlobalUnlock(num);
			}
			if (SetClipboardData(13u, num) == IntPtr.Zero)
			{
				GlobalFree(num);
				num = IntPtr.Zero;
				return false;
			}
			num = IntPtr.Zero;
			return true;
		}
		catch
		{
			if (num != IntPtr.Zero)
			{
				GlobalFree(num);
			}
			return false;
		}
		finally
		{
			CloseClipboard();
		}
	}

	public static bool SetText(string text, int maxRetries = 5, int delayMs = 25)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		for (int i = 0; i < maxRetries; i++)
		{
			if (TrySetTextWin32(text))
			{
				return true;
			}
			Thread.Sleep(delayMs);
		}
		for (int j = 0; j < maxRetries; j++)
		{
			try
			{
				Clipboard.SetDataObject(text, copy: true);
				return true;
			}
			catch (COMException ex) when (ex.ErrorCode == -2147221040)
			{
				if (j == maxRetries - 1)
				{
					return false;
				}
				Thread.Sleep(delayMs);
			}
			catch (Exception)
			{
				if (j == maxRetries - 1)
				{
					return false;
				}
				Thread.Sleep(delayMs);
			}
		}
		return false;
	}

	public static void SetTextAsync(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				SetText(text);
			}
			catch
			{
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
	}

	public static string? GetText(int maxRetries = 10, int delayMs = 40)
	{
		for (int i = 0; i < maxRetries; i++)
		{
			try
			{
				return Clipboard.GetText();
			}
			catch (COMException ex) when (ex.ErrorCode == -2147221040)
			{
				if (i == maxRetries - 1)
				{
					return null;
				}
				Thread.Sleep(delayMs);
			}
			catch (Exception)
			{
				if (i == maxRetries - 1)
				{
					return null;
				}
				Thread.Sleep(delayMs);
			}
		}
		return null;
	}

	public static bool SetTable(DataTable table, int maxRetries = 10, int delayMs = 40)
	{
		if (table == null || table.Columns.Count == 0)
		{
			return false;
		}
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = new StringBuilder();
		StringBuilder stringBuilder3 = new StringBuilder();
		stringBuilder3.Append("<table border=\"1\"><thead><tr>");
		for (int i = 0; i < table.Columns.Count; i++)
		{
			string text = table.Columns[i].Caption;
			if (string.IsNullOrWhiteSpace(text))
			{
				text = table.Columns[i].ColumnName;
			}
			if (i > 0)
			{
				stringBuilder.Append("\t");
				stringBuilder2.Append(",");
			}
			stringBuilder.Append(EscapeTsv(text));
			stringBuilder2.Append(EscapeCsv(text));
			stringBuilder3.Append("<th>").Append(SecurityElement.Escape(text)).Append("</th>");
		}
		stringBuilder.AppendLine();
		stringBuilder2.AppendLine();
		stringBuilder3.Append("</tr></thead><tbody>");
		foreach (DataRow row in table.Rows)
		{
			stringBuilder3.Append("<tr>");
			for (int j = 0; j < table.Columns.Count; j++)
			{
				string text2 = row[j]?.ToString() ?? "";
				if (text2 == "◄")
				{
					text2 = "";
				}
				if (j > 0)
				{
					stringBuilder.Append("\t");
					stringBuilder2.Append(",");
				}
				stringBuilder.Append(EscapeTsv(text2));
				stringBuilder2.Append(EscapeCsv(text2));
				stringBuilder3.Append("<td>").Append(SecurityElement.Escape(text2)).Append("</td>");
			}
			stringBuilder.AppendLine();
			stringBuilder2.AppendLine();
			stringBuilder3.Append("</tr>");
		}
		stringBuilder3.Append("</tbody></table>");
		string data = stringBuilder.ToString().TrimEnd();
		string s = stringBuilder2.ToString().TrimEnd();
		string data2 = BuildHtmlClipboardFragment(stringBuilder3.ToString());
		DataObject dataObject = new DataObject();
		dataObject.SetData(DataFormats.UnicodeText, data);
		dataObject.SetData(DataFormats.Text, data);
		dataObject.SetData(DataFormats.CommaSeparatedValue, new MemoryStream(Encoding.UTF8.GetBytes(s)));
		dataObject.SetData(DataFormats.Html, data2);
		for (int k = 0; k < maxRetries; k++)
		{
			try
			{
				Clipboard.SetDataObject(dataObject, copy: true);
				return true;
			}
			catch (COMException ex) when (ex.ErrorCode == -2147221040)
			{
				if (k == maxRetries - 1)
				{
					return false;
				}
				Thread.Sleep(delayMs);
			}
			catch (Exception)
			{
				if (k == maxRetries - 1)
				{
					return false;
				}
				Thread.Sleep(delayMs);
			}
		}
		return false;
	}

	private static string EscapeTsv(string val)
	{
		if (string.IsNullOrEmpty(val))
		{
			return "";
		}
		val = val.Replace("◄", "").Trim();
		if (val.Contains('\t') || val.Contains('\n') || val.Contains('\r') || val.Contains('"'))
		{
			return "\"" + val.Replace("\"", "\"\"") + "\"";
		}
		return val;
	}

	private static string EscapeCsv(string val)
	{
		if (string.IsNullOrEmpty(val))
		{
			return "";
		}
		val = val.Replace("◄", "").Trim();
		if (val.Contains(',') || val.Contains('\n') || val.Contains('\r') || val.Contains('"'))
		{
			return "\"" + val.Replace("\"", "\"\"") + "\"";
		}
		return val;
	}

	private static string BuildHtmlClipboardFragment(string htmlBody)
	{
		string s = $"Version:0.9\r\nStartHTML:{0:D8}\r\nEndHTML:{0:D8}\r\nStartFragment:{0:D8}\r\nEndFragment:{0:D8}\r\n";
		int byteCount = Encoding.UTF8.GetByteCount(s);
		int num = byteCount + Encoding.UTF8.GetByteCount("<html><body>\r\n<!--StartFragment-->");
		int num2 = num + Encoding.UTF8.GetByteCount(htmlBody);
		int num3 = num2 + Encoding.UTF8.GetByteCount("<!--EndFragment-->\r\n</body></html>");
		return $"Version:0.9\r\nStartHTML:{byteCount:D8}\r\nEndHTML:{num3:D8}\r\nStartFragment:{num:D8}\r\nEndFragment:{num2:D8}\r\n" + "<html><body>\r\n<!--StartFragment-->" + htmlBody + "<!--EndFragment-->\r\n</body></html>";
	}
}
