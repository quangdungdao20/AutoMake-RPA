using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace AutoMake.Automation.Actions;

public static class UiaGridHeaderReader
{
	private readonly record struct HeaderCandidate(string Name, int Left, int Top, int Width, int Height);

	private readonly record struct HeaderSnapshot(IReadOnlyList<string> Headers, GridHeaderGeometry? Geometry)
	{
		public static HeaderSnapshot Empty { get; } = new HeaderSnapshot(Array.Empty<string>(), null);
	}

	public static IReadOnlyList<string> ReadHeaders(int x, int y, int width, int height, int expectedColumns)
	{
		return ReadSnapshot(x, y, width, height, expectedColumns).Headers;
	}

	public static bool TryGetHeaderGeometry(int x, int y, int width, int height, out GridHeaderGeometry geometry)
	{
		GridHeaderGeometry? geometry2 = ReadSnapshot(x, y, width, height, 2).Geometry;
		if (geometry2.HasValue)
		{
			GridHeaderGeometry valueOrDefault = geometry2.GetValueOrDefault();
			geometry = valueOrDefault;
			return true;
		}
		geometry = default(GridHeaderGeometry);
		return false;
	}

	private static HeaderSnapshot ReadSnapshot(int x, int y, int width, int height, int expectedColumns)
	{
		if (width < 2 || height < 2)
		{
			return HeaderSnapshot.Empty;
		}
		try
		{
			AutomationElement automationElement = AutomationElement.FromPoint(new Point(x + Math.Clamp(width / 2, 1, Math.Max(1, width - 1)), y + Math.Clamp(Math.Min(height / 5, 48), 1, Math.Max(1, height - 1))));
			if (automationElement == null)
			{
				return HeaderSnapshot.Empty;
			}
			AutomationElement automationElement2 = FindWindowRoot(automationElement);
			int num = y + Math.Clamp(height / 3, 48, 140);
			List<HeaderCandidate> list = new List<HeaderCandidate>();
			foreach (AutomationElement item in automationElement2.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition))
			{
				try
				{
					AutomationElement.AutomationElementInformation current = item.Current;
					string text = Normalize(current.Name);
					Rect boundingRectangle = current.BoundingRectangle;
					if (text.Length != 0 && !(boundingRectangle.Width < 2.0) && !(boundingRectangle.Height < 2.0) && !(boundingRectangle.Left < (double)(x - 2)) && !(boundingRectangle.Right > (double)(x + width + 2)) && !(boundingRectangle.Top < (double)(y - 2)) && !(boundingRectangle.Bottom > (double)num) && !(boundingRectangle.Height > 80.0))
					{
						list.Add(new HeaderCandidate(text, (int)Math.Round(boundingRectangle.Left), (int)Math.Round(boundingRectangle.Top), (int)Math.Round(boundingRectangle.Width), (int)Math.Round(boundingRectangle.Height)));
					}
				}
				catch (ElementNotAvailableException)
				{
				}
				catch
				{
				}
			}
			if (list.Count == 0)
			{
				return HeaderSnapshot.Empty;
			}
			List<HeaderCandidate> source = (from @group in (from item in list
					orderby item.Top, item.Left
					select item).GroupBy<HeaderCandidate, string>((HeaderCandidate item) => $"{item.Left / 3}:{item.Top / 3}:{item.Name}", StringComparer.OrdinalIgnoreCase)
				select @group.OrderBy((HeaderCandidate item) => item.Width * item.Height).First()).ToList();
			int tolerance = Math.Max(8, (int)Math.Round(source.Average((HeaderCandidate item) => item.Height) * 0.8));
			List<List<HeaderCandidate>> source2 = GroupRows(source, tolerance);
			int minimumHeaders = Math.Min(2, Math.Max(2, expectedColumns));
			List<HeaderCandidate> list2 = (from row in source2
				where row.Count >= minimumHeaders
				orderby row.Min((HeaderCandidate item) => item.Top)
				select row).FirstOrDefault();
			if (list2 == null)
			{
				return HeaderSnapshot.Empty;
			}
			List<HeaderCandidate> list3 = list2.OrderBy((HeaderCandidate item) => item.Left).ToList();
			List<string> list4 = (from @group in list3.GroupBy<HeaderCandidate, string>((HeaderCandidate item) => item.Name, StringComparer.OrdinalIgnoreCase)
				select @group.First().Name).ToList();
			if (list4.Count < 2)
			{
				return HeaderSnapshot.Empty;
			}
			HeaderCandidate headerCandidate = list3[0];
			int height2 = Math.Max(1, list3.Max((HeaderCandidate item) => item.Height));
			GridHeaderGeometry value = new GridHeaderGeometry(headerCandidate.Left + Math.Max(1, headerCandidate.Width / 2), list3.Max((HeaderCandidate item) => item.Top + item.Height), height2);
			return new HeaderSnapshot(list4, value);
		}
		catch
		{
			return HeaderSnapshot.Empty;
		}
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

	private static List<List<HeaderCandidate>> GroupRows(List<HeaderCandidate> source, int tolerance)
	{
		List<List<HeaderCandidate>> list = new List<List<HeaderCandidate>>();
		foreach (HeaderCandidate item in from item in source
			orderby item.Top, item.Left
			select item)
		{
			List<HeaderCandidate> list2 = list.LastOrDefault();
			if (list2 == null || item.Top - list2[0].Top > tolerance)
			{
				int num = 1;
				List<HeaderCandidate> list3 = new List<HeaderCandidate>(num);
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
		return string.Join(' ', (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}
}
