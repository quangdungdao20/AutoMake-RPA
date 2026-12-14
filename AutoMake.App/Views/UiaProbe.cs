using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using AutoMake.Automation.Detection;

namespace AutoMake.App.Views;

internal static class UiaProbe
{
	private struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct POINT
	{
		public int X;

		public int Y;
	}

	[ComImport]
	[Guid("618736E0-3C3D-11CF-810C-00AA00389B71")]
	[InterfaceType(ComInterfaceType.InterfaceIsDual)]
	private interface IAccessible
	{
		[DispId(-5000)]
		object accParent { get; }

		[DispId(-5001)]
		int accChildCount { get; }

		[DispId(-5002)]
		object get_accChild([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5003)]
		string get_accName([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5004)]
		string get_accValue([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5005)]
		string get_accDescription([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5006)]
		object get_accRole([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5007)]
		object get_accState([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5008)]
		string get_accHelp([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5009)]
		int get_accHelpTopic(out string pszHelpFile, [In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5010)]
		string get_accKeyboardShortcut([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5011)]
		object accFocus { get; }

		[DispId(-5012)]
		object accSelection { get; }

		[DispId(-5013)]
		string get_accDefaultAction([In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5014)]
		void accSelect(int flagsSelect, [In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5015)]
		void accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, [In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5016)]
		object accNavigate(int navDir, [In][MarshalAs(UnmanagedType.Struct)] object varChild);

		[DispId(-5017)]
		object accHitTest(int xLeft, int yTop);

		[DispId(-5018)]
		void accDoDefaultAction([In][MarshalAs(UnmanagedType.Struct)] object varChild);
	}

	private const uint GW_OWNER = 4u;

	private const uint GA_ROOT = 2u;

	public static void Fill(int x, int y, CapturedTarget result)
	{
		nint num = WindowFromPoint(new POINT
		{
			X = x,
			Y = y
		});
		if (num == IntPtr.Zero || !TryResolveDropdownOptionRow(x, y, num, result))
		{
			AutomationElement automationElement = UiaTreeSearch.FindDeepest(new System.Windows.Point(x, y));
			if (automationElement != null)
			{
				FillFromElement(automationElement, result);
			}
			if (automationElement == null || result.BoundingRect.Width <= 0 || result.BoundingRect.Height <= 0)
			{
				TryFillFromMsaa(x, y, result);
			}
		}
	}

	public static void FillFromElement(AutomationElement el, CapturedTarget result)
	{
		try
		{
			CacheRequest cacheRequest = new CacheRequest();
			cacheRequest.Add(AutomationElement.AutomationIdProperty);
			cacheRequest.Add(AutomationElement.NameProperty);
			cacheRequest.Add(AutomationElement.ClassNameProperty);
			cacheRequest.Add(AutomationElement.ControlTypeProperty);
			cacheRequest.Add(AutomationElement.BoundingRectangleProperty);
			cacheRequest.Add(AutomationElement.ProcessIdProperty);
			cacheRequest.Add(AutomationElement.FrameworkIdProperty);
			AutomationElement updatedCache;
			using (cacheRequest.Activate())
			{
				updatedCache = el.GetUpdatedCache(cacheRequest);
			}
			AutomationElement.AutomationElementInformation cached = updatedCache.Cached;
			result.AutomationId = cached.AutomationId ?? "";
			result.ControlType = CtrlTypeKey(cached.ControlType);
			result.ClassName = cached.ClassName ?? "";
			result.ProcessId = cached.ProcessId;
			result.FrameworkId = cached.FrameworkId ?? "";
			result.WindowTitle = GetWindowTitle(el);
			string text = VietnameseTelexDecoder.CleanUnicodeText(cached.Name).Trim();
			if (UiaTreeSearch.HasMeaningfulName(text))
			{
				result.ElementName = text;
			}
			else
			{
				AutomationElement parent = TreeWalker.RawViewWalker.GetParent(el);
				int num = 0;
				while (parent != null && num < 3)
				{
					try
					{
						ControlType controlType = parent.Current.ControlType;
						if (controlType == ControlType.Button || controlType == ControlType.MenuItem || controlType == ControlType.ListItem || controlType == ControlType.TabItem || controlType == ControlType.Hyperlink || controlType == ControlType.ComboBox)
						{
							string text2 = VietnameseTelexDecoder.CleanUnicodeText(parent.Current.Name).Trim();
							if (UiaTreeSearch.HasMeaningfulName(text2))
							{
								result.ElementName = text2;
								result.ControlType = CtrlTypeKey(controlType);
								break;
							}
						}
					}
					catch
					{
					}
					parent = TreeWalker.RawViewWalker.GetParent(parent);
					num++;
				}
			}
			if (string.IsNullOrWhiteSpace(result.ElementName))
			{
				string text3 = VietnameseTelexDecoder.CleanUnicodeText(UiaTreeSearch.GetElementTextOrValue(el)).Trim();
				if (UiaTreeSearch.HasMeaningfulName(text3))
				{
					result.ElementName = text3;
				}
			}
			Rect boundingRectangle = cached.BoundingRectangle;
			if (!boundingRectangle.IsEmpty && boundingRectangle.Width > 0.0 && boundingRectangle.Height > 0.0)
			{
				result.BoundingRect = new Rectangle((int)boundingRectangle.Left, (int)boundingRectangle.Top, (int)boundingRectangle.Width, (int)boundingRectangle.Height);
			}
			result.HasUiaIdentity = !string.IsNullOrEmpty(result.AutomationId) || UiaTreeSearch.HasMeaningfulName(result.ElementName) || cached.ControlType == ControlType.MenuItem || cached.ControlType == ControlType.ListItem || cached.ControlType == ControlType.ComboBox || (result.BoundingRect.Width > 4 && result.BoundingRect.Height > 4 && result.BoundingRect.Width <= 1200 && result.BoundingRect.Height <= 600);
		}
		catch
		{
		}
	}

	private static string GetWindowTitle(AutomationElement element)
	{
		AutomationElement? current = element;
		for (int depth = 0; current != null && depth < 20; depth++)
		{
			try
			{
				if (current.Current.ControlType == ControlType.Window)
				{
					return current.Current.Name ?? "";
				}
				current = TreeWalker.ControlViewWalker.GetParent(current);
			}
			catch
			{
				break;
			}
		}
		return "";
	}

	private static bool TryFillFromMsaa(int x, int y, CapturedTarget result)
	{
		try
		{
			if (AccessibleObjectFromPoint(new POINT
			{
				X = x,
				Y = y
			}, out IAccessible ppacc, out object pvarChild) != 0 || ppacc == null)
			{
				return false;
			}
			object varChild = pvarChild ?? ((object)0);
			IAccessible accessible = ppacc;
			try
			{
				object obj = ppacc.accHitTest(x, y);
				if (obj is IAccessible accessible2)
				{
					accessible = accessible2;
					varChild = 0;
				}
				else if (obj is int num && num > 0)
				{
					varChild = num;
				}
			}
			catch
			{
			}
			accessible.accLocation(out var pxLeft, out var pyTop, out var pcxWidth, out var pcyHeight, varChild);
			if (pcxWidth <= 0 || pcyHeight <= 0 || (pcxWidth >= 2500 && pcyHeight >= 1500))
			{
				return false;
			}
			string text = "";
			try
			{
				text = accessible.get_accName(varChild);
			}
			catch
			{
			}
			string text2 = MapMsaaRole((accessible.get_accRole(varChild) is int num2) ? num2 : 0);
			if (UiaTreeSearch.HasMeaningfulName(text))
			{
				result.ElementName = text.Trim();
			}
			if (!string.IsNullOrEmpty(text2))
			{
				result.ControlType = text2;
			}
			result.BoundingRect = new Rectangle(pxLeft, pyTop, pcxWidth, pcyHeight);
			result.HasUiaIdentity = true;
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static string MapMsaaRole(int roleId)
	{
		return roleId switch
		{
			12 => "menuitem", 
			34 => "listitem", 
			46 => "combobox", 
			11 => "menu", 
			33 => "list", 
			43 => "button", 
			42 => "edit", 
			30 => "hyperlink", 
			20 => "tabitem", 
			_ => "", 
		};
	}

	private static bool TryResolveDropdownOptionRow(int x, int y, nint hwnd, CapturedTarget result)
	{
		try
		{
			if (hwnd == IntPtr.Zero)
			{
				return false;
			}
			StringBuilder stringBuilder = new StringBuilder(256);
			GetClassName(hwnd, stringBuilder, 256);
			string text = stringBuilder.ToString();
			bool num = text.Equals("Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase) || text.Equals("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase);
			bool flag = text.Equals("#32768", StringComparison.OrdinalIgnoreCase) || text.Equals("ComboLBox", StringComparison.OrdinalIgnoreCase);
			if (!num && !flag)
			{
				return false;
			}
			if (!GetWindowRect(hwnd, out var lpRect))
			{
				return false;
			}
			int left = lpRect.Left;
			int top = lpRect.Top;
			int num2 = lpRect.Right - lpRect.Left;
			int num3 = lpRect.Bottom - lpRect.Top;
			if (num2 < 20 || num3 < 15 || num2 > 1000 || num3 > 750)
			{
				return false;
			}
			if (x < left || x > lpRect.Right || y < top || y > lpRect.Bottom)
			{
				return false;
			}
			nint num4 = GetWindow(hwnd, 4u);
			if (num4 == IntPtr.Zero)
			{
				num4 = GetAncestor(hwnd, 2u);
			}
			List<string> list = new List<string>();
			if (num4 != IntPtr.Zero)
			{
				try
				{
					AutomationElement automationElement = AutomationElement.FromHandle(num4);
					PropertyCondition condition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox);
					AutomationElementCollection automationElementCollection = automationElement.FindAll(TreeScope.Descendants, condition);
					AutomationElement automationElement2 = null;
					double num5 = double.MaxValue;
					foreach (AutomationElement item in automationElementCollection)
					{
						Rect boundingRectangle = item.Current.BoundingRectangle;
						if (!boundingRectangle.IsEmpty)
						{
							double num6 = Math.Min(Math.Abs(boundingRectangle.Bottom - (double)top), Math.Abs(boundingRectangle.Top - (double)(top + num3)));
							if (boundingRectangle.Left <= (double)lpRect.Right && boundingRectangle.Right >= (double)left && num6 < num5)
							{
								num5 = num6;
								automationElement2 = item;
							}
						}
					}
					if (automationElement2 != null)
					{
						AutomationElementCollection automationElementCollection2 = automationElement2.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
						if (automationElementCollection2.Count == 0)
						{
							automationElementCollection2 = automationElement2.FindAll(TreeScope.Children, System.Windows.Automation.Condition.TrueCondition);
						}
						foreach (AutomationElement item2 in automationElementCollection2)
						{
							string name = item2.Current.Name;
							if (!string.IsNullOrWhiteSpace(name))
							{
								list.Add(name.Trim());
							}
						}
					}
				}
				catch
				{
				}
			}
			int num7 = list.Count;
			double num8;
			if (num7 > 0)
			{
				num8 = (double)num3 / (double)num7;
			}
			else
			{
				int num9 = Math.Max(1, (int)Math.Round((double)num3 / 26.0));
				num8 = (double)num3 / (double)num9;
				num7 = num9;
			}
			int num10 = (int)Math.Clamp((double)(y - top) / num8, 0.0, num7 - 1);
			int y2 = top + (int)Math.Round((double)num10 * num8);
			int val = (int)Math.Round(num8);
			result.BoundingRect = new Rectangle(left + 1, y2, Math.Max(1, num2 - 2), Math.Max(1, val));
			result.ControlType = "listitem";
			result.ClassName = text;
			result.HasUiaIdentity = true;
			if (num10 < list.Count && !string.IsNullOrWhiteSpace(list[num10]))
			{
				result.ElementName = list[num10];
			}
			else
			{
				result.ElementName = $"Option {num10 + 1}";
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	[DllImport("user32.dll")]
	private static extern nint WindowFromPoint(POINT pt);

	[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
	private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

	[DllImport("user32.dll")]
	private static extern nint GetWindow(nint hWnd, uint uCmd);

	[DllImport("user32.dll")]
	private static extern nint GetAncestor(nint hWnd, uint gaFlags);

	[DllImport("oleacc.dll")]
	private static extern int AccessibleObjectFromPoint(POINT pt, [MarshalAs(UnmanagedType.Interface)] out IAccessible? ppacc, [MarshalAs(UnmanagedType.Struct)] out object? pvarChild);

	public static string CtrlTypeKey(ControlType ct)
	{
		string programmaticName = ct.ProgrammaticName;
		int num = programmaticName.LastIndexOf('.');
		return ((num >= 0) ? programmaticName.Substring(num + 1) : programmaticName).ToLowerInvariant();
	}
}
