using AutoMake.Abstractions.Interfaces;
using AutoMake.Automation.Helpers;

namespace AutoMake.Automation;

public class ImageMatcherAdapter : IImageMatcher
{
	public (bool Found, int CenterX, int CenterY, double Score, string? MatchedImageBase64) Find(string imageBase64, double threshold = 0.85, int imageX = 0, int imageY = 0, int imageW = 0, int imageH = 0)
	{
		ImageMatcher.MatchResult matchResult = ImageMatcher.FindFromBase64(imageBase64, threshold, imageX, imageY, imageW, imageH);
		return (Found: matchResult.Found, CenterX: matchResult.CenterX, CenterY: matchResult.CenterY, Score: matchResult.Score, MatchedImageBase64: matchResult.MatchedImageBase64);
	}
}
