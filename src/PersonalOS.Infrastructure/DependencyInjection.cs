using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PersonalOS.Application.Abstractions.Persistence;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Infrastructure.Persistence;
using PersonalOS.Infrastructure.Persistence.Repositories;
using PersonalOS.Infrastructure.Services;
using Serilog;

namespace PersonalOS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, string? customDatabasePath = null)
    {
        AppDataPaths.EnsureCreated();
        var dbPath = customDatabasePath ?? AppDataPaths.DatabaseFilePath;

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAcademicRepository, AcademicRepository>();
        services.AddScoped<IFinanceRepository, FinanceRepository>();
        services.AddScoped<IStudyRepository, StudyRepository>();
        services.AddScoped<IPlannerRepository, PlannerRepository>();
        services.AddScoped<ISystemRepository, SystemRepository>();

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IBackupService, SqliteBackupService>();
        services.AddSingleton<IActivityObserverService, ActivityObserverService>();
        services.AddSingleton<IFileStorageService, FileStorageService>();
        services.AddSingleton<CloudSyncService>();
        services.AddSingleton<ISyncService>(sp => sp.GetRequiredService<CloudSyncService>());
        services.AddSingleton<ILocalChangeNotifier>(sp => sp.GetRequiredService<CloudSyncService>());
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IReportExportService, ReportExportService>();

        return services;
    }

    public static void ConfigureLogging()
    {
        AppDataPaths.EnsureCreated();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Debug()
            .WriteTo.File(
                Path.Combine(AppDataPaths.LogsDirectory, "personalos-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();
    }
}
