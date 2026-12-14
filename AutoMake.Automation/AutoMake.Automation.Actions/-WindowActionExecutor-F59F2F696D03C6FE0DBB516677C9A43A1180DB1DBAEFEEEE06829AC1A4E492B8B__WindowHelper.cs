using System;
using System.Linq;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

internal static class _003CWindowActionExecutor_003EF59F2F696D03C6FE0DBB516677C9A43A1180DB1DBAEFEEEE06829AC1A4E492B8B__WindowHelper
{
	internal static nint FindByTitle(string title)
	{
		if (string.IsNullOrWhiteSpace(title))
		{
			return IntPtr.Zero;
		}
		return (from window in Win32Api.GetAllWindowsIncludingHidden().Select(delegate(nint window)
			{
				string windowTitle = Win32Api.GetWindowTitle(window);
				Win32Api.GetWindowRect(window, out var rect);
				int num = Math.Max(0, rect.Right - rect.Left);
				int num2 = Math.Max(0, rect.Bottom - rect.Top);
				return new
				{
					Handle = window,
					Title = windowTitle,
					IsVisible = Win32Api.IsWindowVisible(window),
					IsExactMatch = windowTitle.Equals(title, StringComparison.OrdinalIgnoreCase),
					Area = (long)num * (long)num2
				};
			})
			where window.Title.Contains(title, StringComparison.OrdinalIgnoreCase)
			orderby window.IsVisible descending, window.IsExactMatch descending, window.Area descending
			select window.Handle).FirstOrDefault();
	}
}
