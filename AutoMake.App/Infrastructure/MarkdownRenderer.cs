using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Infrastructure;

public static class MarkdownRenderer
{
	private static readonly FontFamily CleanFont = new FontFamily("Segoe UI, Arial, Helvetica, sans-serif");

	private static readonly FontFamily CodeFont = new FontFamily("Consolas, Courier New, monospace");

	public static readonly DependencyProperty MarkdownTextProperty = DependencyProperty.RegisterAttached("MarkdownText", typeof(string), typeof(MarkdownRenderer), new PropertyMetadata(string.Empty, OnMarkdownTextChanged));

	public static string GetMarkdownText(DependencyObject obj)
	{
		return (string)obj.GetValue(MarkdownTextProperty);
	}

	public static void SetMarkdownText(DependencyObject obj, string value)
	{
		obj.SetValue(MarkdownTextProperty, value);
	}

	private static void OnMarkdownTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		if (!(d is ContentControl contentControl))
		{
			return;
		}
		string text = e.NewValue as string;
		if (string.IsNullOrEmpty(text))
		{
			contentControl.Content = null;
			return;
		}
		bool isUser = false;
		if (contentControl.DataContext is AssistantChatMessage assistantChatMessage)
		{
			isUser = assistantChatMessage.IsUser;
		}
		contentControl.Content = RenderMarkdown(text, isUser);
	}

	public static UIElement RenderMarkdown(string markdown, bool isUser = false)
	{
		StackPanel rootPanel = new StackPanel
		{
			Margin = new Thickness(0.0)
		};
		string[] array = markdown.Split(new string[3] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
		string currentBlockType = "Paragraph";
		List<string> codeBlockLines = new List<string>();
		List<string> tableLines = new List<string>();
		List<string> paragraphText = new List<string>();
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (text.TrimStart().StartsWith("```"))
			{
				if (currentBlockType == "Code")
				{
					FlushCurrentBlock();
					currentBlockType = "Paragraph";
				}
				else
				{
					FlushCurrentBlock();
					currentBlockType = "Code";
				}
				continue;
			}
			if (currentBlockType == "Code")
			{
				codeBlockLines.Add(text);
				continue;
			}
			if (text.TrimStart().StartsWith("|"))
			{
				if (currentBlockType != "Table")
				{
					FlushCurrentBlock();
					currentBlockType = "Table";
				}
				tableLines.Add(text);
				continue;
			}
			if (currentBlockType == "Table")
			{
				FlushCurrentBlock();
				currentBlockType = "Paragraph";
			}
			if (text.TrimStart().StartsWith("- ") || text.TrimStart().StartsWith("* ") || Regex.IsMatch(text.TrimStart(), "^\\d+\\.\\s"))
			{
				FlushCurrentBlock();
				rootPanel.Children.Add(RenderListItem(text, isUser));
			}
			else if (string.IsNullOrWhiteSpace(text))
			{
				FlushCurrentBlock();
			}
			else
			{
				paragraphText.Add(text);
			}
		}
		FlushCurrentBlock();
		return rootPanel;
		void FlushCurrentBlock()
		{
			if (currentBlockType == "Code" && codeBlockLines.Count > 0)
			{
				rootPanel.Children.Add(RenderCodeBlock(string.Join("\n", codeBlockLines)));
				codeBlockLines.Clear();
			}
			else if (currentBlockType == "Table" && tableLines.Count > 0)
			{
				rootPanel.Children.Add(RenderTable(tableLines, isUser));
				tableLines.Clear();
			}
			else if (paragraphText.Count > 0)
			{
				rootPanel.Children.Add(RenderParagraph(string.Join("\n", paragraphText), isUser));
				paragraphText.Clear();
			}
		}
	}

	private static UIElement RenderListItem(string line, bool isUser)
	{
		string text = line.TrimStart();
		string text2 = "";
		string text3 = "• ";
		if (text.StartsWith("- "))
		{
			text2 = text.Substring(2);
		}
		else if (text.StartsWith("* "))
		{
			text2 = text.Substring(2);
		}
		else
		{
			Match match = Regex.Match(text, "^(\\d+\\.)\\s(.*)");
			if (match.Success)
			{
				text3 = match.Groups[1].Value + " ";
				text2 = match.Groups[2].Value;
			}
		}
		Grid obj = new Grid
		{
			Margin = new Thickness(8.0, 1.0, 0.0, 1.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(16.0)
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				}
			}
		};
		TextBlock element = new TextBlock
		{
			Text = text3,
			FontWeight = FontWeights.Bold,
			Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(isUser ? "#FFFFFF" : "#FFFFFF")),
			FontSize = 11.0,
			FontFamily = CleanFont,
			VerticalAlignment = VerticalAlignment.Top
		};
		Grid.SetColumn(element, 0);
		obj.Children.Add(element);
		FrameworkElement element2 = RenderInlineStyles(text2, isUser);
		Grid.SetColumn(element2, 1);
		obj.Children.Add(element2);
		return obj;
	}

	private static UIElement RenderParagraph(string text, bool isUser)
	{
		string text2 = text.Trim();
		if (text2.StartsWith("#"))
		{
			Match match = Regex.Match(text2, "^(#+)\\s*(.*)");
			if (match.Success)
			{
				int length = match.Groups[1].Value.Length;
				string value = match.Groups[2].Value;
				double fontSize = length switch
				{
					1 => 15.0, 
					2 => 13.0, 
					3 => 11.5, 
					_ => 11.0, 
				};
				return new TextBox
				{
					Text = value,
					FontSize = fontSize,
					FontWeight = FontWeights.Bold,
					Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(isUser ? "#FFFFFF" : "#FFFFFF")),
					Margin = new Thickness(0.0, 6.0, 0.0, 4.0),
					TextWrapping = TextWrapping.Wrap,
					FontFamily = CleanFont,
					IsReadOnly = true,
					BorderThickness = new Thickness(0.0),
					Background = Brushes.Transparent,
					Padding = new Thickness(0.0),
					IsTabStop = false,
					CaretBrush = Brushes.Transparent
				};
			}
		}
		FrameworkElement frameworkElement = RenderInlineStyles(text, isUser);
		frameworkElement.Margin = new Thickness(0.0, 1.0, 0.0, 3.0);
		return frameworkElement;
	}

	private static FrameworkElement RenderInlineStyles(string text, bool isUser)
	{
		TextBlock textBlock = new TextBlock
		{
			TextWrapping = TextWrapping.Wrap,
			Foreground = Brushes.White,
			FontSize = 11.0,
			FontFamily = CleanFont,
			Margin = new Thickness(0.0)
		};
		string pattern = "(\\*\\*.*?\\*\\*|`.*?`)";
		string[] array = Regex.Split(text, pattern);
		foreach (string text2 in array)
		{
			if (text2.StartsWith("**") && text2.EndsWith("**") && text2.Length >= 4)
			{
				string text3 = text2.Substring(2, text2.Length - 4);
				textBlock.Inlines.Add(new Run(text3)
				{
					FontWeight = FontWeights.Bold,
					Foreground = Brushes.White,
					FontFamily = CleanFont
				});
			}
			else if (text2.StartsWith("`") && text2.EndsWith("`") && text2.Length >= 2)
			{
				string text4 = text2.Substring(1, text2.Length - 2);
				Border childUIElement = new Border
				{
					Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")),
					BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569")),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(3.0),
					Padding = new Thickness(3.0, 0.0, 3.0, 1.0),
					Child = new TextBlock
					{
						Text = text4,
						FontFamily = CodeFont,
						Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F472B6")),
						FontSize = 10.0
					}
				};
				textBlock.Inlines.Add(new InlineUIContainer(childUIElement));
			}
			else if (!string.IsNullOrEmpty(text2))
			{
				textBlock.Inlines.Add(new Run(text2)
				{
					FontFamily = CleanFont,
					Foreground = Brushes.White
				});
			}
		}
		return textBlock;
	}

	private static UIElement RenderCodeBlock(string code)
	{
		Border obj = new Border
		{
			Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2D3748")),
			BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4A5568")),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		};
		Grid grid = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition
				{
					Height = new GridLength(1.0, GridUnitType.Star)
				}
			}
		};
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = false,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		TextBlock element = new TextBlock
		{
			Text = "CODE BLOCK",
			FontSize = 9.0,
			FontWeight = FontWeights.Bold,
			Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A0AEC0")),
			VerticalAlignment = VerticalAlignment.Center,
			FontFamily = CleanFont
		};
		DockPanel.SetDock(element, Dock.Left);
		dockPanel.Children.Add(element);
		Button copyBtn = new Button
		{
			Content = "COPY",
			FontSize = 8.0,
			FontWeight = FontWeights.Bold,
			Padding = new Thickness(5.0, 1.0, 5.0, 1.0),
			Background = Brushes.Transparent,
			BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4A5568")),
			Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#63B3ED")),
			Cursor = Cursors.Hand,
			Height = 18.0,
			FontFamily = CleanFont
		};
		copyBtn.Click += delegate
		{
			try
			{
				Clipboard.SetText(code);
				copyBtn.Content = "COPIED!";
				DispatcherTimer timer = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(1.5)
				};
				timer.Tick += delegate
				{
					copyBtn.Content = "COPY";
					timer.Stop();
				};
				timer.Start();
			}
			catch
			{
			}
		};
		DockPanel.SetDock(copyBtn, Dock.Right);
		dockPanel.Children.Add(copyBtn);
		Grid.SetRow(dockPanel, 0);
		grid.Children.Add(dockPanel);
		TextBox element2 = new TextBox
		{
			Text = code,
			FontFamily = CodeFont,
			FontSize = 10.5,
			Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A7F3D0")),
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			IsReadOnly = true,
			TextWrapping = TextWrapping.Wrap,
			AcceptsReturn = true,
			Padding = new Thickness(0.0),
			IsTabStop = false,
			CaretBrush = Brushes.Transparent
		};
		Grid.SetRow(element2, 1);
		grid.Children.Add(element2);
		obj.Child = grid;
		return obj;
	}

	private static UIElement RenderTable(List<string> tableLines, bool isUser)
	{
		if (tableLines.Count < 1)
		{
			return new Grid();
		}
		ScrollViewer scrollViewer = new ScrollViewer
		{
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		};
		Border border = new Border
		{
			Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2D3748")),
			BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4A5568")),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(1.0)
		};
		Grid grid = new Grid();
		List<string> list = ParseCells(tableLines[0]);
		int count = list.Count;
		if (count == 0)
		{
			return new Grid();
		}
		for (int i = 0; i < count; i++)
		{
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
		}
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		for (int j = 0; j < count; j++)
		{
			Border border2 = new Border
			{
				Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4A5568")),
				Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
				BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#718096")),
				BorderThickness = new Thickness(0.0, 0.0, (j < count - 1) ? 1 : 0, 1.0),
				MinWidth = 80.0
			};
			border2.Child = new TextBlock
			{
				Text = list[j],
				FontWeight = FontWeights.Bold,
				Foreground = new SolidColorBrush(Colors.White),
				FontSize = 10.5,
				FontFamily = CleanFont,
				TextWrapping = TextWrapping.NoWrap
			};
			Grid.SetRow(border2, 0);
			Grid.SetColumn(border2, j);
			grid.Children.Add(border2);
		}
		int num = 1;
		for (int k = 1; k < tableLines.Count; k++)
		{
			string text = tableLines[k];
			if (text.Contains("---") || text.Contains("-|-"))
			{
				continue;
			}
			List<string> list2 = ParseCells(text);
			if (list2.Count != 0)
			{
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				SolidColorBrush background = ((num % 2 == 0) ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2D3748")) : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1A202C")));
				for (int l = 0; l < count; l++)
				{
					string text2 = ((l < list2.Count) ? list2[l] : "");
					Border border3 = new Border
					{
						Background = background,
						Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
						BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4A5568")),
						BorderThickness = new Thickness(0.0, 0.0, (l < count - 1) ? 1 : 0, (k < tableLines.Count - 1) ? 1 : 0)
					};
					border3.Child = new TextBox
					{
						Text = text2,
						Foreground = new SolidColorBrush(Colors.White),
						FontSize = 10.0,
						FontFamily = CleanFont,
						IsReadOnly = true,
						BorderThickness = new Thickness(0.0),
						Background = Brushes.Transparent,
						Padding = new Thickness(0.0),
						TextWrapping = TextWrapping.NoWrap,
						IsTabStop = false,
						CaretBrush = Brushes.Transparent
					};
					Grid.SetRow(border3, num);
					Grid.SetColumn(border3, l);
					grid.Children.Add(border3);
				}
				num++;
			}
		}
		border.Child = grid;
		scrollViewer.Content = border;
		return scrollViewer;
		static List<string> ParseCells(string line)
		{
			List<string> list3 = (from p in line.Split('|')
				select p.Trim()).ToList();
			if (list3.Count > 0 && string.IsNullOrEmpty(list3[0]))
			{
				list3.RemoveAt(0);
			}
			if (list3.Count > 0)
			{
				if (string.IsNullOrEmpty(list3[list3.Count - 1]))
				{
					list3.RemoveAt(list3.Count - 1);
				}
			}
			return list3;
		}
	}
}
