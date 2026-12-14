using System;
using System.Drawing;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace AutoMake.Automation.Helpers;

public static class ImageMatcher
{
	public readonly record struct MatchResult(bool Found, int CenterX, int CenterY, double Score, string? MatchedImageBase64 = null);

	public static MatchResult Find(Bitmap screen, Bitmap template, double threshold = 0.85)
	{
		using Mat mat = screen.ToMat();
		using Mat mat2 = template.ToMat();
		using Mat mat3 = new Mat();
		using Mat mat4 = new Mat();
		Cv2.CvtColor(mat, mat3, ColorConversionCodes.BGR2GRAY);
		Cv2.CvtColor(mat2, mat4, ColorConversionCodes.BGR2GRAY);
		using Mat mat5 = new Mat();
		Cv2.MatchTemplate(mat3, mat4, mat5, TemplateMatchModes.CCoeffNormed);
		Cv2.MinMaxLoc(mat5, out var _, out var maxVal, out var _, out var maxLoc);
		string matchedImageBase = null;
		try
		{
			int num = Math.Max(0, maxLoc.X);
			int num2 = Math.Max(0, maxLoc.Y);
			int num3 = Math.Min(template.Width, screen.Width - num);
			int num4 = Math.Min(template.Height, screen.Height - num2);
			if (num3 > 0 && num4 > 0)
			{
				using Bitmap bitmap = new Bitmap(num3, num4);
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.DrawImage(screen, new Rectangle(0, 0, num3, num4), new Rectangle(num, num2, num3, num4), GraphicsUnit.Pixel);
				}
				matchedImageBase = ScreenCapture.ToBase64Png(bitmap);
			}
		}
		catch
		{
		}
		if (maxVal >= threshold)
		{
			int centerX = maxLoc.X + mat2.Width / 2;
			int centerY = maxLoc.Y + mat2.Height / 2;
			return new MatchResult(Found: true, centerX, centerY, maxVal, matchedImageBase);
		}
		return new MatchResult(Found: false, 0, 0, maxVal, matchedImageBase);
	}

	public static MatchResult FindFromBase64(string imageDataBase64, double threshold = 0.85, int imageX = 0, int imageY = 0, int imageW = 0, int imageH = 0)
	{
		MatchResult matchResult3;
		using (Bitmap bitmap = ScreenCapture.FromBase64(imageDataBase64))
		{
			if (imageW <= 0 || imageH <= 0)
			{
				Rectangle virtualScreenBounds = ScreenCapture.GetVirtualScreenBounds();
				using Bitmap screen = ScreenCapture.CaptureFullScreen();
				MatchResult matchResult = Find(screen, bitmap, threshold);
				MatchResult matchResult2;
				if (!matchResult.Found)
				{
					matchResult2 = matchResult;
				}
				else
				{
					matchResult3 = matchResult with
					{
						CenterX = matchResult.CenterX + virtualScreenBounds.X,
						CenterY = matchResult.CenterY + virtualScreenBounds.Y
					};
					matchResult2 = matchResult3;
				}
				matchResult3 = matchResult2;
			}
			else
			{
				using Bitmap bitmap2 = ScreenCapture.CaptureRegion(imageX, imageY, imageW, imageH);
				double num = CompareDirectly(bitmap2, bitmap);
				string matchedImageBase = null;
				try
				{
					matchedImageBase = ScreenCapture.ToBase64Png(bitmap2);
				}
				catch
				{
				}
				matchResult3 = ((!(num >= threshold)) ? new MatchResult(Found: false, 0, 0, num, matchedImageBase) : new MatchResult(Found: true, imageX + imageW / 2, imageY + imageH / 2, num, matchedImageBase));
			}
		}
		return matchResult3;
	}

	private static double CompareDirectly(Bitmap a, Bitmap b)
	{
		using Mat mat = a.ToMat();
		using Mat mat2 = b.ToMat();
		using Mat mat3 = new Mat();
		using Mat mat4 = new Mat();
		Cv2.CvtColor(mat, mat3, ColorConversionCodes.BGR2GRAY);
		Cv2.CvtColor(mat2, mat4, ColorConversionCodes.BGR2GRAY);
		using Mat mat5 = new Mat();
		Cv2.Resize(mat4, mat5, new OpenCvSharp.Size(mat3.Width, mat3.Height));
		using Mat mat6 = new Mat();
		Cv2.CopyMakeBorder(mat3, mat6, 1, 1, 1, 1, BorderTypes.Constant, new Scalar(0.0));
		using Mat mat7 = new Mat();
		Cv2.MatchTemplate(mat6, mat5, mat7, TemplateMatchModes.CCoeffNormed);
		Cv2.MinMaxLoc(mat7, out var _, out var maxVal, out var _, out var _);
		return Math.Max(0.0, maxVal);
	}
}
