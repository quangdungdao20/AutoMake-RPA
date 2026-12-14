using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AutoMake.App.Converters;

public class NullToVisibilityConverter : IValueConverter
{
	public bool Invert { get; set; }

	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		bool flag = value != null;
		if (Invert)
		{
			flag = !flag;
		}
		return (!flag) ? Visibility.Collapsed : Visibility.Visible;
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
