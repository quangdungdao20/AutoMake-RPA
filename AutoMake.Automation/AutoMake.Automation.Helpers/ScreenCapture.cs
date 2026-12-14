using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace AutoMake.Automation.Helpers;

public static class ScreenCapture
{
	private const uint SRCCOPY = 13369376u;

	private const int SM_XVIRTUALSCREEN = 76;

	private const int SM_YVIRTUALSCREEN = 77;

	private const int SM_CXVIRTUALSCREEN = 78;

	private const int SM_CYVIRTUALSCREEN = 79;

	[DllImport("user32.dll")]
	private static extern nint GetDesktopWindow();

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint hwnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hwnd, nint hdc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleBitmap(nint hdc, int w, int h);

	[DllImport("gdi32.dll")]
	private static extern nint SelectObject(nint hdc, nint obj);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint obj);

	[DllImport("gdi32.dll")]
	private static extern bool BitBlt(nint dst, int dstX, int dstY, int w, int h, nint src, int srcX, int srcY, uint rop);

	public static Bitmap CaptureFullScreen()
	{
		Rectangle virtualScreenBounds = GetVirtualScreenBounds();
		return CaptureRegion(virtualScreenBounds.X, virtualScreenBounds.Y, virtualScreenBounds.Width, virtualScreenBounds.Height);
	}

	public static Rectangle GetVirtualScreenBounds()
	{
		return new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
	}

	public static Bitmap CaptureRegion(int x, int y, int w, int h)
	{
		nint desktopWindow = GetDesktopWindow();
		nint dC = GetDC(desktopWindow);
		nint num = CreateCompatibleDC(dC);
		nint num2 = CreateCompatibleBitmap(dC, w, h);
		nint obj = SelectObject(num, num2);
		BitBlt(num, 0, 0, w, h, dC, x, y, 13369376u);
		SelectObject(num, obj);
		DeleteDC(num);
		ReleaseDC(desktopWindow, dC);
		Bitmap result = Image.FromHbitmap(num2);
		DeleteObject(num2);
		return result;
	}

	public static string ToBase64Png(Bitmap bmp)
	{
		using MemoryStream memoryStream = new MemoryStream();
		bmp.Save(memoryStream, ImageFormat.Png);
		return Convert.ToBase64String(memoryStream.ToArray());
	}

	public static Bitmap FromBase64(string base64)
	{
		return new Bitmap(new MemoryStream(Convert.FromBase64String(base64)));
	}

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int nIndex);
}
