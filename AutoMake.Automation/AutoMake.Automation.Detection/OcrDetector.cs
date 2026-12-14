using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;
using Tesseract;

namespace AutoMake.Automation.Detection;

public class OcrDetector
{
	private static string TessDataPath => Path.Combine(AppContext.BaseDirectory, "tessdata");

	public Task<DetectionResult> FindAsync(OcrTarget target, SearchRegion? region, CancellationToken ct)
	{
		try
		{
			if (!Directory.Exists(TessDataPath))
			{
				return Task.FromResult(DetectionResult.Failure("Tessdata not found at: " + TessDataPath));
			}
			using Bitmap bitmap = CaptureRegion(region);
			using MemoryStream memoryStream = new MemoryStream();
			bitmap.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
			byte[] bytes = memoryStream.ToArray();
			using TesseractEngine tesseractEngine = new TesseractEngine(TessDataPath, target.Language, EngineMode.Default);
			using Pix image = Pix.LoadFromMemory(bytes);
			using Page page = tesseractEngine.Process(image);
			using ResultIterator resultIterator = page.GetIterator();
			resultIterator.Begin();
			do
			{
				if (resultIterator.TryGetBoundingBox(PageIteratorLevel.Word, out var bounds))
				{
					string text = resultIterator.GetText(PageIteratorLevel.Word)?.Trim() ?? "";
					string matchMode = target.MatchMode;
					if ((matchMode == "Exact") ? text.Equals(target.SearchText, StringComparison.OrdinalIgnoreCase) : ((!(matchMode == "StartsWith")) ? text.Contains(target.SearchText, StringComparison.OrdinalIgnoreCase) : text.StartsWith(target.SearchText, StringComparison.OrdinalIgnoreCase)))
					{
						int num = region?.X ?? 0;
						int num2 = region?.Y ?? 0;
						Rectangle value = new Rectangle(bounds.X1 + num, bounds.Y1 + num2, bounds.X2 - bounds.X1, bounds.Y2 - bounds.Y1);
						return Task.FromResult(new DetectionResult
						{
							Found = true,
							UsedMethod = DetectionMethod.OCR,
							BoundingBox = value,
							ExtractedText = text
						});
					}
				}
			}
			while (resultIterator.Next(PageIteratorLevel.Word));
			return Task.FromResult(DetectionResult.Failure("OCR: '" + target.SearchText + "' not found"));
		}
		catch (Exception ex)
		{
			return Task.FromResult(DetectionResult.Failure("OCR error: " + ex.Message));
		}
	}

	public Task<string> ExtractAllTextAsync(SearchRegion? region)
	{
		try
		{
			if (!Directory.Exists(TessDataPath))
			{
				return Task.FromResult(string.Empty);
			}
			using Bitmap bitmap = CaptureRegion(region);
			using MemoryStream memoryStream = new MemoryStream();
			bitmap.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
			using TesseractEngine tesseractEngine = new TesseractEngine(TessDataPath, "eng", EngineMode.Default);
			using Pix image = Pix.LoadFromMemory(memoryStream.ToArray());
			using Page page = tesseractEngine.Process(image);
			return Task.FromResult(page.GetText());
		}
		catch
		{
			return Task.FromResult(string.Empty);
		}
	}

	private static Bitmap CaptureRegion(SearchRegion? region)
	{
		if (region != null)
		{
			Bitmap bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
			using Graphics graphics = Graphics.FromImage(bitmap);
			graphics.CopyFromScreen(region.X, region.Y, 0, 0, new Size(region.Width, region.Height));
			return bitmap;
		}
		Rectangle virtualScreenBounds = ScreenCapture.GetVirtualScreenBounds();
		Bitmap bitmap2 = new Bitmap(virtualScreenBounds.Width, virtualScreenBounds.Height, PixelFormat.Format32bppArgb);
		using Graphics graphics2 = Graphics.FromImage(bitmap2);
		graphics2.CopyFromScreen(virtualScreenBounds.Left, virtualScreenBounds.Top, 0, 0, virtualScreenBounds.Size);
		return bitmap2;
	}
}
