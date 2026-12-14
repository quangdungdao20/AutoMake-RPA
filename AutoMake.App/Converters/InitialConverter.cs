using System;
using System.Globalization;
using System.Windows.Data;

namespace AutoMake.App.Converters;

public class InitialConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		if (!(value is string { Length: >0 } text))
		{
			return "?";
		}
		return text[0].ToString().ToUpperInvariant();
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
