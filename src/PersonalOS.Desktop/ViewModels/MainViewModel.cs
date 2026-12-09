using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;
using PersonalOS.Desktop.Services;
using PersonalOS.Domain.Entities.System;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Desktop.ViewModels;

public partial class MainViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IThemeService _themeService;
    private readonly IBackupService _backupService;
    private readonly ISyncService _syncService;

    [ObservableProperty] private BaseViewModel _currentViewModel;
    [ObservableProperty] private AppRoute _activeRoute = AppRoute.Dashboard;
    [ObservableProperty] private bool _isSidebarExpanded = true;
    [ObservableProperty] private bool _isNotificationDrawerOpen;
    [ObservableProperty] private string _globalSearchQuery = string.Empty;
    [ObservableProperty] private string _userDisplayName = "Scholar";
    [ObservableProperty] private string _syncBadgeText = "Offline Mode";
    [ObservableProperty] private bool _isSyncLive;
    [ObservableProperty] private int _unreadNotificationsCount;
    [ObservableProperty] private string _toastMessage = string.Empty;
    [ObservableProperty] private bool _isToastVisible;
    [ObservableProperty] private bool _isDarkTheme = true;

    public StudyTimerCoordinator TimerCoordinator { get; }
    public DashboardViewModel DashboardVm { get; }
    public AcademicViewModel AcademicVm { get; }
    public FinanceViewModel FinanceVm { get; }
    public StudyObserverViewModel StudyObserverVm { get; }
    public PlannerViewModel PlannerVm { get; }
    public ReportsViewModel ReportsVm { get; }
    public SettingsViewModel SettingsVm { get; }

    public ObservableCollection<NotificationLog> Notifications { get; } = [];

    public MainViewModel(
        IServiceScopeFactory scopeFactory,
        IThemeService themeService,
        IBackupService backupService,
        INotificationService notificationService,
        ISyncService syncService,
        StudyTimerCoordinator timerCoordinator,
        DashboardViewModel dashboardVm,
        AcademicViewModel academicVm,
        FinanceViewModel financeVm,
        StudyObserverViewModel studyObserverVm,
        PlannerViewModel plannerVm,
        ReportsViewModel reportsVm,
        SettingsViewModel settingsVm,
        ILogger<MainViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
        _themeService = themeService;
        _backupService = backupService;
        _syncService = syncService;
        TimerCoordinator = timerCoordinator;
        DashboardVm = dashboardVm;
        AcademicVm = academicVm;
        FinanceVm = financeVm;
        StudyObserverVm = studyObserverVm;
        PlannerVm = plannerVm;
        ReportsVm = reportsVm;
        SettingsVm = settingsVm;

        _currentViewModel = DashboardVm;
        DashboardVm.AttachNavigator(r => _ = NavigateAsync(r));
        SettingsVm.ProfileDisplayNameChanged += name => UserDisplayName = name;

        _syncService.StatusChanged += (_, status) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                IsSyncLive = status.IsSignedIn && status.IsRealtimeConnected;
                SyncBadgeText = !status.IsSignedIn
                    ? "Sign In"
                    : status.IsSyncing
                        ? "Syncing..."
                        : status.IsRealtimeConnected
                            ? $"{status.Email} · Live"
                            : $"{status.Email} · Offline";
                if (!string.IsNullOrWhiteSpace(status.DisplayName) &&
                    (string.IsNullOrWhiteSpace(UserDisplayName) ||
                     string.Equals(UserDisplayName, "Scholar", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(UserDisplayName, "Student", StringComparison.OrdinalIgnoreCase)))
                {
                    UserDisplayName = status.DisplayName;
                }
            });
        };

        _syncService.RemoteDataApplied += (_, _) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(async () =>
            {
                using (var scope = _scopeFactory.CreateScope())
                {
                    var settingsSvc = scope.ServiceProvider.GetRequiredService<SettingsService>();
                    var snap = await settingsSvc.GetSettingsAsync(_backupService.DefaultBackupDirectory);
                    UserDisplayName = snap.UserDisplayName;
                }
                await CurrentViewModel.InitializeAsync();
            });
        };

        notificationService.NotificationRaised += (_, msg) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                ToastMessage = msg;
                IsToastVisible = true;
            });
        };
    }

    public async Task StartupAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var settingsService = scope.ServiceProvider.GetRequiredService<SettingsService>();
        var settings = await settingsService.GetSettingsAsync(_backupService.DefaultBackupDirectory);

        _themeService.ApplyTheme(settings.ThemeMode);
        IsDarkTheme = settings.ThemeMode != AppThemeMode.Light;
        UserDisplayName = settings.UserDisplayName;

        TimerCoordinator.PomodoroFocusMinutes = settings.PomodoroFocusMinutes;
        TimerCoordinator.PomodoroShortBreakMinutes = settings.PomodoroShortBreakMinutes;
        TimerCoordinator.PomodoroLongBreakMinutes = settings.PomodoroLongBreakMinutes;
        TimerCoordinator.IdleThresholdMinutes = settings.IdleThresholdMinutes;
        TimerCoordinator.AutoObserveActivity = settings.EnableAutomaticStudyTracking;

        await RefreshNotificationsAsync();
        await NavigateAsync(AppRoute.Dashboard);
        _ = _syncService.InitializeAsync();
    }

    [RelayCommand]
    public async Task NavigateAsync(AppRoute route)
    {
        ActiveRoute = route;
        BaseViewModel target = route switch
        {
            AppRoute.Dashboard => DashboardVm,
            AppRoute.AcademicSemesters or AppRoute.AcademicCourses or AppRoute.AcademicAssignments or AppRoute.AcademicExaminations => AcademicVm,
            AppRoute.FinanceOverview or AppRoute.FinanceTransactions or AppRoute.FinanceBudgets or AppRoute.FinanceSavings => FinanceVm,
            AppRoute.StudyFocusTimer or AppRoute.StudySessions or AppRoute.StudyAnalytics => StudyObserverVm,
            AppRoute.PlannerCalendar or AppRoute.PlannerTasks or AppRoute.PlannerNotes or AppRoute.PlannerHabits => PlannerVm,
            AppRoute.Reports => ReportsVm,
            AppRoute.Settings => SettingsVm,
            _ => DashboardVm
        };

        if (target == AcademicVm) AcademicVm.SetSection(route);
        if (target == FinanceVm) FinanceVm.SetSection(route);
        if (target == StudyObserverVm) StudyObserverVm.SetSection(route);
        if (target == PlannerVm) PlannerVm.SetSection(route);

        CurrentViewModel = target;
        await target.InitializeAsync();
    }

    [RelayCommand]
    private void ToggleSidebar() => IsSidebarExpanded = !IsSidebarExpanded;

    [RelayCommand]
    private async Task ToggleThemeAsync()
    {
        var next = IsDarkTheme ? AppThemeMode.Light : AppThemeMode.Dark;
        _themeService.ApplyTheme(next);
        IsDarkTheme = next == AppThemeMode.Dark;

        using var scope = _scopeFactory.CreateScope();
        var settingsSvc = scope.ServiceProvider.GetRequiredService<SettingsService>();
        var snap = await settingsSvc.GetSettingsAsync(_backupService.DefaultBackupDirectory);
        await settingsSvc.SaveSettingsAsync(snap with { ThemeMode = next });
    }

    [RelayCommand]
    private async Task ToggleNotificationsAsync()
    {
        IsNotificationDrawerOpen = !IsNotificationDrawerOpen;
        if (IsNotificationDrawerOpen)
        {
            await RefreshNotificationsAsync();
        }
    }

    [RelayCommand]
    private async Task MarkNotificationReadAsync(NotificationLog notification)
    {
        using var scope = _scopeFactory.CreateScope();
        var settingsSvc = scope.ServiceProvider.GetRequiredService<SettingsService>();
        await settingsSvc.MarkNotificationReadAsync(notification.Id);
        await RefreshNotificationsAsync();
    }

    [RelayCommand]
    private void DismissToast() => IsToastVisible = false;

    [RelayCommand]
    private async Task ExecuteGlobalSearchAsync()
    {
        if (string.IsNullOrWhiteSpace(GlobalSearchQuery)) return;
        await NavigateAsync(AppRoute.PlannerNotes);
        PlannerVm.NoteSearchQuery = GlobalSearchQuery;
        await PlannerVm.LoadAsync();
    }

    private async Task RefreshNotificationsAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var settingsSvc = scope.ServiceProvider.GetRequiredService<SettingsService>();
        var items = await settingsSvc.GetNotificationsAsync(30);
        Notifications.Clear();
        foreach (var item in items) Notifications.Add(item);
        UnreadNotificationsCount = items.Count(x => !x.IsRead);
    }
}
