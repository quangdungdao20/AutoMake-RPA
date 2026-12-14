using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace AutoMake.App.Converters;

public class OverdueToColorConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		return new SolidColorBrush((value is bool && (bool)value) ? Color.FromRgb(244, 67, 54) : Color.FromRgb(96, 125, 139));
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
