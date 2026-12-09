using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;
using PersonalOS.Desktop.Services;
using PersonalOS.Domain.Enums;
using PersonalOS.Infrastructure.Persistence;

namespace PersonalOS.Desktop.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IThemeService _themeService;
    private readonly IBackupService _backupService;
    private readonly ISyncService _syncService;
    private readonly StudyTimerCoordinator _timerCoordinator;

    [ObservableProperty] private string _syncServerUrl = "https://personalos-syncserver-production.up.railway.app";
    [ObservableProperty] private string _syncEmail = string.Empty;
    [ObservableProperty] private string _syncPassword = string.Empty;
    [ObservableProperty] private string _syncAccountSummary = "Not signed in (local offline mode)";
    [ObservableProperty] private bool _isSignedIn;

    public event Action<string>? ProfileDisplayNameChanged;

    [ObservableProperty] private AppThemeMode _themeMode = AppThemeMode.Dark;
    [ObservableProperty] private string _currencySymbol = "৳";
    [ObservableProperty] private string _currencyCode = "BDT";
    [ObservableProperty] private string _userDisplayName = "Scholar";
    [ObservableProperty] private bool _enableNotifications = true;
    [ObservableProperty] private bool _enableAutomaticStudyTracking;
    [ObservableProperty] private int _idleThresholdMinutes = 3;
    [ObservableProperty] private int _pomodoroFocusMinutes = 25;
    [ObservableProperty] private int _pomodoroShortBreakMinutes = 5;
    [ObservableProperty] private int _pomodoroLongBreakMinutes = 15;
    [ObservableProperty] private bool _autoBackupEnabled = true;
    [ObservableProperty] private string _backupDirectory = string.Empty;
    [ObservableProperty] private string _databasePath = AppDataPaths.DatabaseFilePath;
    [ObservableProperty] private string _appVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    public ObservableCollection<BackupFileInfo> Backups { get; } = [];
    public IReadOnlyList<AppThemeMode> ThemeModes { get; } = Enum.GetValues<AppThemeMode>();

    public SettingsViewModel(
        IServiceScopeFactory scopeFactory,
        IThemeService themeService,
        IBackupService backupService,
        ISyncService syncService,
        StudyTimerCoordinator timerCoordinator,
        ILogger<SettingsViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
        _themeService = themeService;
        _backupService = backupService;
        _syncService = syncService;
        _timerCoordinator = timerCoordinator;
        _syncService.StatusChanged += (_, s) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() => ApplySyncStatus(s));
        };
    }

    private void ApplySyncStatus(Application.DTOs.AccountSyncStatusDto s)
    {
        IsSignedIn = s.IsSignedIn;
        if (!string.IsNullOrWhiteSpace(s.ServerUrl)) SyncServerUrl = s.ServerUrl;
        if (!string.IsNullOrWhiteSpace(s.Email)) SyncEmail = s.Email;
        SyncAccountSummary = !s.IsSignedIn
            ? "Not signed in (using local offline database)"
            : $"Signed in as {s.Email} · " +
              (s.IsSyncing ? "Syncing..." : s.IsRealtimeConnected ? "Real-time sync connected" : "Connected (polling/manual)") +
              (s.LastSyncedLocal.HasValue ? $" · Last synced {s.LastSyncedLocal.Value:h:mm:ss tt}" : string.Empty) +
              (!string.IsNullOrWhiteSpace(s.LastError) ? $" · {s.LastError}" : string.Empty);
    }

    public override Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<SettingsService>();
            var snap = await svc.GetSettingsAsync(_backupService.DefaultBackupDirectory);

            ThemeMode = snap.ThemeMode;
            CurrencySymbol = snap.CurrencySymbol;
            CurrencyCode = snap.CurrencyCode;
            UserDisplayName = snap.UserDisplayName;
            EnableNotifications = snap.EnableNotifications;
            EnableAutomaticStudyTracking = snap.EnableAutomaticStudyTracking;
            IdleThresholdMinutes = snap.IdleThresholdMinutes;
            PomodoroFocusMinutes = snap.PomodoroFocusMinutes;
            PomodoroShortBreakMinutes = snap.PomodoroShortBreakMinutes;
            PomodoroLongBreakMinutes = snap.PomodoroLongBreakMinutes;
            AutoBackupEnabled = snap.AutoBackupEnabled;
            BackupDirectory = snap.BackupDirectory;

            var backups = await _backupService.ListBackupsAsync(BackupDirectory);
            Backups.Clear();
            foreach (var b in backups) Backups.Add(b);

            ApplySyncStatus(_syncService.CurrentStatus);
        });
    }

    [RelayCommand]
    private async Task SignInSyncAsync()
    {
        await RunSafeAsync(async () =>
        {
            var status = await _syncService.LoginAsync(SyncServerUrl, SyncEmail, SyncPassword);
            SyncPassword = string.Empty;
            ApplySyncStatus(status);
        }, "Signed in and synced.");
    }

    [RelayCommand]
    private async Task RegisterSyncAsync()
    {
        await RunSafeAsync(async () =>
        {
            var status = await _syncService.RegisterAsync(
                SyncServerUrl,
                SyncEmail,
                SyncPassword,
                string.IsNullOrWhiteSpace(UserDisplayName) ? "Scholar" : UserDisplayName.Trim());
            SyncPassword = string.Empty;
            ApplySyncStatus(status);
        }, "Account created and synced.");
    }

    [RelayCommand]
    private async Task SyncNowAsync()
    {
        await RunSafeAsync(async () =>
        {
            await _syncService.SyncNowAsync();
            ApplySyncStatus(_syncService.CurrentStatus);
        }, "Sync completed.");
    }

    [RelayCommand]
    private async Task SignOutSyncAsync()
    {
        await RunSafeAsync(async () =>
        {
            await _syncService.LogoutAsync();
            ApplySyncStatus(_syncService.CurrentStatus);
        }, "Signed out. Local data preserved.");
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await RunSafeAsync(async () =>
        {
            var snap = new AppSettingsSnapshot(
                ThemeMode,
                string.IsNullOrWhiteSpace(CurrencySymbol) ? "৳" : CurrencySymbol.Trim(),
                string.IsNullOrWhiteSpace(CurrencyCode) ? "BDT" : CurrencyCode.Trim().ToUpperInvariant(),
                string.IsNullOrWhiteSpace(UserDisplayName) ? "Scholar" : UserDisplayName.Trim(),
                EnableNotifications,
                EnableAutomaticStudyTracking,
                IdleThresholdMinutes,
                PomodoroFocusMinutes,
                PomodoroShortBreakMinutes,
                PomodoroLongBreakMinutes,
                AutoBackupEnabled,
                string.IsNullOrWhiteSpace(BackupDirectory) ? _backupService.DefaultBackupDirectory : BackupDirectory.Trim());

            using var scope = _scopeFactory.CreateScope();
            var svc = scope.ServiceProvider.GetRequiredService<SettingsService>();
            await svc.SaveSettingsAsync(snap);

            UserDisplayName = snap.UserDisplayName;
            ProfileDisplayNameChanged?.Invoke(snap.UserDisplayName);
            _themeService.ApplyTheme(ThemeMode);
            _timerCoordinator.PomodoroFocusMinutes = snap.PomodoroFocusMinutes;
            _timerCoordinator.PomodoroShortBreakMinutes = snap.PomodoroShortBreakMinutes;
            _timerCoordinator.PomodoroLongBreakMinutes = snap.PomodoroLongBreakMinutes;
            _timerCoordinator.IdleThresholdMinutes = snap.IdleThresholdMinutes;
            _timerCoordinator.AutoObserveActivity = snap.EnableAutomaticStudyTracking;
        }, "Settings saved and applied.");
    }

    [RelayCommand]
    private void BrowseBackupDirectory()
    {
        var dlg = new OpenFolderDialog { Title = "Select Backup Directory" };
        if (dlg.ShowDialog() == true)
        {
            BackupDirectory = dlg.FolderName;
        }
    }

    [RelayCommand]
    private async Task CreateBackupNowAsync()
    {
        await RunSafeAsync(async () =>
        {
            var info = await _backupService.CreateBackupAsync(BackupDirectory);
            StatusMessage = $"Backup created: {info.FileName}";
        });
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RestoreBackupFromFileAsync()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select PersonalOS Backup File",
            Filter = "SQLite Database (*.db)|*.db",
            InitialDirectory = Directory.Exists(BackupDirectory) ? BackupDirectory : _backupService.DefaultBackupDirectory
        };
        if (dlg.ShowDialog() != true) return;

        var validation = await _backupService.ValidateBackupAsync(dlg.FileName);
        if (!validation.IsValid)
        {
            ErrorMessage = validation.Message;
            return;
        }

        var confirm = MessageBox.Show(
            $"Restore database from '{Path.GetFileName(dlg.FileName)}' ({validation.FileSizeBytes / 1024.0:N1} KB)?\n\nA pre-restore safety backup of your current database will be created automatically before restoring.",
            "Confirm Database Restore",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        await RunSafeAsync(async () =>
        {
            await _backupService.RestoreFromBackupAsync(dlg.FileName);
        }, "Database restored successfully. Please review your modules.");
        await LoadAsync();
    }
}
