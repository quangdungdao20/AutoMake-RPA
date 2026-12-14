namespace AutoMake.Abstractions.Interfaces;

public interface IImageMatcher
{
	(bool Found, int CenterX, int CenterY, double Score, string? MatchedImageBase64) Find(string imageBase64, double threshold = 0.85, int imageX = 0, int imageY = 0, int imageW = 0, int imageH = 0);
}
