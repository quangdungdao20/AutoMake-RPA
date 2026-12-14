using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace AutoMake.Automation.Actions;

public static class UiaGridTableReader
{
	private readonly record struct GridCandidate(string Text, int Left, int Top, int Width, int Height, string AutomationId);

	public static UiaGridTableReadResult Read(int x, int y, int width, int height)
	{
		if (width < 2 || height < 2)
		{
			return UiaGridTableReadResult.Failure("Grid bounds are not available.");
		}
		try
		{
			int num = x + Math.Clamp(width / 2, 1, Math.Max(1, width - 1));
			int num2 = y + Math.Clamp(Math.Min(height / 5, 48), 1, Math.Max(1, height - 1));
			AutomationElement automationElement = AutomationElement.FromPoint(new Point(num, num2));
			if (automationElement == null)
			{
				return UiaGridTableReadResult.Failure("UI Automation could not find the taught Grid.");
			}
			AutomationElement automationElement2 = FindWindowRoot(automationElement);
			List<GridCandidate> list = new List<GridCandidate>();
			foreach (AutomationElement item in automationElement2.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition))
			{
				try
				{
					AutomationElement.AutomationElementInformation current = item.Current;
					Rect boundingRectangle = current.BoundingRectangle;
					if (!(boundingRectangle.Width < 2.0) && !(boundingRectangle.Height < 2.0) && !(boundingRectangle.Height > 100.0) && !(boundingRectangle.Left < (double)(x - 2)) && !(boundingRectangle.Right > (double)(x + width + 2)) && !(boundingRectangle.Top < (double)(y - 2)) && !(boundingRectangle.Bottom > (double)(y + height + 2)))
					{
						string text = ReadText(item, current);
						if (text.Length != 0)
						{
							list.Add(new GridCandidate(text, (int)Math.Round(boundingRectangle.Left), (int)Math.Round(boundingRectangle.Top), (int)Math.Round(boundingRectangle.Width), (int)Math.Round(boundingRectangle.Height), current.AutomationId ?? string.Empty));
						}
					}
				}
				catch (ElementNotAvailableException)
				{
				}
				catch
				{
				}
			}
			List<GridCandidate> list2 = (from @group in (from candidate in list
					orderby candidate.Top, candidate.Left
					select candidate).GroupBy<GridCandidate, string>((GridCandidate candidate) => $"{candidate.Left / 3}:{candidate.Top / 3}:{candidate.Text}", StringComparer.OrdinalIgnoreCase)
				select @group.OrderBy((GridCandidate candidate) => candidate.Width * candidate.Height).First()).ToList();
			if (list2.Count == 0)
			{
				return UiaGridTableReadResult.Failure("UI Automation did not expose text cells in the taught Grid.");
			}
			int tolerance = Math.Max(8, (int)Math.Round(list2.Average((GridCandidate candidate) => candidate.Height) * 0.8));
			int headerLimit = y + Math.Clamp(height / 3, 48, 140);
			List<GridCandidate> list3 = (from row in GroupRows(list2.Where((GridCandidate candidate) => candidate.Top < headerLimit).ToList(), tolerance)
				where row.Count >= 2
				orderby row.Min((GridCandidate candidate) => candidate.Top)
				select row).FirstOrDefault();
			if (list3 == null)
			{
				return UiaGridTableReadResult.Failure("UI Automation did not expose a complete header row.");
			}
			List<GridCandidate> source = list3.OrderBy((GridCandidate candidate) => candidate.Left).ToList();
			List<GridCandidate> list4 = (from @group in source.GroupBy<GridCandidate, string>((GridCandidate candidate) => candidate.Text, StringComparer.OrdinalIgnoreCase)
				select @group.First()).ToList();
			if (list4.Count < 2)
			{
				return UiaGridTableReadResult.Failure("UI Automation did not expose enough columns.");
			}
			int headerBottom = source.Max((GridCandidate candidate) => candidate.Top + candidate.Height);
			List<GridCandidate> list5 = list2.Where((GridCandidate candidate) => candidate.Top >= headerBottom).ToList();
			List<GridCandidate> list6 = list5.Where((GridCandidate candidate) => candidate.AutomationId.Contains(".body", StringComparison.OrdinalIgnoreCase) || candidate.AutomationId.Contains("body:", StringComparison.OrdinalIgnoreCase)).ToList();
			if (list6.Count > 0)
			{
				list5 = list6;
			}
			List<IReadOnlyList<string>> list7 = new List<IReadOnlyList<string>>();
			foreach (List<GridCandidate> item2 in GroupRows(list5, tolerance))
			{
				string[] array = Enumerable.Repeat(string.Empty, list4.Count).ToArray();
				foreach (GridCandidate item3 in item2)
				{
					int num3 = FindNearestColumn(item3, list4);
					if (num3 >= 0 && (string.IsNullOrWhiteSpace(array[num3]) || item3.Width * item3.Height < list4[num3].Width * list4[num3].Height))
					{
						array[num3] = item3.Text;
					}
				}
				if (array.Any((string value) => !string.IsNullOrWhiteSpace(value)))
				{
					list7.Add(array);
				}
			}
			if (((list7.Count != 0) ? list7.Max((IReadOnlyList<string> row) => row.Count((string value) => !string.IsNullOrWhiteSpace(value))) : 0) < Math.Min(2, list4.Count))
			{
				return UiaGridTableReadResult.Failure("UI Automation exposed fewer than two data cells per row.");
			}
			return UiaGridTableReadResult.Success(list4.Select((GridCandidate candidate, int index) => string.IsNullOrWhiteSpace(candidate.Text) ? $"Column {index + 1}" : candidate.Text).ToList(), list7);
		}
		catch (Exception ex2)
		{
			return UiaGridTableReadResult.Failure(ex2.Message);
		}
	}

	private static string ReadText(AutomationElement element, AutomationElement.AutomationElementInformation current)
	{
		string text = Normalize(current.Name);
		string text2 = string.Empty;
		string text3 = Normalize(current.HelpText);
		try
		{
			if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject) && patternObject is ValuePattern { Current: var current2 })
			{
				text2 = Normalize(current2.Value);
			}
		}
		catch
		{
		}
		string text4 = text;
		if (text2.Length > text4.Length && (!text4.EndsWith("...") || text2.StartsWith(text4.TrimEnd('.'))))
		{
			text4 = text2;
		}
		if (text3.Length > text4.Length && (!text4.EndsWith("...") || text3.StartsWith(text4.TrimEnd('.'))))
		{
			text4 = text3;
		}
		if (text4.Length > 0)
		{
			return text4;
		}
		try
		{
			if (element.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject2) && patternObject2 is TextPattern textPattern)
			{
				return Normalize(textPattern.DocumentRange.GetText(-1));
			}
		}
		catch
		{
		}
		return string.Empty;
	}

	private static int FindNearestColumn(GridCandidate candidate, IReadOnlyList<GridCandidate> columns)
	{
		if (columns.Count == 0)
		{
			return -1;
		}
		double num = (double)candidate.Left + (double)candidate.Width / 2.0;
		int result = 0;
		double num2 = double.MaxValue;
		for (int i = 0; i < columns.Count; i++)
		{
			double num3 = (double)columns[i].Left + (double)columns[i].Width / 2.0;
			double num4 = Math.Abs(num - num3);
			if (num4 < num2)
			{
				num2 = num4;
				result = i;
			}
		}
		return result;
	}

	private static AutomationElement FindWindowRoot(AutomationElement start)
	{
		TreeWalker rawViewWalker = TreeWalker.RawViewWalker;
		AutomationElement automationElement = start;
		for (int i = 0; i < 16; i++)
		{
			try
			{
				if (automationElement.Current.ControlType == ControlType.Window)
				{
					return automationElement;
				}
				AutomationElement parent = rawViewWalker.GetParent(automationElement);
				if (parent == null)
				{
					return automationElement;
				}
				automationElement = parent;
			}
			catch
			{
				return automationElement;
			}
		}
		return automationElement;
	}

	private static List<List<GridCandidate>> GroupRows(List<GridCandidate> candidates, int tolerance)
	{
		List<List<GridCandidate>> list = new List<List<GridCandidate>>();
		foreach (GridCandidate item in from item in candidates
			orderby item.Top, item.Left
			select item)
		{
			List<GridCandidate> list2 = list.LastOrDefault();
			if (list2 == null || item.Top - list2[0].Top > tolerance)
			{
				int num = 1;
				List<GridCandidate> list3 = new List<GridCandidate>(num);
				CollectionsMarshal.SetCount(list3, num);
				CollectionsMarshal.AsSpan(list3)[0] = item;
				list.Add(list3);
			}
			else
			{
				list2.Add(item);
			}
		}
		return list;
	}

	private static string Normalize(string? value)
	{
		return string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}
}
