using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class SettingsView : UserControl
{

	public SettingsView()
	{
		InitializeComponent();
		base.DataContextChanged += delegate(object _, DependencyPropertyChangedEventArgs e)
		{
			if (e.OldValue is SettingsViewModel settingsViewModel)
			{
				settingsViewModel.PropertyChanged -= OnVmPropertyChanged;
			}
			if (e.NewValue is SettingsViewModel settingsViewModel2)
			{
				settingsViewModel2.PropertyChanged += OnVmPropertyChanged;
			}
		};
		base.Loaded += async delegate
		{
			if (base.DataContext is SettingsViewModel settingsViewModel)
			{
				await settingsViewModel.RefreshVirtualComAsync();
			}
		};
	}

	private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != "IsSaved")
		{
			return;
		}
		SettingsViewModel vm = sender as SettingsViewModel;
		if (vm != null && vm.IsSaved)
		{
			DispatcherTimer timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2.0)
			};
			timer.Tick += delegate
			{
				timer.Stop();
				vm.IsSaved = false;
			};
			timer.Start();
		}
	}

}
