using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HSMCFGComparer.Services;
using HSMCFGComparer.ViewModels;
using HSMCFGComparer.Views;

namespace HSMCFGComparer;

/// <summary>
/// Avalonia application class. Wires up views, view models and services (manual constructor injection).
/// </summary>
public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow();

            // Manual constructor injection (SPEC 4)
            var fileService = new FileService();
            var drawioSerializer = new DrawioSerializer();
            var dialogService = new DialogService(mainWindow);

            var comparisonService = new ComparisonService(new GraphBuilder());
            var settingsService = new SettingsService();

            // Apply the saved comparison parameters to CfgCompLib (SPEC 6.4).
            try
            {
                settingsService.Apply(settingsService.Load());
            }
            catch (Exception)
            {
                // CfgCompLibConfig.json missing or invalid: the error is shown when comparing.
            }

            mainWindow.DataContext = new MainWindowViewModel(
                fileService, drawioSerializer, dialogService, comparisonService, settingsService);
            desktop.MainWindow = mainWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
