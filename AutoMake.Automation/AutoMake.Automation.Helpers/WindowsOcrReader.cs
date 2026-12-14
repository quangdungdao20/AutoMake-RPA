using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace AutoMake.Automation.Helpers;

public static class WindowsOcrReader
{
	public sealed record OcrOutput(string Text, List<(int Left, int Top, int Right, int Bottom, string Word)> Words);

	public static OcrOutput? Read(Bitmap bitmap, string tessLang)
	{
		using MemoryStream memoryStream = new MemoryStream();
		bitmap.Save(memoryStream, ImageFormat.Png);
		memoryStream.Position = 0L;
		using SoftwareBitmap bitmap2 = BitmapDecoder.CreateAsync(memoryStream.AsRandomAccessStream()).GetAwaiter().GetResult()
			.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
			.GetAwaiter()
			.GetResult();
		List<(string, OcrOutput)> list = new List<(string, OcrOutput)>();
		string[] array = MapLangs(tessLang);
		foreach (string text in array)
		{
			OcrEngine ocrEngine = CreateEngineForTag(text);
			if (ocrEngine == null)
			{
				continue;
			}
			try
			{
				OcrOutput ocrOutput = ReadWithEngine(ocrEngine, bitmap2);
				if (!string.IsNullOrWhiteSpace(ocrOutput.Text))
				{
					list.Add((text, ocrOutput));
				}
			}
			catch
			{
			}
			if (!tessLang.Equals("Auto", StringComparison.OrdinalIgnoreCase))
			{
				break;
			}
		}
		if (list.Count == 0)
		{
			return null;
		}
		if (!tessLang.Equals("Auto", StringComparison.OrdinalIgnoreCase))
		{
			return list[0].Item2;
		}
		(string, OcrOutput) tuple = list.OrderByDescending<(string, OcrOutput), int>(((string Tag, OcrOutput Output) candidate) => ScoreCandidate(candidate.Tag, candidate.Output)).First();
		if (tuple.Item1.StartsWith("vi", StringComparison.OrdinalIgnoreCase))
		{
			return tuple.Item2;
		}
		if (tuple.Item1.StartsWith("ko", StringComparison.OrdinalIgnoreCase) && tuple.Item2.Text.Any(IsHangul))
		{
			return tuple.Item2;
		}
		if (tuple.Item2.Words.Count > 0)
		{
			return tuple.Item2;
		}
		return null;
	}

	private static OcrOutput ReadWithEngine(OcrEngine engine, SoftwareBitmap bitmap)
	{
		OcrResult result = engine.RecognizeAsync(bitmap).GetAwaiter().GetResult();
		List<(int, int, int, int, string)> list = new List<(int, int, int, int, string)>();
		StringBuilder stringBuilder = new StringBuilder();
		foreach (OcrLine line in result.Lines)
		{
			stringBuilder.AppendLine(line.Text);
			foreach (OcrWord word in line.Words)
			{
				Rect boundingRect = word.BoundingRect;
				list.Add(((int)boundingRect.Left, (int)boundingRect.Top, (int)boundingRect.Right, (int)boundingRect.Bottom, word.Text));
			}
		}
		return new OcrOutput(stringBuilder.ToString().Trim(), list);
	}

	private static int ScoreCandidate(string tag, OcrOutput output)
	{
		string text = output.Text;
		int num = text.Count(char.IsLetter);
		int num2 = text.Count(delegate(char c)
		{
			switch (c)
			{
			case 'A':
			case 'B':
			case 'C':
			case 'D':
			case 'E':
			case 'F':
			case 'G':
			case 'H':
			case 'I':
			case 'J':
			case 'K':
			case 'L':
			case 'M':
			case 'N':
			case 'O':
			case 'P':
			case 'Q':
			case 'R':
			case 'S':
			case 'T':
			case 'U':
			case 'V':
			case 'W':
			case 'X':
			case 'Y':
			case 'Z':
			case 'a':
			case 'b':
			case 'c':
			case 'd':
			case 'e':
			case 'f':
			case 'g':
			case 'h':
			case 'i':
			case 'j':
			case 'k':
			case 'l':
			case 'm':
			case 'n':
			case 'o':
			case 'p':
			case 'q':
			case 'r':
			case 's':
			case 't':
			case 'u':
			case 'v':
			case 'w':
			case 'x':
			case 'y':
			case 'z':
				return true;
			default:
				return false;
			}
		});
		int num3 = text.Count(IsHangul);
		int num4 = text.Count(IsVietnameseLetter);
		int num5 = Math.Min(num, 200) + Math.Min(output.Words.Count, 100);
		if (tag.StartsWith("vi", StringComparison.OrdinalIgnoreCase))
		{
			return num5 + (100 + num4 * 25 + num2 * 2 - num3 * 30);
		}
		if (tag.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
		{
			return num5 + (num3 * 30 + num - num4 * 10);
		}
		return num5 + (num2 * 3 - num3 * 20 - num4 * 2);
	}

	private static bool IsHangul(char c)
	{
		if (c >= '\u3130')
		{
			if (c >= '가')
			{
				if (c <= '\ud7af')
				{
					goto IL_0034;
				}
			}
			else if (c <= '\u318f')
			{
				goto IL_0034;
			}
		}
		else if (c >= 'ᄀ' && c <= 'ᇿ')
		{
			goto IL_0034;
		}
		return false;
		IL_0034:
		return true;
	}

	private static bool IsVietnameseLetter(char c)
	{
		return "ăâđêôơưĂÂĐÊÔƠƯáàảãạấầẩẫậắằẳẵặéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵ".Contains(c);
	}

	public static bool FitsLimit(Bitmap bitmap)
	{
		if (bitmap.Width <= (int)OcrEngine.MaxImageDimension)
		{
			return bitmap.Height <= (int)OcrEngine.MaxImageDimension;
		}
		return false;
	}

	private static OcrEngine? CreateEngineForTag(string tag)
	{
		if (!Language.IsWellFormed(tag))
		{
			return null;
		}
		return OcrEngine.TryCreateFromLanguage(new Language(tag));
	}

	private static string[] MapLangs(string tessLang)
	{
		return tessLang switch
		{
			"Auto" => new string[6] { "vi-VN", "vi", "ko-KR", "ko", "en-US", "en" }, 
			"kor" => new string[2] { "ko-KR", "ko" }, 
			"eng" => new string[3] { "en-US", "en-GB", "en" }, 
			_ => new string[2] { "vi", "vi-VN" }, 
		};
	}
}
