using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Core.Engine;

public class ExpressionEvaluator(IVariableService variables)
{
	private sealed class ExpressionParser
	{
		private readonly string _src;

		private readonly IDictionary<string, object?> _vars;

		private int _pos;

		public ExpressionParser(string src, IDictionary<string, object?>? vars)
		{
			_src = src ?? "";
			_vars = ((vars != null) ? new Dictionary<string, object>(vars, StringComparer.OrdinalIgnoreCase) : new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase));
			_pos = 0;
		}

		public object? Parse()
		{
			SkipWhitespace();
			if (_pos >= _src.Length)
			{
				return null;
			}
			object? result = ParseOr();
			SkipWhitespace();
			if (_pos < _src.Length)
			{
				throw new FormatException($"Unexpected token at position {_pos}: '{_src.Substring(_pos)}'");
			}
			return result;
		}

		private object? ParseOr()
		{
			object obj = ParseAnd();
			while (true)
			{
				SkipWhitespace();
				if (!Match("||") && !MatchKeyword("or"))
				{
					break;
				}
				object val = ParseAnd();
				obj = ToBoolean(obj) || ToBoolean(val);
			}
			return obj;
		}

		private object? ParseAnd()
		{
			object obj = ParseEquality();
			while (true)
			{
				SkipWhitespace();
				if (!Match("&&") && !MatchKeyword("and"))
				{
					break;
				}
				object val = ParseEquality();
				obj = ToBoolean(obj) && ToBoolean(val);
			}
			return obj;
		}

		private object? ParseEquality()
		{
			object obj = ParseRelational();
			while (true)
			{
				SkipWhitespace();
				if (Match("=="))
				{
					object b = ParseRelational();
					obj = CompareValues(obj, b) == 0;
					continue;
				}
				if (!Match("!="))
				{
					break;
				}
				object b2 = ParseRelational();
				obj = CompareValues(obj, b2) != 0;
			}
			return obj;
		}

		private object? ParseRelational()
		{
			object obj = ParseAdditive();
			while (true)
			{
				SkipWhitespace();
				if (Match(">="))
				{
					object b = ParseAdditive();
					obj = CompareValues(obj, b) >= 0;
					continue;
				}
				if (Match("<="))
				{
					object b2 = ParseAdditive();
					obj = CompareValues(obj, b2) <= 0;
					continue;
				}
				if (Match(">"))
				{
					object b3 = ParseAdditive();
					obj = CompareValues(obj, b3) > 0;
					continue;
				}
				if (!Match("<"))
				{
					break;
				}
				object b4 = ParseAdditive();
				obj = CompareValues(obj, b4) < 0;
			}
			return obj;
		}

		private object? ParseAdditive()
		{
			object obj = ParseMultiplicative();
			while (true)
			{
				SkipWhitespace();
				if (Match("+"))
				{
					object obj2 = ParseMultiplicative();
					if (obj is string || obj2 is string)
					{
						obj = obj?.ToString() + obj2;
						continue;
					}
					double num = ToDouble(obj);
					double num2 = ToDouble(obj2);
					obj = num + num2;
				}
				else
				{
					if (!Match("-"))
					{
						break;
					}
					object val = ParseMultiplicative();
					obj = ToDouble(obj) - ToDouble(val);
				}
			}
			return obj;
		}

		private object? ParseMultiplicative()
		{
			object obj = ParseUnary();
			while (true)
			{
				SkipWhitespace();
				if (Match("*"))
				{
					object val = ParseUnary();
					obj = ToDouble(obj) * ToDouble(val);
				}
				else if (Match("/"))
				{
					double num = ToDouble(ParseUnary());
					if (Math.Abs(num) < 1E-12)
					{
						throw new DivideByZeroException("Division by zero in expression.");
					}
					obj = ToDouble(obj) / num;
				}
				else
				{
					if (!Match("%"))
					{
						break;
					}
					object val2 = ParseUnary();
					obj = ToDouble(obj) % ToDouble(val2);
				}
			}
			return obj;
		}

		private object? ParseUnary()
		{
			SkipWhitespace();
			if (Match("!"))
			{
				return !ToBoolean(ParseUnary());
			}
			if (Match("-"))
			{
				object obj = ParseUnary();
				if (obj is long num)
				{
					return -num;
				}
				if (obj is int num2)
				{
					return -num2;
				}
				return 0.0 - ToDouble(obj);
			}
			if (Match("+"))
			{
				return ParseUnary();
			}
			return ParsePrimary();
		}

		private object? ParsePrimary()
		{
			SkipWhitespace();
			if (_pos >= _src.Length)
			{
				return null;
			}
			char c = _src[_pos];
			switch (c)
			{
			case '(':
			{
				_pos++;
				object? result = ParseOr();
				SkipWhitespace();
				if (_pos >= _src.Length || _src[_pos] != ')')
				{
					throw new FormatException("Missing closing parenthesis ')'");
				}
				_pos++;
				return result;
			}
			case '"':
			case '\'':
				return ParseStringLiteral(c);
			default:
				if (char.IsDigit(c) || c == '-')
				{
					return ParseNumberLiteral();
				}
				if (char.IsLetter(c) || c == '_' || c == '$')
				{
					return ParseIdentifierOrFunction();
				}
				throw new FormatException($"Unexpected character '{c}' at position {_pos}");
			}
		}

		private string ParseStringLiteral(char quote)
		{
			_pos++;
			StringBuilder stringBuilder = new StringBuilder();
			while (_pos < _src.Length)
			{
				char c = _src[_pos++];
				if (c == '\\' && _pos < _src.Length)
				{
					char c2 = _src[_pos++];
					StringBuilder stringBuilder2 = stringBuilder;
					stringBuilder2.Append(c2 switch
					{
						'n' => '\n', 
						'r' => '\r', 
						't' => '\t', 
						'\\' => '\\', 
						'"' => '"', 
						'\'' => '\'', 
						_ => c2, 
					});
				}
				else
				{
					if (c == quote)
					{
						return stringBuilder.ToString();
					}
					stringBuilder.Append(c);
				}
			}
			throw new FormatException($"Unterminated string literal starting with {quote}");
		}

		private object ParseNumberLiteral()
		{
			int pos = _pos;
			if (_src[_pos] == '-')
			{
				_pos++;
			}
			bool flag = false;
			while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '.'))
			{
				if (_src[_pos] == '.')
				{
					if (flag)
					{
						break;
					}
					flag = true;
				}
				_pos++;
			}
			string src = _src;
			int num = pos;
			string s = src.Substring(num, _pos - num);
			if (flag && double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
			{
				return result;
			}
			if (long.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var result2))
			{
				return result2;
			}
			return double.Parse(s, CultureInfo.InvariantCulture);
		}

		private object? ParseIdentifierOrFunction()
		{
			int pos = _pos;
			while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '_' || _src[_pos] == '.' || _src[_pos] == '[' || _src[_pos] == ']' || _src[_pos] == '\'' || _src[_pos] == '"') && (_pos >= _src.Length || _src[_pos] != '('))
			{
				_pos++;
			}
			string src = _src;
			int num = pos;
			string text = src.Substring(num, _pos - num).Trim();
			if (text.Equals("true", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			if (text.Equals("false", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			if (text.Equals("null", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			SkipWhitespace();
			if (_pos < _src.Length && _src[_pos] == '(')
			{
				_pos++;
				List<object> list = new List<object>();
				SkipWhitespace();
				if (_pos < _src.Length && _src[_pos] != ')')
				{
					while (true)
					{
						list.Add(ParseOr());
						SkipWhitespace();
						if (!Match(","))
						{
							break;
						}
						SkipWhitespace();
					}
					if (_pos >= _src.Length || _src[_pos] != ')')
					{
						throw new FormatException($"Expected ',' or ')' in argument list of function '{text}' at position {_pos}");
					}
					_pos++;
				}
				else if (_pos < _src.Length && _src[_pos] == ')')
				{
					_pos++;
				}
				return ExecuteFunction(text, list);
			}
			return ResolveVariable(text);
		}

		private object? ExecuteFunction(string name, List<object?> args)
		{
			switch (name.ToLowerInvariant())
			{
			case "now":
				if (args.Count > 0 && args[0] != null)
				{
					string text = args[0]?.ToString() ?? "yyyy-MM-dd HH:mm:ss";
					return DateTime.Now.ToString(text);
				}
				return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
			case "today":
			case "date":
			{
				string text14 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.ToString(text14);
			}
			case "time":
			{
				string text8 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "HH:mm:ss");
				return DateTime.Now.ToString(text8);
			}
			case "yesterday":
			{
				string text7 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.AddDays(-1.0).ToString(text7);
			}
			case "tomorrow":
			{
				string text5 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.AddDays(1.0).ToString(text5);
			}
			case "last_week":
			{
				string text6 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.AddDays(-7.0).ToString(text6);
			}
			case "next_week":
			{
				string text2 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.AddDays(7.0).ToString(text2);
			}
			case "next_monday":
			{
				int num2 = (int)(1 - DateTime.Today.DayOfWeek + 7) % 7;
				if (num2 == 0)
				{
					num2 = 7;
				}
				string text11 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.AddDays(num2).ToString(text11);
			}
			case "last_monday":
			{
				int num4 = (int)(DateTime.Today.DayOfWeek - 1 + 7) % 7;
				if (num4 == 0)
				{
					num4 = 7;
				}
				string text13 = ((args.Count > 0 && args[0] != null) ? args[0].ToString() : "yyyy-MM-dd");
				return DateTime.Today.AddDays(-num4).ToString(text13);
			}
			case "next_day":
			{
				if (args.Count > 0 && args[0] != null && Enum.TryParse<DayOfWeek>(args[0].ToString(), ignoreCase: true, out var result))
				{
					int num3 = (result - DateTime.Today.DayOfWeek + 7) % 7;
					if (num3 == 0)
					{
						num3 = 7;
					}
					string text12 = ((args.Count > 1 && args[1] != null) ? args[1].ToString() : "yyyy-MM-dd");
					return DateTime.Today.AddDays(num3).ToString(text12);
				}
				return DateTime.Today.ToString("yyyy-MM-dd");
			}
			case "date_add":
			{
				double num = ((args.Count > 0) ? ToDouble(args[0]) : 0.0);
				string text9 = ((args.Count > 1 && args[1] != null) ? args[1].ToString().ToLowerInvariant() : "days");
				string text10 = ((args.Count > 2 && args[2] != null) ? args[2].ToString() : "yyyy-MM-dd");
				DateTime dateTime;
				switch (text9)
				{
				case "month":
				case "months":
					dateTime = DateTime.Today.AddMonths((int)num);
					break;
				case "year":
				case "years":
					dateTime = DateTime.Today.AddYears((int)num);
					break;
				case "hour":
				case "hours":
					dateTime = DateTime.Now.AddHours(num);
					break;
				default:
					dateTime = DateTime.Today.AddDays(num);
					break;
				}
				DateTime dateTime2 = dateTime;
				return dateTime2.ToString(text10);
			}
			case "random":
			{
				int num5 = ((args.Count <= 0) ? 1 : Convert.ToInt32(ToDouble(args[0])));
				int num6 = ((args.Count > 1) ? Convert.ToInt32(ToDouble(args[1])) : 100);
				if (num5 > num6)
				{
					int num7 = num6;
					num6 = num5;
					num5 = num7;
				}
				return Random.Shared.Next(num5, num6 + 1);
			}
			case "uuid":
			case "guid":
				return Guid.NewGuid().ToString();
			case "env":
				if (args.Count > 0 && args[0] != null)
				{
					string text3 = args[0].ToString();
					string text4 = Environment.GetEnvironmentVariable(text3);
					if (string.IsNullOrEmpty(text4) && text3.Equals("HOME", StringComparison.OrdinalIgnoreCase))
					{
						text4 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
					}
					return text4 ?? "";
				}
				return "";
			case "upper":
				if (args.Count <= 0)
				{
					return "";
				}
				return args[0]?.ToString()?.ToUpperInvariant() ?? "";
			case "lower":
				if (args.Count <= 0)
				{
					return "";
				}
				return args[0]?.ToString()?.ToLowerInvariant() ?? "";
			case "trim":
				if (args.Count <= 0)
				{
					return "";
				}
				return args[0]?.ToString()?.Trim() ?? "";
			case "len":
			case "length":
				return (args.Count > 0) ? (args[0]?.ToString()?.Length).GetValueOrDefault() : 0;
			default:
				throw new NotSupportedException("Unknown function '" + name + "' in expression.");
			}
		}

		private object? ResolveVariable(string path)
		{
			string text = path;
			if (text.StartsWith("variables.", StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring("variables.".Length);
			}
			else if (text.StartsWith("variables[", StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring("variables[".Length).TrimEnd(']', '\'', '"', ' ');
				text = text.Trim('\'', '"');
			}
			if (_vars.TryGetValue(text, out object value))
			{
				return value;
			}
			if (_vars.TryGetValue(path, out object value2))
			{
				return value2;
			}
			foreach (KeyValuePair<string, object> var in _vars)
			{
				if (var.Key.Equals(text, StringComparison.OrdinalIgnoreCase) || var.Key.Equals(path, StringComparison.OrdinalIgnoreCase))
				{
					return var.Value;
				}
			}
			string text2 = NormalizeVarKey(text);
			if (!string.IsNullOrEmpty(text2))
			{
				foreach (KeyValuePair<string, object> var2 in _vars)
				{
					if (NormalizeVarKey(var2.Key) == text2)
					{
						return var2.Value;
					}
				}
			}
			return null;
		}

		private static string NormalizeVarKey(string key)
		{
			if (string.IsNullOrWhiteSpace(key))
			{
				return "";
			}
			return Regex.Replace(Regex.Replace(key.Trim(), "^getdata\\d*_", "getdata_", RegexOptions.IgnoreCase), "[\\s_]+", "").ToLowerInvariant();
		}

		private bool Match(string op)
		{
			if (_pos + op.Length <= _src.Length && _src.Substring(_pos, op.Length) == op)
			{
				_pos += op.Length;
				return true;
			}
			return false;
		}

		private bool MatchKeyword(string kw)
		{
			if (_pos + kw.Length <= _src.Length && _src.Substring(_pos, kw.Length).Equals(kw, StringComparison.OrdinalIgnoreCase))
			{
				int num = _pos + kw.Length;
				if (num >= _src.Length || !char.IsLetterOrDigit(_src[num]))
				{
					_pos = num;
					return true;
				}
			}
			return false;
		}

		private bool IsDigitNext()
		{
			if (_pos + 1 < _src.Length)
			{
				return char.IsDigit(_src[_pos + 1]);
			}
			return false;
		}

		private void SkipWhitespace()
		{
			while (_pos < _src.Length && char.IsWhiteSpace(_src[_pos]))
			{
				_pos++;
			}
		}

		private static bool ToBoolean(object? val)
		{
			if (val == null)
			{
				return false;
			}
			if (val is bool)
			{
				return (bool)val;
			}
			if (val is string text)
			{
				if (bool.TryParse(text, out var result))
				{
					return result;
				}
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text != "0";
				}
				return false;
			}
			if (double.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result2))
			{
				return Math.Abs(result2) > 1E-12;
			}
			return true;
		}

		private static double ToDouble(object? val)
		{
			if (val == null)
			{
				return 0.0;
			}
			if (val is double)
			{
				return (double)val;
			}
			if (val is int num)
			{
				return num;
			}
			if (val is long num2)
			{
				return num2;
			}
			if (val is decimal num3)
			{
				return (double)num3;
			}
			if (double.TryParse(val.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
			{
				return result;
			}
			return 0.0;
		}

		private static int CompareValues(object? a, object? b)
		{
			if (a == null && b == null)
			{
				return 0;
			}
			if (a == null)
			{
				return -1;
			}
			if (b == null)
			{
				return 1;
			}
			if (a is bool flag && b is bool value)
			{
				return flag.CompareTo(value);
			}
			if (IsNumeric(a) && IsNumeric(b))
			{
				double num = ToDouble(a);
				double value2 = ToDouble(b);
				return num.CompareTo(value2);
			}
			return string.Compare(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsNumeric(object val)
		{
			if ((!(val is sbyte) && !(val is byte) && !(val is short) && !(val is ushort) && !(val is int) && !(val is uint) && !(val is long) && !(val is ulong) && !(val is float) && !(val is double) && !(val is decimal)) || 1 == 0)
			{
				if (val is string s)
				{
					double result;
					return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out result);
				}
				return false;
			}
			return true;
		}
	}

	private static readonly Regex TemplateRegex = new Regex("\\{\\{(.*?)\\}\\}", RegexOptions.Compiled | RegexOptions.Singleline);

	public bool Evaluate(string condition)
	{
		if (string.IsNullOrWhiteSpace(condition))
		{
			return false;
		}
		string text = variables.Resolve(condition).Trim();
		try
		{
			object obj = EvaluateExpression(text, null);
			if (obj is bool result)
			{
				return result;
			}
			if (bool.TryParse(obj?.ToString(), out var result2))
			{
				return result2;
			}
		}
		catch
		{
		}
		if (text.Contains("&&"))
		{
			return text.Split("&&").All((string p) => EvaluateSingle(p.Trim()));
		}
		if (text.Contains("||"))
		{
			return text.Split("||").Any((string p) => EvaluateSingle(p.Trim()));
		}
		return EvaluateSingle(text);
	}

	private static bool EvaluateSingle(string expr)
	{
		expr = expr.Trim();
		if (expr.Contains("!="))
		{
			return Compare(expr, "!=");
		}
		if (expr.Contains(">="))
		{
			return Compare(expr, ">=");
		}
		if (expr.Contains("<="))
		{
			return Compare(expr, "<=");
		}
		if (expr.Contains("=="))
		{
			return Compare(expr, "==");
		}
		if (expr.Contains(">"))
		{
			return Compare(expr, ">");
		}
		if (expr.Contains("<"))
		{
			return Compare(expr, "<");
		}
		if (bool.TryParse(expr, out var result))
		{
			return result;
		}
		if (expr.Equals("true", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (expr.Equals("false", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return !string.IsNullOrEmpty(expr);
	}

	private static bool Compare(string expr, string op)
	{
		int num = expr.IndexOf(op, StringComparison.Ordinal);
		string text = expr.Substring(0, num).Trim().Trim('\'', '"');
		string text2 = expr.Substring(num + op.Length).Trim().Trim('\'', '"');
		if (double.TryParse(text, out var result) && double.TryParse(text2, out var result2))
		{
			return op switch
			{
				"==" => result == result2, 
				"!=" => result != result2, 
				">" => result > result2, 
				"<" => result < result2, 
				">=" => result >= result2, 
				"<=" => result <= result2, 
				_ => false, 
			};
		}
		int num2 = string.Compare(text, text2, StringComparison.OrdinalIgnoreCase);
		return op switch
		{
			"==" => num2 == 0, 
			"!=" => num2 != 0, 
			">" => num2 > 0, 
			"<" => num2 < 0, 
			">=" => num2 >= 0, 
			"<=" => num2 <= 0, 
			_ => false, 
		};
	}

	public static string EvaluateTemplate(string template, IDictionary<string, object?>? vars)
	{
		if (string.IsNullOrEmpty(template))
		{
			return template;
		}
		return TemplateRegex.Replace(template, delegate(Match match)
		{
			string text = match.Groups[1].Value.Trim();
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			try
			{
				object obj = EvaluateExpression(text, vars);
				return (obj == null) ? "" : ((obj is bool) ? (((bool)obj) ? "true" : "false") : ((!(obj is DateTime dateTime)) ? (obj.ToString() ?? "") : dateTime.ToString("yyyy-MM-dd HH:mm:ss")));
			}
			catch (Exception ex)
			{
				return "[Error: " + ex.Message + "]";
			}
		});
	}

	public static object? EvaluateExpression(string expression, IDictionary<string, object?>? vars)
	{
		if (string.IsNullOrWhiteSpace(expression))
		{
			return null;
		}
		return new ExpressionParser(expression, vars).Parse();
	}
}
