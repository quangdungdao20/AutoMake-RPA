using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace AutoMake.App.Services;

public static class LocalizationBehavior
{
	public static readonly DependencyProperty EnabledProperty;

	private static readonly DependencyProperty OriginalTextProperty;

	private static readonly DependencyProperty OriginalToolTipProperty;

	private static readonly List<FrameworkElement> Roots;

	static LocalizationBehavior()
	{
		EnabledProperty = DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(LocalizationBehavior), new PropertyMetadata(false, OnEnabledChanged));
		OriginalTextProperty = DependencyProperty.RegisterAttached("OriginalText", typeof(string), typeof(LocalizationBehavior));
		OriginalToolTipProperty = DependencyProperty.RegisterAttached("OriginalToolTip", typeof(string), typeof(LocalizationBehavior));
		Roots = new List<FrameworkElement>();
		EventManager.RegisterClassHandler(typeof(Expander), Expander.ExpandedEvent, (RoutedEventHandler)delegate(object sender, RoutedEventArgs _)
		{
			if (sender is Expander parent)
			{
				Apply(parent);
			}
		});
	}

	public static void SetEnabled(DependencyObject element, bool value)
	{
		element.SetValue(EnabledProperty, value);
	}

	public static bool GetEnabled(DependencyObject element)
	{
		return (bool)element.GetValue(EnabledProperty);
	}

	private static void OnEnabledChanged(DependencyObject? sender, DependencyPropertyChangedEventArgs e)
	{
		FrameworkElement root = sender as FrameworkElement;
		if (root == null)
		{
			return;
		}
		object newValue = e.NewValue;
		if (!(newValue is bool) || !(bool)newValue)
		{
			return;
		}
		root.Loaded += delegate
		{
			if (!Roots.Contains(root))
			{
				Roots.Add(root);
			}
			Apply(root);
		};
		root.Unloaded += delegate
		{
			Roots.Remove(root);
		};
		LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
		LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
	}

	private static void OnLanguageChanged(object? sender, EventArgs e)
	{
		FrameworkElement[] array = Roots.ToArray();
		foreach (FrameworkElement frameworkElement in array)
		{
			if (frameworkElement.IsLoaded)
			{
				Apply(frameworkElement);
			}
		}
	}

	private static void Apply(DependencyObject parent)
	{
		foreach (DependencyObject item in Enumerate(parent))
		{
			if (item is TextBlock textBlock && !(textBlock.ReadLocalValue(TextBlock.TextProperty) is BindingExpressionBase))
			{
				string text = ((string)textBlock.GetValue(OriginalTextProperty)) ?? textBlock.Text;
				textBlock.SetValue(OriginalTextProperty, text);
				textBlock.Text = LocalizationService.Instance.TranslateUiText(text);
			}
			else if (item is Run run)
			{
				string text2 = ((string)run.GetValue(OriginalTextProperty)) ?? run.Text;
				run.SetValue(OriginalTextProperty, text2);
				run.Text = LocalizationService.Instance.TranslateUiText(text2);
			}
			else if (item is ContentControl contentControl && !(contentControl.ReadLocalValue(ContentControl.ContentProperty) is BindingExpressionBase) && contentControl.Content is string)
			{
				string text3 = ((string)contentControl.GetValue(OriginalTextProperty)) ?? ((string)contentControl.Content);
				contentControl.SetValue(OriginalTextProperty, text3);
				contentControl.Content = LocalizationService.Instance.TranslateUiText(text3);
			}
			else if (item is HeaderedContentControl headeredContentControl && !(headeredContentControl.ReadLocalValue(HeaderedContentControl.HeaderProperty) is BindingExpressionBase) && headeredContentControl.Header is string)
			{
				string text4 = ((string)headeredContentControl.GetValue(OriginalTextProperty)) ?? ((string)headeredContentControl.Header);
				headeredContentControl.SetValue(OriginalTextProperty, text4);
				headeredContentControl.Header = LocalizationService.Instance.TranslateUiText(text4);
			}
			if (item is FrameworkElement { ToolTip: string toolTip } frameworkElement)
			{
				string text5 = ((string)frameworkElement.GetValue(OriginalToolTipProperty)) ?? toolTip;
				frameworkElement.SetValue(OriginalToolTipProperty, text5);
				frameworkElement.ToolTip = LocalizationService.Instance.TranslateUiText(text5);
			}
		}
	}

	private static IEnumerable<DependencyObject> Enumerate(DependencyObject parent)
	{
		HashSet<DependencyObject> visited = new HashSet<DependencyObject>();
		return EnumerateInternal(parent, visited);
	}

	private static IEnumerable<DependencyObject> EnumerateInternal(DependencyObject parent, HashSet<DependencyObject> visited)
	{
		if (!visited.Add(parent))
		{
			yield break;
		}
		yield return parent;
		if ((parent is Visual || parent is Visual3D) ? true : false)
		{
			int count = VisualTreeHelper.GetChildrenCount(parent);
			for (int i = 0; i < count; i++)
			{
				DependencyObject child = VisualTreeHelper.GetChild(parent, i);
				foreach (DependencyObject item in EnumerateInternal(child, visited))
				{
					yield return item;
				}
			}
		}
		foreach (object child2 in LogicalTreeHelper.GetChildren(parent))
		{
			if (!(child2 is DependencyObject parent2))
			{
				continue;
			}
			foreach (DependencyObject item2 in EnumerateInternal(parent2, visited))
			{
				yield return item2;
			}
		}
	}
}
