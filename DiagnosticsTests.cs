using System;
using System.Linq;
using System.Windows.Controls;

public partial class App
{
    void CheckDiagnostics()
    {
        var proxy = Get<TextBox>("Proxy");
        var previous = proxy.Text;
        string root = Workshop.Root, name = loginName;
        try
        {
            loginName = "private-sample";
            proxy.Text = "http://private-sample.invalid";
            Workshop.Root = @"\\private-sample\share";
            string report = DiagnosticText();
            var lines = report.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            if (lines.Length != 17 || lines.Any(s => !System.Text.RegularExpressions.Regex.IsMatch(s, @"\A[A-Za-z0-9-]+=[a-zA-Z0-9.%-]+\z")) ||
                report.Contains("private-sample") || !lines.Contains("WorkshopProxy=custom") || !lines.Contains("Library=unknown"))
                throw new Exception("Diagnostic fields or privacy guard");
            CaptureWindow(DiagnosticWindow(report, true), "diagnostics");
        }
        finally
        {
            Workshop.Root = root;
            proxy.Text = previous;
            loginName = name;
        }
    }
}
