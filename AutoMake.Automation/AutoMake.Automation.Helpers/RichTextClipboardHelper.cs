using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using InputSimulatorStandard;
using InputSimulatorStandard.Native;

namespace AutoMake.Automation.Helpers;

public static class RichTextClipboardHelper
{
	private const uint CF_UNICODETEXT = 13u;

	private const uint GMEM_MOVEABLE = 2u;

	private static readonly InputSimulator Sim = new InputSimulator();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool OpenClipboard(nint hWndNewOwner);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool CloseClipboard();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool EmptyClipboard();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetClipboardData(uint uFormat, nint hMem);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern uint RegisterClipboardFormatW(string lpszFormat);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalLock(nint hMem);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GlobalUnlock(nint hMem);

	public static bool IsMarkdownFormatted(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		if (!text.Contains("|---|") && !text.Contains("| --- |") && !text.Contains("**") && !text.Contains("## "))
		{
			return Regex.IsMatch(text, "\\r?\\n\\s*[-*•\\d+]\\.?\\s+");
		}
		return true;
	}

	public static bool PasteMarkdownAsRichText(string markdown, int delayAfterMs = 60)
	{
		if (string.IsNullOrEmpty(markdown))
		{
			return false;
		}
		if (!SetClipboardMarkdown(markdown))
		{
			return false;
		}
		Thread.Sleep(Math.Max(50, delayAfterMs));
		Sim.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_V);
		return true;
	}

	public static bool SetClipboardMarkdown(string markdown)
	{
		if (string.IsNullOrEmpty(markdown))
		{
			return false;
		}
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				string text = markdown.TrimStart('\r', '\n').TrimEnd();
				string text2 = BuildCfHtml(MarkdownToHtml(text));
				byte[] bytes = Encoding.UTF8.GetBytes(text2 + "\0");
				byte[] bytes2 = Encoding.Unicode.GetBytes(text + "\0");
				if (!OpenClipboard(IntPtr.Zero))
				{
					tcs.SetResult(result: false);
					return;
				}
				try
				{
					EmptyClipboard();
					PutHGlobal(RegisterClipboardFormatW("HTML Format"), bytes);
					PutHGlobal(13u, bytes2);
					tcs.SetResult(result: true);
				}
				finally
				{
					CloseClipboard();
				}
			}
			catch (Exception)
			{
				tcs.SetResult(result: false);
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
		thread.Join(3500);
		if (tcs.Task.IsCompletedSuccessfully)
		{
			return tcs.Task.Result;
		}
		return false;
	}

	private static void PutHGlobal(uint format, byte[] bytes)
	{
		nint num = GlobalAlloc(2u, (nuint)bytes.Length);
		if (num != IntPtr.Zero)
		{
			nint num2 = GlobalLock(num);
			if (num2 != IntPtr.Zero)
			{
				Marshal.Copy(bytes, 0, num2, bytes.Length);
				GlobalUnlock(num);
				SetClipboardData(format, num);
				_ = IntPtr.Zero;
			}
		}
	}

	public static string MarkdownToHtml(string markdown)
	{
		if (string.IsNullOrWhiteSpace(markdown))
		{
			return "";
		}
		string[] array = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<div style=\"font-family:Calibri,Segoe UI,Arial,sans-serif;font-size:11pt;color:#1E293B;line-height:1.5;\">");
		int i = 0;
		while (i < array.Length)
		{
			string text = array[i];
			if (IsTableLine(text) && i + 1 < array.Length && IsTableSeparator(array[i + 1]))
			{
				List<string> list = new List<string>
				{
					text,
					array[i + 1]
				};
				for (i += 2; i < array.Length && IsTableLine(array[i]); i++)
				{
					list.Add(array[i]);
				}
				stringBuilder.Append(RenderHtmlTable(list));
			}
			else if (Regex.Match(text, "^\\s*(\\d+)\\.\\s+(.*)$").Success)
			{
				stringBuilder.Append("<ol style=\"margin:4px 0 6px 0;padding-left:24px;\">");
				for (; i < array.Length; i++)
				{
					Match match = Regex.Match(array[i], "^\\s*(\\d+)\\.\\s+(.*)$");
					if (!match.Success)
					{
						break;
					}
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder3 = stringBuilder2;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(31, 1, stringBuilder2);
					handler.AppendLiteral("<li style=\"margin:2px 0;\">");
					handler.AppendFormatted(FormatInline(match.Groups[2].Value));
					handler.AppendLiteral("</li>");
					stringBuilder3.Append(ref handler);
				}
				stringBuilder.Append("</ol>");
			}
			else if (Regex.Match(text, "^\\s*[-*•]\\s+(.*)$").Success)
			{
				stringBuilder.Append("<ul style=\"margin:4px 0 6px 0;padding-left:24px;\">");
				for (; i < array.Length; i++)
				{
					Match match2 = Regex.Match(array[i], "^\\s*[-*•]\\s+(.*)$");
					if (!match2.Success)
					{
						break;
					}
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder4 = stringBuilder2;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(31, 1, stringBuilder2);
					handler.AppendLiteral("<li style=\"margin:2px 0;\">");
					handler.AppendFormatted(FormatInline(match2.Groups[1].Value));
					handler.AppendLiteral("</li>");
					stringBuilder4.Append(ref handler);
				}
				stringBuilder.Append("</ul>");
			}
			else if (text.StartsWith("### "))
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(83, 1, stringBuilder2);
				handler.AppendLiteral("<h4 style=\"font-size:12pt;font-weight:bold;margin:8px 0 4px 0;color:#0F172A;\">");
				handler.AppendFormatted(FormatInline(text.Substring(4)));
				handler.AppendLiteral("</h4>");
				stringBuilder5.Append(ref handler);
				i++;
			}
			else if (text.StartsWith("## "))
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(84, 1, stringBuilder2);
				handler.AppendLiteral("<h3 style=\"font-size:13pt;font-weight:bold;margin:10px 0 4px 0;color:#0F172A;\">");
				handler.AppendFormatted(FormatInline(text.Substring(3)));
				handler.AppendLiteral("</h3>");
				stringBuilder6.Append(ref handler);
				i++;
			}
			else if (text.StartsWith("# "))
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder7 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(84, 1, stringBuilder2);
				handler.AppendLiteral("<h2 style=\"font-size:15pt;font-weight:bold;margin:12px 0 6px 0;color:#0F172A;\">");
				handler.AppendFormatted(FormatInline(text.Substring(2)));
				handler.AppendLiteral("</h2>");
				stringBuilder7.Append(ref handler);
				i++;
			}
			else if (string.IsNullOrWhiteSpace(text))
			{
				stringBuilder.Append("<div style=\"height:8px;\"></div>");
				i++;
			}
			else
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder8 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(33, 1, stringBuilder2);
				handler.AppendLiteral("<div style=\"margin:2px 0;\">");
				handler.AppendFormatted(FormatInline(text));
				handler.AppendLiteral("</div>");
				stringBuilder8.Append(ref handler);
				i++;
			}
		}
		stringBuilder.Append("</div>");
		return stringBuilder.ToString();
	}

	private static bool IsTableLine(string line)
	{
		string text = line.Trim();
		if (text.StartsWith('|') && text.EndsWith('|'))
		{
			return text.Length > 2;
		}
		return false;
	}

	private static bool IsTableSeparator(string line)
	{
		string text = line.Trim();
		if (!text.StartsWith('|') || !text.EndsWith('|'))
		{
			return false;
		}
		return Regex.IsMatch(text, "^\\|?(\\s*:?-+:?\\s*\\|)+\\s*$");
	}

	private static string RenderHtmlTable(List<string> tableLines)
	{
		if (tableLines.Count < 2)
		{
			return "";
		}
		List<string> list = ParseCells(tableLines[0]);
		List<List<string>> list2 = new List<List<string>>();
		for (int i = 2; i < tableLines.Count; i++)
		{
			list2.Add(ParseCells(tableLines[i]));
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<table style=\"border-collapse:collapse;width:100%;font-family:Calibri,Segoe UI,sans-serif;font-size:11pt;margin:8px 0;\">");
		stringBuilder.Append("<thead><tr style=\"background:#2B579A;color:#FFFFFF;font-weight:bold;\">");
		foreach (string item in list)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(76, 1, stringBuilder2);
			handler.AppendLiteral("<th style=\"border:1px solid #CBD5E1;padding:6px 12px;text-align:left;\">");
			handler.AppendFormatted(FormatInline(item));
			handler.AppendLiteral("</th>");
			stringBuilder3.Append(ref handler);
		}
		stringBuilder.Append("</tr></thead>");
		stringBuilder.Append("<tbody>");
		for (int j = 0; j < list2.Count; j++)
		{
			string value = ((j % 2 == 1) ? "background:#F8FAFC;" : "background:#FFFFFF;");
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
			handler.AppendLiteral("<tr style=\"");
			handler.AppendFormatted(value);
			handler.AppendLiteral("\">");
			stringBuilder4.Append(ref handler);
			for (int k = 0; k < list.Count; k++)
			{
				string text = ((k < list2[j].Count) ? list2[j][k] : "");
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(60, 1, stringBuilder2);
				handler.AppendLiteral("<td style=\"border:1px solid #CBD5E1;padding:5px 12px;\">");
				handler.AppendFormatted(FormatInline(text));
				handler.AppendLiteral("</td>");
				stringBuilder5.Append(ref handler);
			}
			stringBuilder.Append("</tr>");
		}
		stringBuilder.Append("</tbody></table>");
		return stringBuilder.ToString();
	}

	private static List<string> ParseCells(string line)
	{
		string text = line.Trim();
		if (text.StartsWith('|'))
		{
			text = text.Substring(1);
		}
		if (text.EndsWith('|'))
		{
			string text2 = text;
			text = text2.Substring(0, text2.Length - 1);
		}
		string[] array = text.Split('|');
		List<string> list = new List<string>(array.Length);
		string[] array2 = array;
		foreach (string text3 in array2)
		{
			list.Add(text3.Trim());
		}
		return list;
	}

	private static string FormatInline(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		return Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(SecurityElement.Escape(text), "\\*\\*(.+?)\\*\\*", "<strong>$1</strong>"), "__(.+?)__", "<strong>$1</strong>"), "(?<!\\*)\\*([^*]+?)\\*(?!\\*)", "<em>$1</em>"), "`([^`]+)`", "<code style=\"background:#F1F5F9;padding:2px 4px;border-radius:3px;font-family:Consolas,monospace;font-size:10pt;\">$1</code>");
	}

	public static string BuildCfHtml(string htmlBody)
	{
		string text = "<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.0 Transitional//EN\"><HTML><HEAD></HEAD><BODY><!--StartFragment-->" + htmlBody + "<!--EndFragment--></BODY></HTML>";
		string format = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
		string s = string.Format(format, 0, 0, 0, 0);
		int byteCount = Encoding.UTF8.GetByteCount(s);
		int num = byteCount + Encoding.UTF8.GetByteCount("<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.0 Transitional//EN\"><HTML><HEAD></HEAD><BODY><!--StartFragment-->");
		int num2 = num + Encoding.UTF8.GetByteCount(htmlBody);
		int num3 = byteCount + Encoding.UTF8.GetByteCount(text);
		return string.Format(format, byteCount, num3, num, num2) + text;
	}
}
