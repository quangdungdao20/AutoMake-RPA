using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoMake.Automation.Detection;

public static class VietnameseTelexDecoder
{
	private static readonly HashSet<char> AccentedVietnameseChars = new HashSet<char>
	{
		'á', 'à', 'ả', 'ã', 'ạ', 'ă', 'ắ', 'ằ', 'ẳ', 'ẵ',
		'ặ', 'â', 'ấ', 'ầ', 'ẩ', 'ẫ', 'ậ', 'é', 'è', 'ẻ',
		'ẽ', 'ẹ', 'ê', 'ế', 'ề', 'ể', 'ễ', 'ệ', 'í', 'ì',
		'ỉ', 'ĩ', 'ị', 'ó', 'ò', 'ỏ', 'õ', 'ọ', 'ô', 'ố',
		'ồ', 'ổ', 'ỗ', 'ộ', 'ơ', 'ớ', 'ờ', 'ở', 'ỡ', 'ợ',
		'ú', 'ù', 'ủ', 'ũ', 'ụ', 'ư', 'ứ', 'ừ', 'ử', 'ữ',
		'ự', 'ý', 'ỳ', 'ỷ', 'ỹ', 'ỵ', 'đ', 'Á', 'À', 'Ả',
		'Ã', 'Ạ', 'Ă', 'Ắ', 'Ằ', 'Ẳ', 'Ẵ', 'Ặ', 'Â', 'Ấ',
		'Ầ', 'Ẩ', 'Ẫ', 'Ậ', 'É', 'È', 'Ẻ', 'Ẽ', 'Ẹ', 'Ê',
		'Ế', 'Ề', 'Ể', 'Ễ', 'Ệ', 'Í', 'Ì', 'Ỉ', 'Ĩ', 'Ị',
		'Ó', 'Ò', 'Ỏ', 'Õ', 'Ọ', 'Ố', 'Ồ', 'Ổ', 'Ỗ', 'Ộ',
		'Ơ', 'Ớ', 'Ờ', 'Ở', 'Ỡ', 'Ợ', 'Ú', 'Ù', 'Ủ', 'Ũ',
		'Ụ', 'Ư', 'Ứ', 'Ừ', 'Ử', 'Ữ', 'Ự', 'Ý', 'Ỳ', 'Ỷ',
		'Ỹ', 'Ỵ', 'Đ'
	};

	private static readonly Dictionary<char, char[]> ToneMap = new Dictionary<char, char[]>
	{
		['a'] = new char[6] { 'a', 'á', 'à', 'ả', 'ã', 'ạ' },
		['ă'] = new char[6] { 'ă', 'ắ', 'ằ', 'ẳ', 'ẵ', 'ặ' },
		['â'] = new char[6] { 'â', 'ấ', 'ầ', 'ẩ', 'ẫ', 'ậ' },
		['e'] = new char[6] { 'e', 'é', 'è', 'ẻ', 'ẽ', 'ẹ' },
		['ê'] = new char[6] { 'ê', 'ế', 'ề', 'ể', 'ễ', 'ệ' },
		['i'] = new char[6] { 'i', 'í', 'ì', 'ỉ', 'ĩ', 'ị' },
		['o'] = new char[6] { 'o', 'ó', 'ò', 'ỏ', 'õ', 'ọ' },
		['ô'] = new char[6] { 'ô', 'ố', 'ồ', 'ổ', 'ỗ', 'ộ' },
		['ơ'] = new char[6] { 'ơ', 'ớ', 'ờ', 'ở', 'ỡ', 'ợ' },
		['u'] = new char[6] { 'u', 'ú', 'ù', 'ủ', 'ũ', 'ụ' },
		['ư'] = new char[6] { 'ư', 'ứ', 'ừ', 'ử', 'ữ', 'ự' },
		['y'] = new char[6] { 'y', 'ý', 'ỳ', 'ỷ', 'ỹ', 'ỵ' },
		['A'] = new char[6] { 'A', 'Á', 'À', 'Ả', 'Ã', 'Ạ' },
		['Ă'] = new char[6] { 'Ă', 'Ắ', 'Ằ', 'Ẳ', 'Ẵ', 'Ặ' },
		['Â'] = new char[6] { 'Â', 'Ấ', 'Ầ', 'Ẩ', 'Ẫ', 'Ậ' },
		['E'] = new char[6] { 'E', 'É', 'È', 'Ẻ', 'Ẽ', 'Ẹ' },
		['Ê'] = new char[6] { 'Ê', 'Ế', 'Ề', 'Ể', 'Ễ', 'Ệ' },
		['I'] = new char[6] { 'I', 'Í', 'Ì', 'Ỉ', 'Ĩ', 'Ị' },
		['O'] = new char[6] { 'O', 'Ó', 'Ò', 'Ỏ', 'Õ', 'Ọ' },
		['Ô'] = new char[6] { 'Ô', 'Ố', 'Ồ', 'Ổ', 'Ỗ', 'Ộ' },
		['Ơ'] = new char[6] { 'Ơ', 'Ớ', 'Ờ', 'Ở', 'Ỡ', 'Ợ' },
		['U'] = new char[6] { 'U', 'Ú', 'Ù', 'Ủ', 'Ũ', 'Ụ' },
		['Ư'] = new char[6] { 'Ư', 'Ứ', 'Ừ', 'Ử', 'Ữ', 'Ự' },
		['Y'] = new char[6] { 'Y', 'Ý', 'Ỳ', 'Ỷ', 'Ỹ', 'Ỵ' }
	};

	private static readonly HashSet<string> CommonEnglishWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"is", "as", "this", "bus", "plus", "class", "status", "press", "yes", "has",
		"was", "us", "if", "of", "for", "or", "nor", "it", "its", "at",
		"on", "in", "to", "pass", "css", "js", "ts", "ms", "os", "dns",
		"tls", "ssl", "fps", "gps", "eps", "test", "tests", "best", "rest", "first",
		"last", "cost", "must", "list", "post", "world", "word", "work", "fast", "past",
		"next", "text", "root", "user", "host"
	};

	private static readonly HashSet<char> VowelsWithToneMarks = new HashSet<char>
	{
		'á', 'à', 'ả', 'ã', 'ạ', 'ắ', 'ằ', 'ẳ', 'ẵ', 'ặ',
		'ấ', 'ầ', 'ẩ', 'ẫ', 'ậ', 'é', 'è', 'ẻ', 'ẽ', 'ẹ',
		'ế', 'ề', 'ể', 'ễ', 'ệ', 'í', 'ì', 'ỉ', 'ĩ', 'ị',
		'ó', 'ò', 'ỏ', 'õ', 'ọ', 'ố', 'ồ', 'ổ', 'ỗ', 'ộ',
		'ớ', 'ờ', 'ở', 'ỡ', 'ợ', 'ú', 'ù', 'ủ', 'ũ', 'ụ',
		'ứ', 'ừ', 'ử', 'ữ', 'ự', 'ý', 'ỳ', 'ỷ', 'ỹ', 'ỵ',
		'Á', 'À', 'Ả', 'Ã', 'Ạ', 'Ắ', 'Ằ', 'Ẳ', 'Ẵ', 'Ặ',
		'Ấ', 'Ầ', 'Ẩ', 'Ẫ', 'Ậ', 'É', 'È', 'Ẻ', 'Ẽ', 'Ẹ',
		'Ế', 'Ề', 'Ể', 'Ễ', 'Ệ', 'Í', 'Ì', 'Ỉ', 'Ĩ', 'Ị',
		'Ó', 'Ò', 'Ỏ', 'Õ', 'Ọ', 'Ố', 'Ồ', 'Ổ', 'Ỗ', 'Ộ',
		'Ơ', 'Ớ', 'Ờ', 'Ở', 'Ỡ', 'Ợ', 'Ú', 'Ù', 'Ủ', 'Ũ',
		'Ụ', 'Ư', 'Ứ', 'Ừ', 'Ử', 'Ữ', 'Ự', 'Ý', 'Ỳ', 'Ỷ',
		'Ỹ', 'Ỵ'
	};

	public static string CleanUnicodeText(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		foreach (char c in text)
		{
			bool flag;
			switch (c)
			{
			case '￼':
			case '\ufffd':
			case '\ufffe':
			case '\uffff':
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				continue;
			}
			switch (c)
			{
			case '\0':
			case '\u200b':
			case '\u200c':
			case '\u200d':
			case '\u2060':
			case '\ufeff':
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag || (c >= '\ue000' && c <= '\uf8ff'))
			{
				continue;
			}
			flag = char.IsControl(c);
			if (flag)
			{
				bool flag2;
				switch (c)
				{
				case '\t':
				case '\n':
				case '\r':
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = !flag2;
			}
			if (!flag)
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	public static bool ContainsVietnameseAccents(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		foreach (char item in text)
		{
			if (AccentedVietnameseChars.Contains(item))
			{
				return true;
			}
		}
		return false;
	}

	public static char GetVowelFamily(char c)
	{
		char c2 = char.ToLowerInvariant(c);
		bool flag;
		switch (c2)
		{
		case 'a':
		case 'à':
		case 'á':
		case 'â':
		case 'ã':
		case 'ă':
		case 'ạ':
		case 'ả':
		case 'ấ':
		case 'ầ':
		case 'ẩ':
		case 'ẫ':
		case 'ậ':
		case 'ắ':
		case 'ằ':
		case 'ẳ':
		case 'ẵ':
		case 'ặ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return 'a';
		}
		switch (c2)
		{
		case 'e':
		case 'è':
		case 'é':
		case 'ê':
		case 'ẹ':
		case 'ẻ':
		case 'ẽ':
		case 'ế':
		case 'ề':
		case 'ể':
		case 'ễ':
		case 'ệ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return 'e';
		}
		switch (c2)
		{
		case 'o':
		case 'ò':
		case 'ó':
		case 'ô':
		case 'õ':
		case 'ơ':
		case 'ọ':
		case 'ỏ':
		case 'ố':
		case 'ồ':
		case 'ổ':
		case 'ỗ':
		case 'ộ':
		case 'ớ':
		case 'ờ':
		case 'ở':
		case 'ỡ':
		case 'ợ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return 'o';
		}
		switch (c2)
		{
		case 'u':
		case 'ù':
		case 'ú':
		case 'ũ':
		case 'ư':
		case 'ụ':
		case 'ủ':
		case 'ứ':
		case 'ừ':
		case 'ử':
		case 'ữ':
		case 'ự':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return 'u';
		}
		switch (c2)
		{
		case 'i':
		case 'ì':
		case 'í':
		case 'ĩ':
		case 'ỉ':
		case 'ị':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return 'i';
		}
		switch (c2)
		{
		case 'y':
		case 'ý':
		case 'ỳ':
		case 'ỵ':
		case 'ỷ':
		case 'ỹ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return 'y';
		}
		if ((c2 == 'd' || c2 == 'đ') ? true : false)
		{
			return 'd';
		}
		return '\0';
	}

	public static bool IsVietnameseEvolution(char prev, char next)
	{
		if (prev == next)
		{
			return false;
		}
		char c = char.ToLowerInvariant(prev);
		char c2 = char.ToLowerInvariant(next);
		if (c == 'd' && c2 == 'đ')
		{
			return true;
		}
		bool flag;
		switch (c2)
		{
		case 'â':
		case 'ấ':
		case 'ầ':
		case 'ẩ':
		case 'ẫ':
		case 'ậ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if (c == 'a' || c == 'â')
			{
				return true;
			}
			return false;
		}
		switch (c2)
		{
		case 'ă':
		case 'ắ':
		case 'ằ':
		case 'ẳ':
		case 'ẵ':
		case 'ặ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if (c == 'a' || c == 'ă')
			{
				return true;
			}
			return false;
		}
		switch (c2)
		{
		case 'à':
		case 'á':
		case 'ã':
		case 'ạ':
		case 'ả':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return c == 'a';
		}
		switch (c2)
		{
		case 'ê':
		case 'ế':
		case 'ề':
		case 'ể':
		case 'ễ':
		case 'ệ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if (c == 'e' || c == 'ê')
			{
				return true;
			}
			return false;
		}
		switch (c2)
		{
		case 'è':
		case 'é':
		case 'ẹ':
		case 'ẻ':
		case 'ẽ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return c == 'e';
		}
		switch (c2)
		{
		case 'ô':
		case 'ố':
		case 'ồ':
		case 'ổ':
		case 'ỗ':
		case 'ộ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if (c == 'o' || c == 'ô')
			{
				return true;
			}
			return false;
		}
		switch (c2)
		{
		case 'ơ':
		case 'ớ':
		case 'ờ':
		case 'ở':
		case 'ỡ':
		case 'ợ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if (c == 'o' || c == 'ơ')
			{
				return true;
			}
			return false;
		}
		switch (c2)
		{
		case 'ò':
		case 'ó':
		case 'õ':
		case 'ọ':
		case 'ỏ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return c == 'o';
		}
		switch (c2)
		{
		case 'ư':
		case 'ứ':
		case 'ừ':
		case 'ử':
		case 'ữ':
		case 'ự':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if (c == 'u' || c == 'ư')
			{
				return true;
			}
			return false;
		}
		switch (c2)
		{
		case 'ù':
		case 'ú':
		case 'ũ':
		case 'ụ':
		case 'ủ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return c == 'u';
		}
		switch (c2)
		{
		case 'ì':
		case 'í':
		case 'ĩ':
		case 'ỉ':
		case 'ị':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return c == 'i';
		}
		switch (c2)
		{
		case 'ý':
		case 'ỳ':
		case 'ỵ':
		case 'ỷ':
		case 'ỹ':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return c == 'y';
		}
		return false;
	}

	public static bool HasTone(char c)
	{
		return VowelsWithToneMarks.Contains(c);
	}

	public static string CollapseProgressiveEvolution(string? text)
	{
		if (string.IsNullOrEmpty(text) || text.Length <= 1)
		{
			return text ?? "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (stringBuilder.Length == 0)
			{
				stringBuilder.Append(c);
				continue;
			}
			char c2 = stringBuilder[stringBuilder.Length - 1];
			if (char.ToLowerInvariant(c2) == char.ToLowerInvariant(c) && AccentedVietnameseChars.Contains(c))
			{
				if (char.IsUpper(c2) && char.IsLower(c))
				{
					stringBuilder[stringBuilder.Length - 1] = char.ToUpperInvariant(c);
				}
				continue;
			}
			if (IsVietnameseEvolution(c2, c))
			{
				if (char.IsUpper(c2) && char.IsLower(c))
				{
					c = char.ToUpperInvariant(c);
				}
				stringBuilder[stringBuilder.Length - 1] = c;
				continue;
			}
			char vowelFamily = GetVowelFamily(c2);
			char vowelFamily2 = GetVowelFamily(c);
			if (vowelFamily != 0 && vowelFamily == vowelFamily2 && HasTone(c2))
			{
				if (HasTone(c))
				{
					if (char.IsUpper(c2) && char.IsLower(c))
					{
						c = char.ToUpperInvariant(c);
					}
					stringBuilder[stringBuilder.Length - 1] = c;
				}
				continue;
			}
			if (stringBuilder.Length >= 2)
			{
				char vowelFamily3 = GetVowelFamily(stringBuilder[stringBuilder.Length - 2]);
				if (vowelFamily3 != 0 && vowelFamily3 == vowelFamily2 && AccentedVietnameseChars.Contains(c))
				{
					stringBuilder.Remove(stringBuilder.Length - 2, 2);
					stringBuilder.Append(c);
					continue;
				}
			}
			stringBuilder.Append(c);
		}
		return stringBuilder.ToString();
	}

	public static string Decode(string? input)
	{
		if (string.IsNullOrEmpty(input))
		{
			return "";
		}
		string[] array = Regex.Split(input, "(\\s+|[^\\w\\s])");
		StringBuilder stringBuilder = new StringBuilder();
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (!string.IsNullOrEmpty(text))
			{
				if (char.IsWhiteSpace(text[0]) || !char.IsLetterOrDigit(text[0]))
				{
					stringBuilder.Append(text);
				}
				else
				{
					stringBuilder.Append(DecodeWord(text));
				}
			}
		}
		return stringBuilder.ToString();
	}

	public static string DecodeWord(string word)
	{
		if (string.IsNullOrEmpty(word) || word.Length <= 1)
		{
			return word;
		}
		if (CommonEnglishWords.Contains(word))
		{
			return word;
		}
		if (ContainsVietnameseAccents(word))
		{
			return CollapseProgressiveEvolution(word);
		}
		string text = word.ToLowerInvariant();
		if (!text.Contains("dd") && !text.Contains("aa") && !text.Contains("aw") && !text.Contains("ee") && !text.Contains("oo") && !text.Contains("ow") && !text.Contains("uw") && !text.Contains("w") && (text.Length < 3 || !HasVietnameseEndingTone(text)))
		{
			return word;
		}
		StringBuilder stringBuilder = new StringBuilder(word);
		ReplaceCaseInsensitive(stringBuilder, "dd", "đ", "Đ");
		ReplaceCaseInsensitive(stringBuilder, "uow", "ươ", "ƯƠ");
		ReplaceCaseInsensitive(stringBuilder, "uwo", "ươ", "ƯƠ");
		ReplaceCaseInsensitive(stringBuilder, "uoow", "ươ", "ƯƠ");
		ReplaceCaseInsensitive(stringBuilder, "aw", "ă", "Ă");
		ReplaceCaseInsensitive(stringBuilder, "aa", "â", "Â");
		ReplaceCaseInsensitive(stringBuilder, "ee", "ê", "Ê");
		ReplaceCaseInsensitive(stringBuilder, "oo", "ô", "Ô");
		ReplaceCaseInsensitive(stringBuilder, "ow", "ơ", "Ơ");
		ReplaceCaseInsensitive(stringBuilder, "uw", "ư", "Ư");
		for (int i = 0; i < stringBuilder.Length; i++)
		{
			if (char.ToLowerInvariant(stringBuilder[i]) != 'w')
			{
				continue;
			}
			if (i > 0)
			{
				switch (char.ToLowerInvariant(stringBuilder[i - 1]))
				{
				case 'u':
					stringBuilder[i - 1] = (char.IsUpper(stringBuilder[i - 1]) ? 'Ư' : 'ư');
					stringBuilder.Remove(i, 1);
					i--;
					continue;
				case 'o':
					stringBuilder[i - 1] = (char.IsUpper(stringBuilder[i - 1]) ? 'Ơ' : 'ơ');
					stringBuilder.Remove(i, 1);
					i--;
					continue;
				}
			}
			if (i == stringBuilder.Length - 1 && stringBuilder.Length >= 2)
			{
				char c = stringBuilder[i - 1];
				if ((c == 'Y' || c == 'y') ? true : false)
				{
					stringBuilder[i - 1] = ((c == 'Y') ? 'Ý' : 'ý');
					stringBuilder.Remove(i, 1);
					i--;
				}
				else if (!IsVowel(c))
				{
					stringBuilder[i] = (char.IsUpper(stringBuilder[i]) ? 'Ư' : 'ư');
				}
			}
		}
		ApplyToneMark(stringBuilder);
		return stringBuilder.ToString();
	}

	private static bool HasVietnameseEndingTone(string lower)
	{
		bool flag;
		switch (lower[lower.Length - 1])
		{
		case 'f':
		case 'j':
		case 'r':
		case 's':
		case 'x':
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return false;
		}
		for (int i = 0; i < lower.Length - 1; i++)
		{
			if (IsVowel(lower[i]))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsVowel(char c)
	{
		switch (char.ToLowerInvariant(c))
		{
		case 'a':
		case 'e':
		case 'i':
		case 'o':
		case 'u':
		case 'y':
		case 'â':
		case 'ê':
		case 'ô':
		case 'ă':
		case 'ơ':
		case 'ư':
			return true;
		default:
			return false;
		}
	}

	private static void ReplaceCaseInsensitive(StringBuilder sb, string find, string replaceLower, string replaceUpper)
	{
		int startIndex = 0;
		string text = sb.ToString();
		while ((startIndex = text.IndexOf(find, startIndex, StringComparison.OrdinalIgnoreCase)) >= 0)
		{
			string text2 = (char.IsUpper(sb[startIndex]) ? replaceUpper : replaceLower);
			sb.Remove(startIndex, find.Length);
			sb.Insert(startIndex, text2);
			text = sb.ToString();
			startIndex += text2.Length;
		}
	}

	private static void ApplyToneMark(StringBuilder sb)
	{
		if (sb.Length == 0)
		{
			return;
		}
		int num = -1;
		int num2 = 0;
		for (int num3 = sb.Length - 1; num3 >= 0; num3--)
		{
			int num4 = char.ToLowerInvariant(sb[num3]) switch
			{
				's' => 1, 
				'f' => 2, 
				'r' => 3, 
				'x' => 4, 
				'j' => 5, 
				_ => 0, 
			};
			if (num4 > 0)
			{
				bool flag = false;
				for (int i = 0; i < num3; i++)
				{
					if (IsVowel(sb[i]))
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					num = num3;
					num2 = num4;
					break;
				}
			}
		}
		if (num < 0 || num2 == 0)
		{
			return;
		}
		sb.Remove(num, 1);
		int num5 = FindTargetVowelIndex(sb);
		if (num5 >= 0 && num5 < sb.Length)
		{
			char key = sb[num5];
			if (ToneMap.TryGetValue(key, out char[] value) && num2 >= 0 && num2 < value.Length)
			{
				sb[num5] = value[num2];
			}
		}
	}

	private static int FindTargetVowelIndex(StringBuilder sb)
	{
		List<int> list = new List<int>();
		for (int i = 0; i < sb.Length; i++)
		{
			if (IsVowel(sb[i]))
			{
				list.Add(i);
			}
		}
		if (list.Count == 0)
		{
			return -1;
		}
		if (list.Count == 1)
		{
			return list[0];
		}
		string text = sb.ToString().ToLowerInvariant();
		if (text.Contains("ươ"))
		{
			return text.IndexOf("ươ", StringComparison.Ordinal) + 1;
		}
		if (text.Contains("uô"))
		{
			return text.IndexOf("uô", StringComparison.Ordinal) + 1;
		}
		if (text.Contains("iê"))
		{
			return text.IndexOf("iê", StringComparison.Ordinal) + 1;
		}
		if (text.Contains("yê"))
		{
			return text.IndexOf("yê", StringComparison.Ordinal) + 1;
		}
		int num = list[list.Count - 1];
		if (num < sb.Length - 1)
		{
			return num;
		}
		if (text.Contains("ao"))
		{
			return text.IndexOf("ao", StringComparison.Ordinal);
		}
		if (text.Contains("ai"))
		{
			return text.IndexOf("ai", StringComparison.Ordinal);
		}
		if (text.Contains("ay"))
		{
			return text.IndexOf("ay", StringComparison.Ordinal);
		}
		if (text.Contains("au"))
		{
			return text.IndexOf("au", StringComparison.Ordinal);
		}
		if (text.Contains("oa"))
		{
			return text.IndexOf("oa", StringComparison.Ordinal);
		}
		if (text.Contains("oe"))
		{
			return text.IndexOf("oe", StringComparison.Ordinal) + 1;
		}
		if (text.Contains("uy"))
		{
			return text.IndexOf("uy", StringComparison.Ordinal) + 1;
		}
		if (text.Contains("oi"))
		{
			return text.IndexOf("oi", StringComparison.Ordinal);
		}
		if (text.Contains("ui"))
		{
			return text.IndexOf("ui", StringComparison.Ordinal);
		}
		if (text.Contains("eu"))
		{
			return text.IndexOf("eu", StringComparison.Ordinal);
		}
		if (text.Contains("ua"))
		{
			return text.IndexOf("ua", StringComparison.Ordinal);
		}
		if (text.Contains("ưa"))
		{
			return text.IndexOf("ưa", StringComparison.Ordinal);
		}
		if (text.Contains("ia"))
		{
			return text.IndexOf("ia", StringComparison.Ordinal);
		}
		return list[list.Count - 1];
	}
}
