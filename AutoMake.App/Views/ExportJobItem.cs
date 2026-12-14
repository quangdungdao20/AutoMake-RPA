using System;
using System.ComponentModel;
using System.Globalization;

namespace AutoMake.App.Views;

public class ExportJobItem : INotifyPropertyChanged
{
	private bool _isSelected;

	public bool IsSelected
	{
		get
		{
			return _isSelected;
		}
		set
		{
			if (_isSelected != value)
			{
				_isSelected = value;
				this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsSelected"));
			}
		}
	}

	public string Name { get; set; } = "";

	public string FilePath { get; set; } = "";

	public DateTime LastModified { get; set; }

	public string LastModifiedText
	{
		get
		{
			if (!(LastModified == default(DateTime)))
			{
				return LastModified.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
			}
			return "-";
		}
	}

	public long FileSizeBytes { get; set; }

	public string FileSizeText
	{
		get
		{
			if (FileSizeBytes > 1048576)
			{
				return $"{(double)FileSizeBytes / 1048576.0:F1} MB";
			}
			return $"{Math.Max(1L, FileSizeBytes / 1024)} KB";
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;
}
