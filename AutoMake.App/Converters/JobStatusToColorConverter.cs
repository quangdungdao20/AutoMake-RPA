using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Converters;

public class JobStatusToColorConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		if (value is JobStatus)
		{
			return (JobStatus)value switch
			{
				JobStatus.Running => new SolidColorBrush(Color.FromRgb(33, 150, 243)), 
				JobStatus.Completed => new SolidColorBrush(Color.FromRgb(76, 175, 80)), 
				JobStatus.Failed => new SolidColorBrush(Color.FromRgb(244, 67, 54)), 
				JobStatus.Paused => new SolidColorBrush(Color.FromRgb(byte.MaxValue, 152, 0)), 
				_ => new SolidColorBrush(Colors.Gray), 
			};
		}
		return new SolidColorBrush(Colors.Gray);
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
