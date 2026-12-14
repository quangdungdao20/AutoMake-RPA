using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class ExportWorkflowsDialog : Window
{
	private readonly List<ExportJobItem> _allItems = new List<ExportJobItem>();

	private readonly ObservableCollection<ExportJobItem> _filteredItems = new ObservableCollection<ExportJobItem>();








	public ExportWorkflowsDialog(IEnumerable<JobLibraryItemViewModel> jobs)
	{
		InitializeComponent();
		foreach (JobLibraryItemViewModel job in jobs)
		{
			long fileSizeBytes = 0L;
			try
			{
				if (File.Exists(job.FilePath))
				{
					fileSizeBytes = new FileInfo(job.FilePath).Length;
				}
			}
			catch
			{
			}
			ExportJobItem exportJobItem = new ExportJobItem
			{
				Name = job.Name,
				FilePath = job.FilePath,
				LastModified = job.LastModified,
				FileSizeBytes = fileSizeBytes,
				IsSelected = false
			};
			exportJobItem.PropertyChanged += Item_PropertyChanged;
			_allItems.Add(exportJobItem);
		}
		ApplyFilter();
		UpdateSelectionState();
	}

	private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
	{
		if (e.LeftButton == MouseButtonState.Pressed)
		{
			DragMove();
		}
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		base.DialogResult = false;
		Close();
	}

	private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "IsSelected")
		{
			UpdateSelectionState();
		}
	}

	private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		ApplyFilter();
	}

	private void ApplyFilter()
	{
		string value = SearchBox.Text?.Trim().ToLowerInvariant() ?? "";
		_filteredItems.Clear();
		foreach (ExportJobItem allItem in _allItems)
		{
			if (string.IsNullOrEmpty(value) || allItem.Name.ToLowerInvariant().Contains(value))
			{
				_filteredItems.Add(allItem);
			}
		}
		JobsGrid.ItemsSource = _filteredItems;
		UpdateSelectionState();
	}

	private void SelectAll_Click(object sender, RoutedEventArgs e)
	{
		foreach (ExportJobItem filteredItem in _filteredItems)
		{
			filteredItem.IsSelected = true;
		}
		UpdateSelectionState();
	}

	private void DeselectAll_Click(object sender, RoutedEventArgs e)
	{
		foreach (ExportJobItem filteredItem in _filteredItems)
		{
			filteredItem.IsSelected = false;
		}
		UpdateSelectionState();
	}

	private void ItemCheckBox_Click(object sender, RoutedEventArgs e)
	{
		UpdateSelectionState();
	}

	private void JobsGrid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		if (JobsGrid.SelectedItem is ExportJobItem exportJobItem)
		{
			exportJobItem.IsSelected = !exportJobItem.IsSelected;
			UpdateSelectionState();
		}
	}

	private void UpdateSelectionState()
	{
		int num = _allItems.Count((ExportJobItem i) => i.IsSelected);
		int count = _allItems.Count;
		SelectedCountText.Text = $"Selected: {num} / {count} workflow(s)";
		ExportButton.IsEnabled = num > 0;
		ExportButtonText.Text = ((num > 0) ? $"Export {num} Workflow(s)" : "Export Workflows");
	}

	private void Export_Click(object sender, RoutedEventArgs e)
	{
		List<ExportJobItem> list = _allItems.Where((ExportJobItem i) => i.IsSelected).ToList();
		if (list.Count != 0)
		{
			if (RadioZip.IsChecked == true)
			{
				ExportAsZip(list);
			}
			else
			{
				ExportAsJson(list);
			}
		}
	}

	private void ExportAsZip(List<ExportJobItem> selected)
	{
		string fileName = ((selected.Count == 1) ? $"{selected[0].Name}_{DateTime.Now:yyyyMMdd_HHmmss}.zip" : $"Workflows_Export_{DateTime.Now:yyyyMMdd_HHmmss}.zip");
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Title = "Export ZIP Archive",
			Filter = "ZIP Archive (*.zip)|*.zip",
			FileName = fileName
		};
		if (saveFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			if (File.Exists(saveFileDialog.FileName))
			{
				File.Delete(saveFileDialog.FileName);
			}
			using (ZipArchive destination = ZipFile.Open(saveFileDialog.FileName, ZipArchiveMode.Create))
			{
				foreach (ExportJobItem item in selected)
				{
					if (File.Exists(item.FilePath))
					{
						string fileName2 = Path.GetFileName(item.FilePath);
						destination.CreateEntryFromFile(item.FilePath, fileName2, CompressionLevel.Optimal);
					}
				}
			}
			PromptOpenDestination(saveFileDialog.FileName, isFile: true, selected.Count);
			base.DialogResult = true;
			Close();
		}
		catch (Exception ex)
		{
			MessageBox.Show("Error exporting ZIP: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void ExportAsJson(List<ExportJobItem> selected)
	{
		if (selected.Count == 1)
		{
			ExportJobItem exportJobItem = selected[0];
			SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Title = "Export JSON Workflow",
				Filter = "JSON Workflow (*.json)|*.json",
				FileName = Path.GetFileName(exportJobItem.FilePath)
			};
			if (saveFileDialog.ShowDialog(this) == true)
			{
				try
				{
					File.Copy(exportJobItem.FilePath, saveFileDialog.FileName, overwrite: true);
					PromptOpenDestination(saveFileDialog.FileName, isFile: true, 1);
					base.DialogResult = true;
					Close();
					return;
				}
				catch (Exception ex)
				{
					MessageBox.Show("Error exporting file: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
					return;
				}
			}
			return;
		}
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = "Select Destination Folder to Export Workflows"
		};
		if (openFolderDialog.ShowDialog(this) != true)
		{
			return;
		}
		try
		{
			string folderName = openFolderDialog.FolderName;
			foreach (ExportJobItem item in selected)
			{
				if (File.Exists(item.FilePath))
				{
					string destFileName = Path.Combine(folderName, Path.GetFileName(item.FilePath));
					File.Copy(item.FilePath, destFileName, overwrite: true);
				}
			}
			PromptOpenDestination(folderName, isFile: false, selected.Count);
			base.DialogResult = true;
			Close();
		}
		catch (Exception ex2)
		{
			MessageBox.Show("Error exporting files: " + ex2.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void PromptOpenDestination(string destination, bool isFile, int count)
	{
		if (MessageBox.Show($"{count} workflow(s) exported successfully!\nDestination: {destination}\n\nDo you want to open the destination folder now?", "Success", MessageBoxButton.YesNo, MessageBoxImage.Asterisk) != MessageBoxResult.Yes)
		{
			return;
		}
		try
		{
			if (isFile)
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = "explorer.exe",
					Arguments = "/select,\"" + destination + "\"",
					UseShellExecute = true
				});
			}
			else
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = destination,
					UseShellExecute = true
				});
			}
		}
		catch
		{
		}
	}

}
