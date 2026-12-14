using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;

namespace AutoMake.Automation.Detection;

public class ImageRecognitionDetector
{
	public Task<DetectionResult> FindAsync(ImageRecognitionTarget target, CancellationToken ct)
	{
		try
		{
			if (!File.Exists(target.TemplateImagePath))
			{
				return Task.FromResult(DetectionResult.Failure("Template image not found: " + target.TemplateImagePath));
			}
			using Bitmap src = CaptureScreen(target.SearchRegion);
			using Mat mat = src.ToMat();
			using Bitmap src2 = new Bitmap(target.TemplateImagePath);
			using Mat mat2 = src2.ToMat();
			using Mat mat3 = new Mat();
			Cv2.MatchTemplate(mat, mat2, mat3, TemplateMatchModes.CCoeffNormed);
			Cv2.MinMaxLoc(mat3, out var _, out var maxVal, out var _, out var maxLoc);
			if (maxVal >= target.ConfidenceThreshold)
			{
				int num = target.SearchRegion?.X ?? 0;
				int num2 = target.SearchRegion?.Y ?? 0;
				Rectangle box = new Rectangle(maxLoc.X + num, maxLoc.Y + num2, mat2.Width, mat2.Height);
				return Task.FromResult(DetectionResult.Success(DetectionMethod.ImageRecognition, box));
			}
			return Task.FromResult(DetectionResult.Failure($"Image not found (confidence: {maxVal:F2}, required: {target.ConfidenceThreshold})"));
		}
		catch (Exception ex)
		{
			return Task.FromResult(DetectionResult.Failure("ImageRecognition error: " + ex.Message));
		}
	}

	private static Bitmap CaptureScreen(SearchRegion? region)
	{
		if (region != null)
		{
			Bitmap bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
			using Graphics graphics = Graphics.FromImage(bitmap);
			graphics.CopyFromScreen(region.X, region.Y, 0, 0, new System.Drawing.Size(region.Width, region.Height));
			return bitmap;
		}
		Rectangle virtualScreenBounds = ScreenCapture.GetVirtualScreenBounds();
		Bitmap bitmap2 = new Bitmap(virtualScreenBounds.Width, virtualScreenBounds.Height, PixelFormat.Format32bppArgb);
		using Graphics graphics2 = Graphics.FromImage(bitmap2);
		graphics2.CopyFromScreen(virtualScreenBounds.Left, virtualScreenBounds.Top, 0, 0, virtualScreenBounds.Size);
		return bitmap2;
	}

	public static Bitmap CaptureRegion(Rectangle rect)
	{
		Bitmap bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, rect.Size);
		return bitmap;
	}

	public static void SaveScreenshot(string path)
	{
		using Bitmap bitmap = CaptureRegion(ScreenCapture.GetVirtualScreenBounds());
		bitmap.Save(path, ImageFormat.Png);
	}
}
