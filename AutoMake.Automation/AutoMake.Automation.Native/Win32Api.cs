using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AutoMake.Automation.Native;

public static class Win32Api
{
	public delegate bool EnumWindowsProc(nint hWnd, nint lParam);

	public struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	public struct POINT
	{
		public int X;

		public int Y;
	}

	public struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	[StructLayout(LayoutKind.Explicit)]
	public struct INPUT
	{
		[FieldOffset(0)]
		public uint type;

		[FieldOffset(8)]
		public MOUSEINPUT mi;
	}

	public const uint GW_HWNDNEXT = 2u;

	private static readonly nint DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

	public const uint KEYEVENTF_EXTENDEDKEY = 1u;

	public const uint KEYEVENTF_KEYUP = 2u;

	public const uint SPI_GETWORKAREA = 48u;

	public const uint SWP_SHOWWINDOW = 64u;

	public const uint SWP_FRAMECHANGED = 32u;

	public const uint SWP_ASYNCWINDOWPOS = 16384u;

	public static readonly nint HWND_TOP = IntPtr.Zero;

	public const int SW_SHOW = 5;

	public const int SW_MINIMIZE = 6;

	public const int SW_MAXIMIZE = 3;

	public const int SW_RESTORE = 9;

	public const int SW_SHOWNORMAL = 1;

	public const uint MOUSEEVENTF_LEFTDOWN = 2u;

	public const uint MOUSEEVENTF_LEFTUP = 4u;

	public const uint MOUSEEVENTF_RIGHTDOWN = 8u;

	public const uint MOUSEEVENTF_RIGHTUP = 16u;

	public const uint MOUSEEVENTF_MIDDLEDOWN = 32u;

	public const uint MOUSEEVENTF_MIDDLEUP = 64u;

	public const uint MOUSEEVENTF_MOVE = 1u;

	public const uint MOUSEEVENTF_MOVE_NOCOALESCE = 8192u;

	public const uint MOUSEEVENTF_WHEEL = 2048u;

	public const uint MOUSEEVENTF_ABSOLUTE = 32768u;

	public const uint MOUSEEVENTF_VIRTUALDESK = 16384u;

	public const int SM_CXSCREEN = 0;

	public const int SM_CYSCREEN = 1;

	public const int SM_XVIRTUALSCREEN = 76;

	public const int SM_YVIRTUALSCREEN = 77;

	public const int SM_CXVIRTUALSCREEN = 78;

	public const int SM_CYVIRTUALSCREEN = 79;

	private const uint INPUT_MOUSE = 0u;

	private const uint ABS = 49152u;

	private const uint GA_ROOT = 2u;

	public const uint GMEM_MOVEABLE = 2u;

	public const uint CF_UNICODETEXT = 13u;

	[DllImport("user32.dll")]
	public static extern bool SetForegroundWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

	[DllImport("user32.dll")]
	public static extern bool BringWindowToTop(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint FindWindow(string? lpClassName, string? lpWindowName);

	[DllImport("user32.dll")]
	public static extern bool ShowWindow(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	public static extern bool ShowWindowAsync(nint hWnd, int nCmdShow);

	[DllImport("user32.dll")]
	public static extern bool GetWindowRect(nint hWnd, out RECT rect);

	[DllImport("user32.dll")]
	public static extern bool IsWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool IsWindowVisible(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	public static extern bool PostMessage(nint hWnd, uint Msg, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	public static extern nint SendMessage(nint hWnd, uint Msg, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	public static extern bool InvalidateRect(nint hWnd, nint lpRect, bool bErase);

	[DllImport("user32.dll")]
	public static extern bool UpdateWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref RECT pvParam, uint fWinIni);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

	[DllImport("user32.dll")]
	public static extern bool IsIconic(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool IsZoomed(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint GetTopWindow(nint hWnd);

	[DllImport("user32.dll")]
	public static extern nint GetWindow(nint hWnd, uint uCmd);

	public static nint FindExternalWindowAtPoint(int x, int y)
	{
		uint processId = (uint)Environment.ProcessId;
		for (nint num = GetTopWindow(IntPtr.Zero); num != IntPtr.Zero; num = GetWindow(num, 2u))
		{
			if (IsWindowVisible(num) && GetWindowRect(num, out var rect) && x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Bottom)
			{
				GetWindowThreadProcessId(num, out var lpdwProcessId);
				if (lpdwProcessId != 0 && lpdwProcessId != processId)
				{
					return num;
				}
			}
		}
		return IntPtr.Zero;
	}

	[DllImport("user32.dll")]
	public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

	[DllImport("user32.dll")]
	public static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

	[DllImport("user32.dll")]
	public static extern int GetWindowTextLength(nint hWnd);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	public static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

	[DllImport("user32.dll")]
	public static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

	[DllImport("user32.dll")]
	public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);

	[DllImport("user32.dll")]
	public static extern bool SetCursorPos(int X, int Y);

	[DllImport("user32.dll")]
	public static extern bool GetCursorPos(out POINT lpPoint);

	[DllImport("user32.dll")]
	public static extern nint WindowFromPoint(POINT point);

	[DllImport("user32.dll")]
	public static extern nint GetAncestor(nint hWnd, uint gaFlags);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

	[DllImport("user32.dll")]
	public static extern int GetSystemMetrics(int nIndex);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern nint SetThreadDpiAwarenessContext(nint dpiContext);

	private static (int nx, int ny) NormalizeCoords(int x, int y)
	{
		nint num = IntPtr.Zero;
		try
		{
			num = SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
		}
		catch
		{
		}
		int num2 = GetSystemMetrics(76);
		int num3 = GetSystemMetrics(77);
		int num4 = GetSystemMetrics(78);
		int num5 = GetSystemMetrics(79);
		if (num != IntPtr.Zero)
		{
			try
			{
				SetThreadDpiAwarenessContext(num);
			}
			catch
			{
			}
		}
		if (num4 <= 1)
		{
			num2 = 0;
			num4 = 1920;
		}
		if (num5 <= 1)
		{
			num3 = 0;
			num5 = 1080;
		}
		return (nx: (int)(65535L * (long)Math.Clamp(x - num2, 0, num4 - 1) / (num4 - 1)), ny: (int)(65535L * (long)Math.Clamp(y - num3, 0, num5 - 1) / (num5 - 1)));
	}

	private static INPUT MouseInput(int nx, int ny, uint flags)
	{
		return new INPUT
		{
			type = 0u,
			mi = new MOUSEINPUT
			{
				dx = nx,
				dy = ny,
				dwFlags = flags
			}
		};
	}

	public static void SendAbsoluteClick(int x, int y, uint downFlag, uint upFlag, int clickCount = 1)
	{
		bool flag = IsTaskbarPoint(x, y);
		(int nx, int ny) tuple = NormalizeCoords(x, y);
		int item = tuple.nx;
		int item2 = tuple.ny;
		int cbSize = Marshal.SizeOf<INPUT>();
		if (!GetCursorPos(out var lpPoint) || Math.Abs(lpPoint.X - x) > 4 || Math.Abs(lpPoint.Y - y) > 4)
		{
			SendInput(1u, new INPUT[1] { MouseInput(item, item2, 49153u) }, cbSize);
			if (flag)
			{
				Thread.Sleep(80);
				SendInput(1u, new INPUT[1] { MouseInput(item, item2, 49153u) }, cbSize);
				Thread.Sleep(400);
			}
			else
			{
				Thread.Sleep(100);
			}
		}
		for (int i = 0; i < clickCount; i++)
		{
			SendInput(1u, new INPUT[1] { MouseInput(item, item2, downFlag | 0xC000) }, cbSize);
			Thread.Sleep(flag ? 150 : 80);
			SendInput(1u, new INPUT[1] { MouseInput(item, item2, upFlag | 0xC000) }, cbSize);
			if (i < clickCount - 1)
			{
				Thread.Sleep(flag ? 300 : 200);
			}
		}
	}

	public static bool IsTaskbarPoint(int x, int y)
	{
		nint num = WindowFromPoint(new POINT
		{
			X = x,
			Y = y
		});
		if (num == IntPtr.Zero)
		{
			return false;
		}
		nint ancestor = GetAncestor(num, 2u);
		return IsShellWindow((ancestor == IntPtr.Zero) ? num : ancestor);
	}

	public static void SendAbsoluteMove(int x, int y)
	{
		var (nx, ny) = NormalizeCoords(x, y);
		SendInput(1u, new INPUT[1] { MouseInput(nx, ny, 49153u) }, Marshal.SizeOf<INPUT>());
	}

	public static void SendAbsoluteMoveNoCoalesce(int x, int y)
	{
		var (nx, ny) = NormalizeCoords(x, y);
		SendInput(1u, new INPUT[1] { MouseInput(nx, ny, 57345u) }, Marshal.SizeOf<INPUT>());
	}

	public static void SendAbsoluteWheel(int x, int y, int wheelDelta, bool waitForHover = true)
	{
		(int nx, int ny) tuple = NormalizeCoords(x, y);
		int item = tuple.nx;
		int item2 = tuple.ny;
		int cbSize = Marshal.SizeOf<INPUT>();
		SendInput(1u, new INPUT[1] { MouseInput(item, item2, 49153u) }, cbSize);
		if (waitForHover)
		{
			Thread.Sleep(80);
		}
		INPUT iNPUT = new INPUT
		{
			type = 0u,
			mi = new MOUSEINPUT
			{
				mouseData = (uint)wheelDelta,
				dwFlags = 2048u
			}
		};
		SendInput(1u, new INPUT[1] { iNPUT }, cbSize);
	}

	public static void SendAbsoluteButtonEvent(int x, int y, uint buttonFlag)
	{
		var (nx, ny) = NormalizeCoords(x, y);
		SendInput(1u, new INPUT[1] { MouseInput(nx, ny, buttonFlag | 0xC000) }, Marshal.SizeOf<INPUT>());
	}

	public static void FocusWindowForce(nint hWnd)
	{
		if (IsIconic(hWnd))
		{
			ShowWindow(hWnd, 9);
		}
		uint lpdwProcessId;
		uint windowThreadProcessId = GetWindowThreadProcessId(GetForegroundWindow(), out lpdwProcessId);
		uint windowThreadProcessId2 = GetWindowThreadProcessId(hWnd, out lpdwProcessId);
		bool num = windowThreadProcessId != windowThreadProcessId2 && AttachThreadInput(windowThreadProcessId, windowThreadProcessId2, fAttach: true);
		BringWindowToTop(hWnd);
		SetForegroundWindow(hWnd);
		if (num)
		{
			AttachThreadInput(windowThreadProcessId, windowThreadProcessId2, fAttach: false);
		}
	}

	public static bool IsRealAppWindow(nint hWnd)
	{
		if (!IsWindowVisible(hWnd))
		{
			return false;
		}
		if (string.IsNullOrWhiteSpace(GetWindowTitle(hWnd)))
		{
			return false;
		}
		GetWindowRect(hWnd, out var rect);
		return (long)(rect.Right - rect.Left) * (long)(rect.Bottom - rect.Top) > 0;
	}

	public static bool ActivateWindowUnderCursor()
	{
		if (!GetCursorPos(out var lpPoint))
		{
			return false;
		}
		nint ancestor = GetAncestor(WindowFromPoint(lpPoint), 2u);
		if (ancestor == IntPtr.Zero || ancestor == GetForegroundWindow())
		{
			return false;
		}
		if (IsShellWindow(ancestor))
		{
			return false;
		}
		FocusWindowForce(ancestor);
		return true;
	}

	private static bool IsShellWindow(nint hWnd)
	{
		StringBuilder stringBuilder = new StringBuilder(96);
		GetClassName(hWnd, stringBuilder, stringBuilder.Capacity);
		string text = stringBuilder.ToString();
		bool flag = ((text == "Shell_TrayWnd" || text == "Shell_SecondaryTrayWnd") ? true : false);
		if (!flag && !text.Contains("TrayNotify", StringComparison.Ordinal))
		{
			return text.Contains("Overflow", StringComparison.Ordinal);
		}
		return true;
	}

	public static List<nint> GetAllWindows()
	{
		List<nint> list = new List<nint>();
		EnumWindows(delegate(nint hWnd, nint _)
		{
			if (IsWindowVisible(hWnd))
			{
				list.Add(hWnd);
			}
			return true;
		}, IntPtr.Zero);
		return list;
	}

	public static List<nint> GetAllWindowsIncludingHidden()
	{
		List<nint> list = new List<nint>();
		EnumWindows(delegate(nint hWnd, nint _)
		{
			list.Add(hWnd);
			return true;
		}, IntPtr.Zero);
		return list;
	}

	public static uint GetProcessId(nint hWnd)
	{
		GetWindowThreadProcessId(hWnd, out var lpdwProcessId);
		return lpdwProcessId;
	}

	public static string GetWindowTitle(nint hWnd)
	{
		int windowTextLength = GetWindowTextLength(hWnd);
		if (windowTextLength == 0)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(windowTextLength + 1);
		GetWindowText(hWnd, stringBuilder, stringBuilder.Capacity);
		return stringBuilder.ToString();
	}

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool OpenClipboard(nint hWnd);

	[DllImport("user32.dll")]
	public static extern bool CloseClipboard();

	[DllImport("user32.dll")]
	public static extern bool EmptyClipboard();

	[DllImport("user32.dll")]
	public static extern nint SetClipboardData(uint uFormat, nint hMem);

	[DllImport("kernel32.dll")]
	public static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

	[DllImport("kernel32.dll")]
	public static extern nint GlobalLock(nint hMem);

	[DllImport("kernel32.dll")]
	public static extern bool GlobalUnlock(nint hMem);

	[DllImport("kernel32.dll")]
	public static extern nint GlobalFree(nint hMem);

	[DllImport("user32.dll")]
	public static extern nint GetClipboardData(uint uFormat);

	[DllImport("user32.dll")]
	public static extern bool IsClipboardFormatAvailable(uint format);

	public static string GetUnicodeClipboardText()
	{
		if (!IsClipboardFormatAvailable(13u))
		{
			return "";
		}
		for (int i = 0; i < 10; i++)
		{
			if (OpenClipboard(IntPtr.Zero))
			{
				try
				{
					nint clipboardData = GetClipboardData(13u);
					if (clipboardData == IntPtr.Zero)
					{
						return "";
					}
					nint num = GlobalLock(clipboardData);
					if (num != IntPtr.Zero)
					{
						try
						{
							return Marshal.PtrToStringUni(num) ?? "";
						}
						finally
						{
							GlobalUnlock(clipboardData);
						}
					}
					return "";
				}
				finally
				{
					CloseClipboard();
				}
			}
			Thread.Sleep(20);
		}
		return "";
	}

	public static bool SetUnicodeClipboard(string text)
	{
		byte[] bytes = Encoding.Unicode.GetBytes(text + "\0");
		if (!OpenClipboard(IntPtr.Zero))
		{
			return false;
		}
		try
		{
			EmptyClipboard();
			nint num = GlobalAlloc(2u, (nuint)bytes.Length);
			if (num == IntPtr.Zero)
			{
				return false;
			}
			nint num2 = GlobalLock(num);
			if (num2 == IntPtr.Zero)
			{
				GlobalFree(num);
				return false;
			}
			try
			{
				Marshal.Copy(bytes, 0, num2, bytes.Length);
			}
			finally
			{
				GlobalUnlock(num);
			}
			if (SetClipboardData(13u, num) == IntPtr.Zero)
			{
				GlobalFree(num);
				return false;
			}
			return true;
		}
		finally
		{
			CloseClipboard();
		}
	}
}
