using System;
using System.Globalization;
using System.Windows.Data;
using AutoMake.Abstractions.Enums;
using AutoMake.App.Services;

namespace AutoMake.App.Converters;

public class JobStatusToTextConverter : IValueConverter, IMultiValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		if (value is JobStatus)
		{
			switch ((JobStatus)value)
			{
			case JobStatus.Completed:
				return LocalizationService.Instance.T("Thành công", "Completed", "완료");
			case JobStatus.Failed:
				return LocalizationService.Instance.T("Thất bại", "Failed", "실패");
			case JobStatus.Running:
				return LocalizationService.Instance.T("Đang chạy", "Running", "실행 중");
			case JobStatus.Paused:
				return LocalizationService.Instance.T("Tạm dừng", "Paused", "일시 중지");
			case JobStatus.Cancelled:
				return LocalizationService.Instance.T("Đã hủy", "Cancelled", "취소됨");
			}
		}
		return value?.ToString() ?? string.Empty;
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}

	public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
	{
		if (values.Length == 0)
		{
			return string.Empty;
		}
		return Convert(values[0], targetType, parameter, culture);
	}

	public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
