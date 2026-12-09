using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;

namespace PersonalOS.Desktop.Services;

public sealed class BackgroundMonitorService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBackupService _backupService;
    private readonly ILogger<BackgroundMonitorService> _logger;
    private DateOnly _lastAutoBackupDate = DateOnly.MinValue;

    public BackgroundMonitorService(
        IServiceScopeFactory scopeFactory,
        IBackupService backupService,
        ILogger<BackgroundMonitorService> logger)
    {
        _scopeFactory = scopeFactory;
        _backupService = backupService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
                await notifications.EvaluateAndDispatchAsync(stoppingToken);

                var settingsService = scope.ServiceProvider.GetRequiredService<SettingsService>();
                var settings = await settingsService.GetSettingsAsync(_backupService.DefaultBackupDirectory, stoppingToken);

                var today = DateOnly.FromDateTime(DateTime.Now);
                if (settings.AutoBackupEnabled && _lastAutoBackupDate != today)
                {
                    var existing = await _backupService.ListBackupsAsync(settings.BackupDirectory, stoppingToken);
                    var alreadyBackedUpToday = existing.Any(b => DateOnly.FromDateTime(b.CreatedAtLocal) == today);
                    if (!alreadyBackedUpToday)
                    {
                        await _backupService.CreateBackupAsync(settings.BackupDirectory, stoppingToken);
                    }

                    _lastAutoBackupDate = today;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Background monitor cycle encountered an error.");
            }

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
