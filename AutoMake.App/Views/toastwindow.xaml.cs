using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AutoMake.App.Views;

public partial class ToastWindow : Window
{

	public ToastWindow()
		: this("workflow")
	{
	}

	public ToastWindow(string workflowName)
	{
		InitializeComponent();
		string text = (string.IsNullOrWhiteSpace(workflowName) ? "Workflow" : workflowName);
		MessageText.Text = "✔  " + text;
	}

	private void Window_Loaded(object sender, RoutedEventArgs e)
	{
		Rect workArea = SystemParameters.WorkArea;
		base.Left = workArea.Right - base.Width - 10.0;
		base.Top = workArea.Bottom;
		DoubleAnimation animation = new DoubleAnimation
		{
			To = workArea.Bottom - base.Height - 10.0,
			Duration = TimeSpan.FromMilliseconds(300.0),
			EasingFunction = new QuadraticEase
			{
				EasingMode = EasingMode.EaseOut
			}
		};
		BeginAnimation(Window.TopProperty, animation);
		try
		{
			SystemSounds.Asterisk.Play();
		}
		catch
		{
		}
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(4.0)
		};
		timer.Tick += delegate
		{
			timer.Stop();
			CloseOut();
		};
		timer.Start();
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		CloseOut();
	}

	private void CloseOut()
	{
		DoubleAnimation doubleAnimation = new DoubleAnimation
		{
			To = SystemParameters.WorkArea.Bottom,
			Duration = TimeSpan.FromMilliseconds(300.0),
			EasingFunction = new QuadraticEase
			{
				EasingMode = EasingMode.EaseIn
			}
		};
		doubleAnimation.Completed += delegate
		{
			Close();
		};
		BeginAnimation(Window.TopProperty, doubleAnimation);
	}

}
