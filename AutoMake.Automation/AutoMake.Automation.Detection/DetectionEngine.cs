using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Detection;

public class DetectionEngine(UIAutomationDetector uiaDetector, ImageRecognitionDetector imageDetector, OcrDetector ocrDetector) : IDetectionEngine
{
	public async Task<DetectionResult> FindElementAsync(DetectionTarget target, int timeoutMs = 5000, CancellationToken ct = default(CancellationToken))
	{
		List<DetectionMethod> list = new List<DetectionMethod> { target.DetectionMethod };
		list.AddRange(target.FallbackMethods.Where((DetectionMethod m) => m != target.DetectionMethod));
		List<string> errors = new List<string>();
		foreach (DetectionMethod method in list)
		{
			ct.ThrowIfCancellationRequested();
			DetectionResult detectionResult = await TryDetect(method, target, timeoutMs, ct);
			if (detectionResult.Found)
			{
				return detectionResult;
			}
			errors.Add(detectionResult.ErrorMessage ?? $"{method}: unknown error");
		}
		return DetectionResult.Failure(string.Join(" | ", errors));
	}

	public async Task<bool> ExistsAsync(DetectionTarget target, CancellationToken ct = default(CancellationToken))
	{
		return (await FindElementAsync(target, 5000, ct)).Found;
	}

	public async Task<string?> ExtractTextAsync(DetectionTarget target, CancellationToken ct = default(CancellationToken))
	{
		if (target.Ocr != null)
		{
			return await ocrDetector.ExtractAllTextAsync(target.ImageRecognition?.SearchRegion ?? null);
		}
		return (await FindElementAsync(target, 5000, ct)).ExtractedText;
	}

	private async Task<DetectionResult> TryDetect(DetectionMethod method, DetectionTarget target, int timeoutMs, CancellationToken ct)
	{
		_ = 2;
		try
		{
			DetectionResult result;
			switch (method)
			{
			case DetectionMethod.UIAutomation:
				if (target.UiAutomation != null)
				{
					result = await uiaDetector.FindAsync(target.UiAutomation, timeoutMs, ct);
					break;
				}
				goto default;
			case DetectionMethod.ImageRecognition:
				if (target.ImageRecognition != null)
				{
					result = await imageDetector.FindAsync(target.ImageRecognition, ct);
					break;
				}
				goto default;
			case DetectionMethod.OCR:
				if (target.Ocr != null)
				{
					result = await ocrDetector.FindAsync(target.Ocr, target.ImageRecognition?.SearchRegion, ct);
					break;
				}
				goto default;
			case DetectionMethod.Coordinate:
				if (target.Coordinate != null)
				{
					result = DetectionResult.Success(method, new Rectangle(target.Coordinate.X, target.Coordinate.Y, 1, 1));
					break;
				}
				goto default;
			default:
				result = DetectionResult.Failure($"No target config for method {method}");
				break;
			}
			return result;
		}
		catch (Exception ex)
		{
			return DetectionResult.Failure($"{method} error: {ex.Message}");
		}
	}
}
