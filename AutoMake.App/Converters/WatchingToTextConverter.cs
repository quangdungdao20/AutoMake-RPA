using System;
using System.Globalization;
using System.Windows.Data;
using AutoMake.App.Services;

namespace AutoMake.App.Converters;

public class WatchingToTextConverter : IValueConverter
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
			return LocalizationService.Instance.T("Không theo dõi", "Not watching", "모니터링 안 함");
		}
		return LocalizationService.Instance.T("Đang theo dõi...", "Watching...", "모니터링 중...");
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
