using System;
using System.Globalization;
using System.Windows.Data;
using AutoMake.App.Services;

namespace AutoMake.App.Converters;

public class LockTooltipConverter : IValueConverter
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
			return LocalizationService.Instance.T("Khóa chỉnh sửa", "Lock editing", "편집 잠금");
		}
		return LocalizationService.Instance.T("Mở khóa chỉnh sửa", "Unlock editing", "편집 잠금 해제");
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
