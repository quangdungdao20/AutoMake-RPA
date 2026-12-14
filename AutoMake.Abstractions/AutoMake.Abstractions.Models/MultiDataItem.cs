using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AutoMake.Abstractions.Models;

public class MultiDataItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);

	public string Name { get; set; } = "";

	public string SourceType { get; set; } = "Element";

	public string Path { get; set; } = "";

	public int X { get; set; }

	public int Y { get; set; }

	public int Width { get; set; }

	public int Height { get; set; }

	public string AutomationId { get; set; } = "";

	public string ControlType { get; set; } = "";

	public string ClassName { get; set; } = "";

	public string OutputVariable { get; set; } = "";

	public string CardId { get; set; } = "";

	public string ValuePreview { get; set; } = "";

	public string ImageData { get; set; } = "";

	public string PathFile { get; set; } = "";

	public string PathImage { get; set; } = "";

	public string PathText { get; set; } = "";

	public string PathTable { get; set; } = "";

	public string CaptureMethod { get; set; } = "Clipboard Table";

	public int? ClipboardStartX { get; set; }

	public int? ClipboardStartY { get; set; }

	public int? ClipboardEndX { get; set; }

	public int? ClipboardEndY { get; set; }

	public bool ConvertImage { get; set; }

	public bool ConvertText { get; set; } = true;

	public bool ConvertDataTable { get; set; }

	public string ConvertFormat { get; set; } = "Text";

	public void UpdateFormatString()
	{
		List<string> list = new List<string>(3);
		if (ConvertText)
		{
			list.Add("Text");
		}
		if (ConvertImage)
		{
			list.Add("Image");
		}
		if (ConvertDataTable)
		{
			list.Add("DataTable");
		}
		ConvertFormat = ((list.Count > 0) ? string.Join(", ", list) : "Text");
	}

	public void SyncFromFormatString(string? format)
	{
		if (string.IsNullOrWhiteSpace(format))
		{
			ConvertText = true;
			ConvertImage = false;
			ConvertDataTable = false;
			ConvertFormat = "Text";
			return;
		}
		ConvertFormat = format;
		ConvertImage = format.Contains("Image", StringComparison.OrdinalIgnoreCase);
		ConvertText = format.Contains("Text", StringComparison.OrdinalIgnoreCase);
		ConvertDataTable = format.Contains("Table", StringComparison.OrdinalIgnoreCase) || format.Contains("DataTable", StringComparison.OrdinalIgnoreCase);
		if (!ConvertImage && !ConvertText && !ConvertDataTable)
		{
			ConvertText = true;
		}
	}

	public static string CleanPrefix(string? name, int fallbackIndex = 1)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return $"GetData{fallbackIndex}";
		}
		string input = Regex.Replace(name.Trim(), "\\s+", "");
		input = Regex.Replace(input, "[^\\w]", "_");
		if (input.Length > 0 && char.IsDigit(input[0]))
		{
			input = "_" + input;
		}
		if (!string.IsNullOrEmpty(input))
		{
			return input;
		}
		return $"GetData{fallbackIndex}";
	}

	public static string DetermineCardTypePrefix(bool isTable, bool isImage, bool isText)
	{
		if (isText && !isTable && !isImage)
		{
			return "Text";
		}
		if (isTable && !isText && !isImage)
		{
			return "Table";
		}
		if (isImage && !isText && !isTable)
		{
			return "Image";
		}
		if (isText)
		{
			return "Text";
		}
		if (isTable)
		{
			return "Table";
		}
		if (isImage)
		{
			return "Image";
		}
		return "Text";
	}

	public static string GenerateCardId(IEnumerable<MultiDataItem>? existingItems, bool isTable, bool isImage, bool isText)
	{
		string text = DetermineCardTypePrefix(isTable, isImage, isText);
		if (text == "Text" && existingItems != null && existingItems.Any((MultiDataItem i) => !string.IsNullOrEmpty(i.CardId) && i.CardId.StartsWith("Data", StringComparison.OrdinalIgnoreCase)) && !existingItems.Any((MultiDataItem i) => !string.IsNullOrEmpty(i.CardId) && i.CardId.StartsWith("Text", StringComparison.OrdinalIgnoreCase)))
		{
			text = "Data";
		}
		return GenerateCardIdWithPrefix(existingItems, text);
	}

	public static string GenerateCardIdWithPrefix(IEnumerable<MultiDataItem>? existingItems, string prefix)
	{
		int num = 0;
		if (existingItems != null)
		{
			foreach (MultiDataItem existingItem in existingItems)
			{
				string text = existingItem.CardId;
				if (string.IsNullOrWhiteSpace(text))
				{
					string outputVariable = existingItem.OutputVariable;
					if (!string.IsNullOrWhiteSpace(outputVariable))
					{
						int num2 = outputVariable.LastIndexOf('_');
						if (num2 >= 0 && num2 + 1 < outputVariable.Length)
						{
							text = outputVariable.Substring(num2 + 1);
						}
					}
				}
				if (!string.IsNullOrWhiteSpace(text) && text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && int.TryParse(text.Substring(prefix.Length), out var result) && result > num)
				{
					num = result;
				}
			}
		}
		return $"{prefix}{num + 1}";
	}

	public static string FormatVariable(string? stepPrefix, string cardId)
	{
		return CleanPrefix(stepPrefix) + "_" + cardId;
	}

	public void EnsureCardIdentity(string? stepPrefix, IEnumerable<MultiDataItem>? allItems = null, int fallbackIdx = 1)
	{
		if (string.IsNullOrWhiteSpace(CardId))
		{
			Match match = Regex.Match(OutputVariable ?? "", "(Data|Table|Image|Text)(\\d+)$", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				string value = match.Groups[1].Value;
				value = char.ToUpperInvariant(value[0]) + value.Substring(1).ToLowerInvariant();
				string value2 = match.Groups[2].Value;
				CardId = value + value2;
			}
			else
			{
				IEnumerable<MultiDataItem> existingItems = allItems?.Where((MultiDataItem i) => i != this);
				CardId = GenerateCardId(existingItems, ConvertDataTable, ConvertImage, ConvertText);
			}
		}
		string outputVariable = CleanPrefix(stepPrefix, fallbackIdx) + "_" + CardId;
		if (string.IsNullOrWhiteSpace(OutputVariable) || OutputVariable.StartsWith("Text_Data", StringComparison.OrdinalIgnoreCase) || OutputVariable.StartsWith("DataTable_Data", StringComparison.OrdinalIgnoreCase) || OutputVariable.StartsWith("Image_Data", StringComparison.OrdinalIgnoreCase) || OutputVariable.StartsWith("data_", StringComparison.OrdinalIgnoreCase))
		{
			OutputVariable = outputVariable;
		}
	}

	public string GetTextVariableName(string? stepPrefix)
	{
		string text = CleanPrefix(stepPrefix);
		if (!string.IsNullOrWhiteSpace(CardId))
		{
			if (CardId.StartsWith("Text", StringComparison.OrdinalIgnoreCase))
			{
				return text + "_" + CardId;
			}
			if (CardId.StartsWith("Table", StringComparison.OrdinalIgnoreCase))
			{
				string text2 = CardId.Substring(5);
				return text + "_Text" + (string.IsNullOrEmpty(text2) ? "1" : text2);
			}
			if (CardId.StartsWith("Image", StringComparison.OrdinalIgnoreCase))
			{
				string text3 = CardId.Substring(5);
				return text + "_Text" + (string.IsNullOrEmpty(text3) ? "1" : text3);
			}
			if (CardId.StartsWith("Data", StringComparison.OrdinalIgnoreCase))
			{
				string text4 = CardId.Substring(4);
				return text + "_Text" + (string.IsNullOrEmpty(text4) ? "1" : text4);
			}
		}
		if (!string.IsNullOrWhiteSpace(OutputVariable))
		{
			if (OutputVariable.EndsWith("_Text", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(OutputVariable, "_Text\\d+$", RegexOptions.IgnoreCase))
			{
				return OutputVariable;
			}
			Match match = Regex.Match(OutputVariable, "_Table(\\d*)$", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				string value = match.Groups[1].Value;
				return OutputVariable.Substring(0, match.Index) + "_Text" + (string.IsNullOrEmpty(value) ? "1" : value);
			}
			Match match2 = Regex.Match(OutputVariable, "_Image(\\d*)$", RegexOptions.IgnoreCase);
			if (match2.Success)
			{
				string value2 = match2.Groups[1].Value;
				return OutputVariable.Substring(0, match2.Index) + "_Text" + (string.IsNullOrEmpty(value2) ? "1" : value2);
			}
			Match match3 = Regex.Match(OutputVariable, "_Data(\\d*)$", RegexOptions.IgnoreCase);
			if (match3.Success)
			{
				string value3 = match3.Groups[1].Value;
				return OutputVariable.Substring(0, match3.Index) + "_Text" + (string.IsNullOrEmpty(value3) ? "1" : value3);
			}
			if (!OutputVariable.StartsWith("Text_Data", StringComparison.OrdinalIgnoreCase) && !OutputVariable.StartsWith("DataTable_Data", StringComparison.OrdinalIgnoreCase) && !OutputVariable.StartsWith("Image_Data", StringComparison.OrdinalIgnoreCase))
			{
				return OutputVariable + "_Text";
			}
		}
		return text + "_Text1";
	}

	public string GetTableVariableName(string? stepPrefix)
	{
		string text = CleanPrefix(stepPrefix);
		if (!string.IsNullOrWhiteSpace(CardId))
		{
			if (CardId.StartsWith("Table", StringComparison.OrdinalIgnoreCase))
			{
				return text + "_" + CardId;
			}
			if (CardId.StartsWith("Text", StringComparison.OrdinalIgnoreCase))
			{
				string text2 = CardId.Substring(4);
				return text + "_Table" + (string.IsNullOrEmpty(text2) ? "1" : text2);
			}
			if (CardId.StartsWith("Image", StringComparison.OrdinalIgnoreCase))
			{
				string text3 = CardId.Substring(5);
				return text + "_Table" + (string.IsNullOrEmpty(text3) ? "1" : text3);
			}
			if (CardId.StartsWith("Data", StringComparison.OrdinalIgnoreCase))
			{
				string text4 = CardId.Substring(4);
				return text + "_Table" + (string.IsNullOrEmpty(text4) ? "1" : text4);
			}
		}
		if (!string.IsNullOrWhiteSpace(OutputVariable))
		{
			if (OutputVariable.EndsWith("_Table", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(OutputVariable, "_Table\\d+$", RegexOptions.IgnoreCase))
			{
				return OutputVariable;
			}
			Match match = Regex.Match(OutputVariable, "_Text(\\d*)$", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				string value = match.Groups[1].Value;
				return OutputVariable.Substring(0, match.Index) + "_Table" + (string.IsNullOrEmpty(value) ? "1" : value);
			}
			Match match2 = Regex.Match(OutputVariable, "_Image(\\d*)$", RegexOptions.IgnoreCase);
			if (match2.Success)
			{
				string value2 = match2.Groups[1].Value;
				return OutputVariable.Substring(0, match2.Index) + "_Table" + (string.IsNullOrEmpty(value2) ? "1" : value2);
			}
			Match match3 = Regex.Match(OutputVariable, "_Data(\\d*)$", RegexOptions.IgnoreCase);
			if (match3.Success)
			{
				string value3 = match3.Groups[1].Value;
				return OutputVariable.Substring(0, match3.Index) + "_Table" + (string.IsNullOrEmpty(value3) ? "1" : value3);
			}
			if (!OutputVariable.StartsWith("DataTable_Data", StringComparison.OrdinalIgnoreCase) && !OutputVariable.StartsWith("Text_Data", StringComparison.OrdinalIgnoreCase) && !OutputVariable.StartsWith("Image_Data", StringComparison.OrdinalIgnoreCase))
			{
				return OutputVariable + "_Table";
			}
		}
		return text + "_Table1";
	}

	public string GetImageVariableName(string? stepPrefix)
	{
		string text = CleanPrefix(stepPrefix);
		if (!string.IsNullOrWhiteSpace(CardId))
		{
			if (CardId.StartsWith("Image", StringComparison.OrdinalIgnoreCase))
			{
				return text + "_" + CardId;
			}
			if (CardId.StartsWith("Text", StringComparison.OrdinalIgnoreCase))
			{
				string text2 = CardId.Substring(4);
				return text + "_Image" + (string.IsNullOrEmpty(text2) ? "1" : text2);
			}
			if (CardId.StartsWith("Table", StringComparison.OrdinalIgnoreCase))
			{
				string text3 = CardId.Substring(5);
				return text + "_Image" + (string.IsNullOrEmpty(text3) ? "1" : text3);
			}
			if (CardId.StartsWith("Data", StringComparison.OrdinalIgnoreCase))
			{
				string text4 = CardId.Substring(4);
				return text + "_Image" + (string.IsNullOrEmpty(text4) ? "1" : text4);
			}
		}
		if (!string.IsNullOrWhiteSpace(OutputVariable))
		{
			if (OutputVariable.EndsWith("_Image", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(OutputVariable, "_Image\\d+$", RegexOptions.IgnoreCase))
			{
				return OutputVariable;
			}
			Match match = Regex.Match(OutputVariable, "_Text(\\d*)$", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				string value = match.Groups[1].Value;
				return OutputVariable.Substring(0, match.Index) + "_Image" + (string.IsNullOrEmpty(value) ? "1" : value);
			}
			Match match2 = Regex.Match(OutputVariable, "_Table(\\d*)$", RegexOptions.IgnoreCase);
			if (match2.Success)
			{
				string value2 = match2.Groups[1].Value;
				return OutputVariable.Substring(0, match2.Index) + "_Image" + (string.IsNullOrEmpty(value2) ? "1" : value2);
			}
			Match match3 = Regex.Match(OutputVariable, "_Data(\\d*)$", RegexOptions.IgnoreCase);
			if (match3.Success)
			{
				string value3 = match3.Groups[1].Value;
				return OutputVariable.Substring(0, match3.Index) + "_Image" + (string.IsNullOrEmpty(value3) ? "1" : value3);
			}
			if (!OutputVariable.StartsWith("Image_Data", StringComparison.OrdinalIgnoreCase) && !OutputVariable.StartsWith("Text_Data", StringComparison.OrdinalIgnoreCase) && !OutputVariable.StartsWith("DataTable_Data", StringComparison.OrdinalIgnoreCase))
			{
				return OutputVariable + "_Image";
			}
		}
		return text + "_Image1";
	}
}
