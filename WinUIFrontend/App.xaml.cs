using Microsoft.UI.Xaml;

namespace RA2CC4.WinUI;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        var webViewData = Path.Combine(RA2CC4.Core.CurveBackend.ConfigDirectory, "RA2CC4.exe.WebView2");
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", webViewData);
        var extraction = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RA2CC4", "SingleFile");
        Directory.CreateDirectory(extraction);
        Environment.SetEnvironmentVariable("DOTNET_BUNDLE_EXTRACT_BASE_DIR", extraction);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
