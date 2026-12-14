using System;
using System.Reflection;
using System.Windows;
using System.Windows.Input;

namespace AutoMake.App.Views;

public partial class AboutWindow : Window
{
    public string VersionText { get; }

    public AboutWindow()
    {
        VersionText = $"Version {GetVersion()}";
        InitializeComponent();
        DataContext = this;
    }

    private static string GetVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version?.ToString(3)
            ?? "Unknown";
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
