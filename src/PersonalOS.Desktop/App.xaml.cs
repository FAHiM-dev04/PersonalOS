using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PersonalOS.Application;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Desktop.Services;
using PersonalOS.Desktop.ViewModels;
using PersonalOS.Infrastructure;
using PersonalOS.Infrastructure.Persistence;
using Serilog;

namespace PersonalOS.Desktop;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Infrastructure.DependencyInjection.ConfigureLogging();

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled UI dispatcher exception.");
            MessageBox.Show(
                $"An unexpected error occurred:\n{args.Exception.Message}",
                "PersonalOS",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        try
        {
            _host = Host.CreateDefaultBuilder(e.Args)
                .UseSerilog()
                .ConfigureServices((_, services) =>
                {
                    services.AddApplicationServices();
                    services.AddInfrastructureServices();

                    services.AddSingleton<IThemeService, ThemeService>();
                    services.AddSingleton<StudyTimerCoordinator>();
                    services.AddHostedService<BackgroundMonitorService>();

                    services.AddSingleton<DashboardViewModel>();
                    services.AddSingleton<AcademicViewModel>();
                    services.AddSingleton<FinanceViewModel>();
                    services.AddSingleton<StudyObserverViewModel>();
                    services.AddSingleton<PlannerViewModel>();
                    services.AddSingleton<ReportsViewModel>();
                    services.AddSingleton<SettingsViewModel>();
                    services.AddSingleton<MainViewModel>();
                    services.AddSingleton<MainWindow>();
                })
                .Build();

            using (var scope = _host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await DatabaseInitializer.InitializeAsync(db);
            }

            await _host.StartAsync();

            var mainVm = _host.Services.GetRequiredService<MainViewModel>();
            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            mainWindow.DataContext = mainVm;
            mainWindow.Show();

            await mainVm.StartupAsync();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "PersonalOS failed during startup.");
            MessageBox.Show($"PersonalOS failed to start:\n{ex.Message}", "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            var timer = _host.Services.GetService<StudyTimerCoordinator>();
            if (timer is { IsRunning: true })
            {
                await timer.StopAsync(flagForReview: false);
            }

            await _host.StopAsync(TimeSpan.FromSeconds(3));
            _host.Dispose();
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
