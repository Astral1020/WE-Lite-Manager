using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

internal static class Palette
{
    static readonly Dictionary<string, string> light = new Dictionary<string, string>();
    static readonly Dictionary<string, SolidColorBrush> live = new Dictionary<string, SolidColorBrush>();
    static bool isLight;

    static Palette()
    {
        Map("F1F5FA", "10151E 101824");
        Map("FFFFFF", "101722 111824 18202D 19212F 202B3B 1B2737");
        Map("F3F7FB", "1B2636 222E40");
        Map("E5EDF6", "283345 35475F");
        Map("D8E9F2", "2C3D52");
        Map("C9F1EA", "20474F 286E86");
        Map("FDE6E6", "412A34");
        Map("A5283B", "FFABAA FFBCB5");
        Map("864A06", "EEC58C F3C38B FFD08A");
        Map("C5D2E0", "344258 354459 36475C 445970");
        Map("8BA0B7", "415166 576E87");
        Map("516881", "849DB6 9AB0C8 9CAFC7 A8BACF ABC2D9 B4C5DB B9CDDF BECDE0 C0CEE0 C8D2E4 CAD4E4");
        Map("182D44", "DAE5F3 DCE7F5 DEE8F5 E1EBF7 E6EFFB E7F0FA ECF3FB EDF2FB F2F6FF");
        Map("FFFFFF", "0A2830 102530 11232C");
        Map("007368", "57DECB 61D7C5 65DECB 69DCCF 72EAD0 76E4D3 7AE9D9 7BE6D5 7DE6D6 7FE3D1 83E8D7");
        Map("25639B", "8AC8FF");
        Map("6842A5", "BDADFF");
        Map("80C8DD", "328D91");
        Map("F5FFFFFF", "E5101824");
    }

    static void Map(string value, string keys)
    {
        foreach (string key in keys.Split(' '))
            light.Add("#" + key, "#" + value);
    }

    static bool WindowsLight()
    {
        try
        {
            return Convert.ToInt32(Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1)) != 0;
        }
        catch (Exception) { return false; }
    }

    static Color Resolve(string key)
    {
        return (Color)ColorConverter.ConvertFromString(isLight && light.ContainsKey(key) ? light[key] : key);
    }

    // Code-created cards share mutable brushes. Templates use dynamic application resources.
    internal static SolidColorBrush Brush(string key)
    {
        SolidColorBrush brush;
        if (!live.TryGetValue(key, out brush))
            live[key] = brush = new SolidColorBrush(Resolve(key));
        return brush;
    }

    internal static void Apply(string theme, bool initial = false)
    {
        bool next = theme == "light" || (theme == "system" && WindowsLight());
        if (!initial && next == isLight) return;
        isLight = next;
        foreach (var key in light.Keys)
            Application.Current.Resources["Ink" + key.Substring(1)] = new SolidColorBrush(Resolve(key));
        foreach (var pair in live)
            pair.Value.Color = Resolve(pair.Key);
    }
}

internal static class Appearance
{
    internal static readonly string[] Themes = { "dark", "light", "system" };
    internal static string Theme = "dark";
    static string FileName { get { return Path.Combine(Workshop.Data, "appearance.txt"); } }

    internal static void Read(bool test, string[] args)
    {
        if (test)
        {
            Strings.English = args.Contains("--english");
            Theme = args.Contains("--light") ? "light" : args.Contains("--system") ? "system" : "dark";
            return;
        }
        try
        {
            if (!File.Exists(FileName)) return;
            var lines = File.ReadAllLines(FileName);
            Strings.English = lines.FirstOrDefault() == "en";
            if (lines.Length > 1 && Themes.Contains(lines[1])) Theme = lines[1];
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void Save()
    {
        File.WriteAllLines(FileName, new[] { Strings.English ? "en" : "zh", Theme });
    }
}

public partial class App
{
    readonly Dictionary<string, string[]> choiceKeys = new Dictionary<string, string[]>();
    readonly List<Action> captions = new List<Action>();
    bool updatingAppearance;

    string FitChoice()
    {
        int i = Index("FitFilter");
        return i < 0 ? "" : choiceKeys["FitFilter"][i];
    }

    // Capture only the original XAML captions, before any user or Workshop data is bound.
    void CaptureCaptions(DependencyObject node)
    {
        var button = node as System.Windows.Controls.Primitives.ButtonBase;
        var label = node as TextBlock;
        var element = node as FrameworkElement;
        if (button != null && button.Content is string)
        {
            var text = (string)button.Content;
            captions.Add(() => button.Content = Strings.T(text));
        }
        if (label != null && label.Inlines.Count <= 1 && label.Text.Length > 0)
        {
            var text = label.Text;
            captions.Add(() => label.Text = Strings.T(text));
        }
        if (element != null && element.ToolTip is string)
        {
            var text = (string)element.ToolTip;
            captions.Add(() => element.ToolTip = Strings.T(text));
        }
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            CaptureCaptions(child);
    }

    void RefreshCaptions()
    {
        updatingAppearance = settingView = suppressFit = true;
        try
        {
            foreach (var caption in captions) caption();
            foreach (var item in choiceKeys)
            {
                var control = Get<ComboBox>(item.Key);
                int index = control.SelectedIndex;
                control.ItemsSource = Strings.T(String.Join(";", item.Value)).Split(';');
                control.SelectedIndex = index;
            }
            var theme = Get<ComboBox>("Theme");
            theme.ItemsSource = Strings.English ? new[] { "Dark", "Light", "System" } : new[] { "深色", "浅色", "跟随系统" };
            theme.SelectedIndex = Array.IndexOf(Appearance.Themes, Appearance.Theme);
            AccountLabel();
        }
        finally { updatingAppearance = settingView = suppressFit = false; }
    }

    void InitAppearance(bool test)
    {
        string title = win.Title;
        captions.Add(() => win.Title = Strings.T(title));
        CaptureCaptions(win);
        var language = Get<ComboBox>("Language");
        language.ItemsSource = new[] { "简体中文", "English" };
        language.SelectedIndex = Strings.English ? 1 : 0;
        RefreshCaptions();

        Get<ComboBox>("Theme").SelectionChanged += delegate
        {
            if (updatingAppearance || Index("Theme") < 0) return;
            Appearance.Theme = Appearance.Themes[Index("Theme")];
            Palette.Apply(Appearance.Theme);
            if (!test) SaveAppearance();
        };
        language.SelectionChanged += async delegate
        {
            if (updatingAppearance || language.SelectedIndex < 0 || (language.SelectedIndex == 1) == Strings.English) return;
            if (busy || editing)
            {
                language.SelectedIndex = Strings.English ? 1 : 0;
                Status(Strings.T("请先等待当前操作结束。"));
                return;
            }
            CancelScan();
            Strings.English = language.SelectedIndex == 1;
            RefreshCaptions();
            RefreshFolders();
            T("ScreenInfo").Text = screen.Width > 0 ? Caption("目标屏幕  ", "Target  ") + screen : Strings.T("未识别屏幕尺寸");
            UpdateSettingsLabel();
            if (!test) SaveAppearance();
            if (!preferencesOpen) await Load(1);
        };
    }

    static void SaveAppearance()
    {
        try { Appearance.Save(); }
        catch (Exception e) { ShowError(e); }
    }
}
