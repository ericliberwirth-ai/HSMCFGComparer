using Avalonia;

namespace HSMCFGComparer;

/// <summary>
/// Entry point of the application. Sets the working directory and starts Avalonia.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // CfgCompLib reads CfgCompLibConfig.json and validation/ relative to the working
        // directory, so the app always runs with its output directory as working directory.
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Avalonia configuration (also used by the XAML previewer).</summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
