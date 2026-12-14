using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace AutoMake.App.Converters;

public class WatchingToColorConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		bool flag = default(bool);
		int num;
		if (value is bool)
		{
			flag = (bool)value;
			num = 1;
		}
		else
		{
			num = 0;
		}
		if (((uint)num & (flag ? 1u : 0u)) == 0)
		{
			return new SolidColorBrush(Color.FromRgb(96, 125, 139));
		}
		return new SolidColorBrush(Color.FromRgb(76, 175, 80));
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
