using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    string loginName = "";
    bool rememberName;
    static string LoginFile
    {
        get
        {
            return Path.Combine(Workshop.Data, "steam-login.txt");
        }
    }

    static bool ValidName(string name)
    {
        return Regex.IsMatch(name, @"\A[a-zA-Z0-9_]{2,64}\z") && !String.Equals(name, "anonymous", StringComparison.OrdinalIgnoreCase);
    }

    void ReadName()
    {
        loginName = "";
        rememberName = false;
        try
        {
            if (File.Exists(LoginFile))
            {
                string name = File.ReadAllText(LoginFile).Trim();
                if (ValidName(name))
                {
                    loginName = name;
                    rememberName = true;
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        AccountLabel();
    }

    void AccountLabel()
    {
        B("Account").Content = loginName == "" ? Strings.T("设置 Steam 登录名") : "Steam  ·  " + loginName.Substring(0, 1) + Strings.T("***   更改");
    }

    void SaveName(string name, bool remember)
    {
        if (name != "" && !ValidName(name))
            throw new ArgumentException(Strings.T("请输入 2–64 位字母、数字或下划线组成的 Steam 登录名。"));
        if (remember && name != "")
        {
            Directory.CreateDirectory(Workshop.Data);
            File.WriteAllText(LoginFile, name);
        }
        else if (File.Exists(LoginFile))
            File.Delete(LoginFile);
        loginName = name;
        rememberName = remember && name != "";
        AccountLabel();
    }

    Window BuildLoginDialog(bool download)
    {
        var dialog = new Window
        {
            Title = Strings.T("WE Lite  ·  Steam 登录名"),
            Width = Math.Min(430, SystemParameters.WorkArea.Width),
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            Background = ColorOf("#18202D"),
            Foreground = ColorOf("#EDF2FB"),
            FontFamily = win.FontFamily,
            FontSize = 13,
            UseLayoutRounding = true
        };
        if (win.IsVisible)
            dialog.Owner = win;
        foreach (Type type in new[]
        {
            typeof(Button),
            typeof(TextBox),
            typeof(CheckBox)
        }

        )
            dialog.Resources[type] = win.Resources[type];
        var panel = new StackPanel
        {
            Margin = new Thickness(22)
        };
        dialog.Content = panel;
        panel.Children.Add(new TextBlock { Text = download ? Strings.T("下载前请设置 Steam 登录名") : Strings.T("设置 Steam 登录名"), TextWrapping = TextWrapping.Wrap, FontSize = 18, FontWeight = FontWeights.Bold });
        panel.Children.Add(new TextBlock { Text = Strings.T("请使用已购买 Wallpaper Engine 的账号登录名。密码和验证码只在 SteamCMD 窗口输入。"), TextWrapping = TextWrapping.Wrap, Foreground = ColorOf("#B9CDDF"), Margin = new Thickness(0, 10, 0, 14) });
        var input = new TextBox
        {
            Name = "LoginName",
            Text = loginName,
            MaxLength = 64
        };
        panel.Children.Add(input);
        var remember = new CheckBox
        {
            Name = "Remember",
            Content = Strings.T("在这台电脑上记住登录名"),
            IsChecked = rememberName,
            Margin = new Thickness(0, 13, 0, 4)
        };
        panel.Children.Add(remember);
        var hint = new TextBlock
        {
            Text = Strings.T("不勾选时仅本次运行有效。"),
            Foreground = ColorOf("#9CAFC7"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 0, 16)
        };
        panel.Children.Add(hint);
        var row = new DockPanel
        {
            LastChildFill = false
        };
        panel.Children.Add(row);
        var clear = new Button
        {
            Name = "Forget",
            Content = Strings.T("清除"),
            Visibility = loginName == "" ? Visibility.Collapsed : Visibility.Visible
        };
        var submit = new Button
        {
            Name = "Submit",
            Content = download ? Strings.T("确定并继续") : Strings.T("确定"),
            IsDefault = true,
            Background = ColorOf("#65DECB"),
            Foreground = ColorOf("#102530")
        };
        var cancel = new Button
        {
            Content = Strings.T("取消"),
            IsCancel = true
        };
        DockPanel.SetDock(submit, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        row.Children.Add(clear);
        row.Children.Add(submit);
        row.Children.Add(cancel);
        Action<bool> commit = forget =>
        {
            string value = forget ? "" : input.Text.Trim();
            try
            {
                if (!forget && !ValidName(value))
                    throw new ArgumentException(Strings.T("请输入 Steam 登录名，可使用 2–64 位字母、数字或下划线。"));
                SaveName(value, !forget && remember.IsChecked == true);
                dialog.DialogResult = !forget;
            }
            catch (Exception ex)
            {
                hint.Text = ex.Message;
                hint.Foreground = ColorOf("#FFABAA");
                input.Focus();
            }
        };
        submit.Click += delegate
        {
            commit(false);
        };
        clear.Click += delegate
        {
            commit(true);
        };
        dialog.ContentRendered += delegate
        {
            input.Focus();
            input.SelectAll();
        };
        return dialog;
    }
}
