using System;
using System.Globalization;
using System.Windows.Data;

namespace AutoMake.App.Converters;

public class ZeroBasedToOneBasedConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		if (!(value is int num))
		{
			return "";
		}
		return (num + 1).ToString();
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
