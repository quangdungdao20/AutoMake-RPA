using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Detection;

public static class UiaTreeSearch
{
	public static AutomationElement? FindDeepest(Point pt)
	{
		for (int i = 0; i < 5; i++)
		{
			AutomationElement automationElement = null;
			try
			{
				automationElement = AutomationElement.FromPoint(pt);
			}
			catch
			{
			}
			if (automationElement != null)
			{
				try
				{
					if (automationElement.Current.ProcessId == Environment.ProcessId)
					{
						automationElement = null;
					}
				}
				catch
				{
				}
			}
			if (automationElement == null)
			{
				nint num = Win32Api.FindExternalWindowAtPoint((int)Math.Round(pt.X), (int)Math.Round(pt.Y));
				if (num != IntPtr.Zero)
				{
					try
					{
						automationElement = AutomationElement.FromHandle(num);
					}
					catch
					{
					}
				}
			}
			if (automationElement == null)
			{
				return null;
			}
			AutomationElement automationElement2 = PreferNamed(Descend(automationElement, pt, 0).El, automationElement);
			if (!IsGenericBridge(automationElement2))
			{
				return automationElement2;
			}
			Thread.Sleep(40);
		}
		return null;
	}

	private static bool IsGenericBridge(AutomationElement el)
	{
		try
		{
			return el.Current.ClassName == "Windows.UI.Composition.DesktopWindowContentBridge";
		}
		catch
		{
			return false;
		}
	}

	private static (AutomationElement El, int Depth) Descend(AutomationElement current, Point pt, int depth)
	{
		if (depth >= 25)
		{
			return (El: current, Depth: depth);
		}
		TreeWalker rawViewWalker = TreeWalker.RawViewWalker;
		AutomationElement automationElement;
		try
		{
			automationElement = rawViewWalker.GetFirstChild(current);
		}
		catch
		{
			return (El: current, Depth: depth);
		}
		(AutomationElement, int)? tuple = null;
		while (automationElement != null)
		{
			Rect boundingRectangle;
			try
			{
				boundingRectangle = automationElement.Current.BoundingRectangle;
			}
			catch
			{
				automationElement = SafeNextSibling(rawViewWalker, automationElement);
				continue;
			}
			if (!boundingRectangle.IsEmpty && boundingRectangle.Contains(pt))
			{
				(AutomationElement, int) tuple2 = Descend(automationElement, pt, depth + 1);
				if (!tuple.HasValue || IsCandidateBetter(tuple2, tuple.Value))
				{
					tuple = tuple2;
				}
			}
			automationElement = SafeNextSibling(rawViewWalker, automationElement);
		}
		return tuple ?? (current, depth);
	}

	private static bool IsCandidateBetter((AutomationElement El, int Depth) candidate, (AutomationElement El, int Depth) best)
	{
		AutomationElement item = candidate.El;
		AutomationElement item2 = best.El;
		bool flag = IsSpecificItem(item);
		bool flag2 = IsSpecificItem(item2);
		if (flag && !flag2)
		{
			return true;
		}
		if (!flag && flag2)
		{
			return false;
		}
		bool flag3 = IsOverlayOrItem(item);
		bool flag4 = IsOverlayOrItem(item2);
		if (flag3 && !flag4)
		{
			return true;
		}
		if (!flag3 && flag4)
		{
			return false;
		}
		try
		{
			Rect boundingRectangle = item.Current.BoundingRectangle;
			Rect boundingRectangle2 = item2.Current.BoundingRectangle;
			double num = boundingRectangle.Width * boundingRectangle.Height;
			double num2 = boundingRectangle2.Width * boundingRectangle2.Height;
			if (num > 0.0 && num2 > 0.0)
			{
				if (num < num2 * 0.85)
				{
					return true;
				}
				if (num2 < num * 0.85)
				{
					return false;
				}
			}
		}
		catch
		{
		}
		bool flag5 = HasMeaningfulName(SafeName(item));
		bool flag6 = HasMeaningfulName(SafeName(item2));
		if (flag5 && !flag6)
		{
			return true;
		}
		if (!flag5 && flag6)
		{
			return false;
		}
		return true;
	}

	public static bool IsSpecificItem(AutomationElement el)
	{
		try
		{
			ControlType controlType = el.Current.ControlType;
			return controlType == ControlType.MenuItem || controlType == ControlType.ListItem;
		}
		catch
		{
			return false;
		}
	}

	public static bool IsOverlayOrItem(AutomationElement el)
	{
		try
		{
			ControlType controlType = el.Current.ControlType;
			if (controlType == ControlType.MenuItem || controlType == ControlType.ListItem || controlType == ControlType.ComboBox || controlType == ControlType.Menu || controlType == ControlType.List || controlType == ControlType.ToolTip)
			{
				return true;
			}
			TreeWalker rawViewWalker = TreeWalker.RawViewWalker;
			AutomationElement parent = rawViewWalker.GetParent(el);
			int num = 0;
			while (parent != null && num < 3)
			{
				ControlType controlType2 = parent.Current.ControlType;
				if (controlType2 == ControlType.MenuItem || controlType2 == ControlType.ListItem || controlType2 == ControlType.ComboBox || controlType2 == ControlType.Menu || controlType2 == ControlType.List)
				{
					return true;
				}
				parent = rawViewWalker.GetParent(parent);
				num++;
			}
		}
		catch
		{
		}
		return false;
	}

	private static AutomationElement PreferNamed(AutomationElement leaf, AutomationElement root)
	{
		if (HasMeaningfulName(SafeName(leaf)) || HasMeaningfulName(GetElementTextOrValue(leaf)))
		{
			return leaf;
		}
		try
		{
			ControlType controlType = leaf.Current.ControlType;
			if (controlType == ControlType.MenuItem || controlType == ControlType.ListItem || controlType == ControlType.Button)
			{
				return leaf;
			}
		}
		catch
		{
		}
		TreeWalker rawViewWalker = TreeWalker.RawViewWalker;
		AutomationElement parent;
		for (AutomationElement automationElement = leaf; !automationElement.Equals(root); automationElement = parent)
		{
			try
			{
				parent = rawViewWalker.GetParent(automationElement);
			}
			catch
			{
				break;
			}
			if (parent == null)
			{
				break;
			}
			try
			{
				ControlType controlType2 = parent.Current.ControlType;
				if (controlType2 == ControlType.Window || controlType2 == ControlType.Pane || controlType2 == ControlType.Document || controlType2 == ControlType.List || controlType2 == ControlType.Menu || controlType2 == ControlType.ComboBox || controlType2 == ControlType.Group || controlType2 == ControlType.Table)
				{
					break;
				}
				if (HasMeaningfulName(SafeName(parent)) || HasMeaningfulName(GetElementTextOrValue(parent)))
				{
					return parent;
				}
				continue;
			}
			catch
			{
				continue;
			}
		}
		return leaf;
	}

	public static bool HasMeaningfulName(string? name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		string text = VietnameseTelexDecoder.CleanUnicodeText(name).Trim();
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		string text2 = text;
		foreach (char c in text2)
		{
			bool flag;
			switch (c)
			{
			case '\0':
			case '\u200b':
			case '\ufeff':
			case '￼':
			case '\ufffd':
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				UnicodeCategory unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
				if (((uint)(unicodeCategory - 11) > 6u && unicodeCategory != UnicodeCategory.OtherNotAssigned) || 1 == 0)
				{
					return true;
				}
			}
		}
		return false;
	}

	private static bool SmallerArea(AutomationElement a, AutomationElement b)
	{
		try
		{
			Rect boundingRectangle = a.Current.BoundingRectangle;
			Rect boundingRectangle2 = b.Current.BoundingRectangle;
			return boundingRectangle.Width * boundingRectangle.Height < boundingRectangle2.Width * boundingRectangle2.Height;
		}
		catch
		{
			return false;
		}
	}

	private static string SafeName(AutomationElement el)
	{
		try
		{
			return VietnameseTelexDecoder.CleanUnicodeText(el.Current.Name).Trim();
		}
		catch
		{
			return "";
		}
	}

	private static AutomationElement? SafeNextSibling(TreeWalker walker, AutomationElement el)
	{
		try
		{
			return walker.GetNextSibling(el);
		}
		catch
		{
			return null;
		}
	}

	public static string GetElementTextOrValue(AutomationElement? el)
	{
		if (el == null)
		{
			return "";
		}
		try
		{
			if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject) && patternObject is ValuePattern { Current: { Value: var value } } && !string.IsNullOrWhiteSpace(value))
			{
				return value.Trim();
			}
			if (el.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject2) && patternObject2 is TextPattern textPattern)
			{
				string text = textPattern.DocumentRange?.GetText(-1);
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text.Trim();
				}
			}
			try
			{
				string helpText = el.Current.HelpText;
				if (!string.IsNullOrWhiteSpace(helpText) && HasMeaningfulName(helpText))
				{
					return helpText.Trim();
				}
			}
			catch
			{
			}
			try
			{
				AutomationElement automationElement = TreeWalker.RawViewWalker.GetFirstChild(el);
				while (automationElement != null)
				{
					if (automationElement.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject3) && patternObject3 is ValuePattern { Current: { Value: var value2 } } && !string.IsNullOrWhiteSpace(value2))
					{
						return value2.Trim();
					}
					string name = automationElement.Current.Name;
					if (!string.IsNullOrWhiteSpace(name) && HasMeaningfulName(name))
					{
						return name.Trim();
					}
					automationElement = TreeWalker.RawViewWalker.GetNextSibling(automationElement);
				}
			}
			catch
			{
			}
			string name2 = el.Current.Name;
			if (!string.IsNullOrWhiteSpace(name2))
			{
				return name2.Trim();
			}
		}
		catch
		{
		}
		return "";
	}
}
