using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace AutoMake.App.Services;

/// <summary>
/// Service for managing application theme switching dynamically
/// </summary>
public class ThemeService
{
    private static readonly Lazy<ThemeService> Instance = new(() => new ThemeService());
    public static ThemeService Current => Instance.Value;

    public enum ThemeType
    {
        Light,
        Dark
    }

    private ThemeType _currentTheme = ThemeType.Dark;
    private string _currentPrimaryColor = "Blue";
    private string _currentSecondaryColor = "LightBlue";

    private static readonly IReadOnlyDictionary<string, Color> Colors =
        new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            ["Red"] = Color.FromRgb(244, 67, 54),
            ["Pink"] = Color.FromRgb(233, 30, 99),
            ["Purple"] = Color.FromRgb(156, 39, 176),
            ["DeepPurple"] = Color.FromRgb(103, 58, 183),
            ["Indigo"] = Color.FromRgb(63, 81, 181),
            ["Blue"] = Color.FromRgb(33, 150, 243),
            ["LightBlue"] = Color.FromRgb(3, 169, 244),
            ["Cyan"] = Color.FromRgb(0, 188, 212),
            ["Teal"] = Color.FromRgb(0, 150, 136),
            ["Green"] = Color.FromRgb(76, 175, 80),
            ["LightGreen"] = Color.FromRgb(139, 195, 74),
            ["Lime"] = Color.FromRgb(205, 220, 57),
            ["Yellow"] = Color.FromRgb(255, 235, 59),
            ["Amber"] = Color.FromRgb(255, 193, 7),
            ["Orange"] = Color.FromRgb(255, 152, 0),
            ["DeepOrange"] = Color.FromRgb(255, 87, 34),
            ["Brown"] = Color.FromRgb(121, 85, 72),
            ["Grey"] = Color.FromRgb(158, 158, 158),
            ["BlueGrey"] = Color.FromRgb(96, 125, 139)
        };

    public ThemeType CurrentTheme
    {
        get => _currentTheme;
        private set => _currentTheme = value;
    }

    public string CurrentPrimaryColor
    {
        get => _currentPrimaryColor;
        private set => _currentPrimaryColor = value;
    }

    public string CurrentSecondaryColor
    {
        get => _currentSecondaryColor;
        private set => _currentSecondaryColor = value;
    }

    /// <summary>
    /// Apply theme settings to the application
    /// </summary>
    public void ApplyTheme(ThemeType theme, string primaryColor = "Blue", string secondaryColor = "LightBlue")
    {
        try
        {
            var paletteHelper = new PaletteHelper();
            var materialTheme = paletteHelper.GetTheme();

            // Set base theme (Light/Dark)
            materialTheme.SetBaseTheme(theme == ThemeType.Dark ? BaseTheme.Dark : BaseTheme.Light);

            // Try to parse and apply primary color
            if (Colors.TryGetValue(primaryColor, out var primary))
            {
                materialTheme.SetPrimaryColor(primary);
            }

            // Try to parse and apply secondary color
            if (Colors.TryGetValue(secondaryColor, out var secondary))
            {
                materialTheme.SetSecondaryColor(secondary);
            }

            // Apply the theme
            paletteHelper.SetTheme(materialTheme);

            CurrentTheme = theme;
            CurrentPrimaryColor = primaryColor;
            CurrentSecondaryColor = secondaryColor;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error applying theme: {ex.Message}");
        }
    }

    /// <summary>
    /// Get available color options
    /// </summary>
    public static List<string> GetAvailableColors()
    {
        return new List<string>(Colors.Keys);
    }
}
