using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Desktop.ViewModels;

public partial class DashboardViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;
    private Action<AppRoute>? _navigate;

    [ObservableProperty] private string _greetingTitle = "Good day";
    [ObservableProperty] private string _currentDateTimeText = string.Empty;
    [ObservableProperty] private string _currencySymbol = "৳";
    [ObservableProperty] private int _notesCount;
    [ObservableProperty] private int _pendingAlertsCount;
    [ObservableProperty] private int _habitSuccessRatePercent;
    [ObservableProperty] private int _todayCompletedCount;
    [ObservableProperty] private int _todayTotalCount;
    [ObservableProperty] private int _tomorrowCompletedCount;
    [ObservableProperty] private int _tomorrowTotalCount;
    [ObservableProperty] private int _todayStudyMinutes;
    [ObservableProperty] private int _weeklyStudyMinutes;
    [ObservableProperty] private int _weeklyStudyGoalMinutes = 840;
    [ObservableProperty] private decimal _monthlyIncome;
    [ObservableProperty] private decimal _monthlyExpenses;
    [ObservableProperty] private decimal _currentBalance;
    [ObservableProperty] private int _overdueAssignmentsCount;

    [ObservableProperty] private string _selectedFilter = "All";
    [ObservableProperty] private DateOnly _selectedDate = DateOnly.FromDateTime(DateTime.Now);
    [ObservableProperty] private bool _isQuickAddTaskOpen;
    [ObservableProperty] private string _quickTaskTitle = string.Empty;
    [ObservableProperty] private string _quickTaskCategory = "Academic";
    [ObservableProperty] private string _quickTaskTime = "09:00";
    [ObservableProperty] private DateTime _quickTaskDate = DateTime.Today;

    public ObservableCollection<string> FilterCategories { get; } = ["All", "Academic", "Work", "Health", "Personal"];
    public ObservableCollection<DailyBarItemDto> WeeklyHabitBars { get; } = [];
    public ObservableCollection<DailyBarItemDto> WeeklyStudyBars { get; } = [];
    public ObservableCollection<DashboardTaskItemDto> TodayTasks { get; } = [];
    public ObservableCollection<DashboardTaskItemDto> TomorrowTasks { get; } = [];
    public ObservableCollection<DashboardDeadlineItemDto> UpcomingDeadlines { get; } = [];
    public ObservableCollection<DashboardCourseProgressDto> CourseProgress { get; } = [];
    public ObservableCollection<DashboardExamItemDto> UpcomingExaminations { get; } = [];
    public ObservableCollection<CalendarDayChipDto> CalendarWeekDays { get; } = [];
    public ObservableCollection<TimelineBlockDto> MorningTimeline { get; } = [];
    public ObservableCollection<TimelineBlockDto> NoonTimeline { get; } = [];
    public ObservableCollection<TimelineBlockDto> EveningTimeline { get; } = [];

    public bool HasAnyTimelineItems => MorningTimeline.Count + NoonTimeline.Count + EveningTimeline.Count > 0;

    public DashboardViewModel(IServiceScopeFactory scopeFactory, ILogger<DashboardViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
    }

    public void AttachNavigator(Action<AppRoute> navigate) => _navigate = navigate;

    public override Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<DashboardService>();
            var summary = await service.GetDashboardSummaryAsync(SelectedDate, SelectedFilter);

            GreetingTitle = summary.Greeting;
            CurrentDateTimeText = summary.CurrentLocalTime.ToString("dddd, MMM dd · h:mm tt");
            CurrencySymbol = summary.CurrencySymbol;
            NotesCount = summary.NotesCount;
            PendingAlertsCount = summary.PendingAlertsCount;
            HabitSuccessRatePercent = summary.HabitSuccessRatePercent;
            TodayCompletedCount = summary.TodayCompletedTasks;
            TodayTotalCount = summary.TodayTotalTasks;
            TomorrowCompletedCount = summary.TomorrowCompletedTasks;
            TomorrowTotalCount = summary.TomorrowTotalTasks;
            TodayStudyMinutes = summary.TodayStudyMinutes;
            WeeklyStudyMinutes = summary.WeeklyStudyMinutes;
            WeeklyStudyGoalMinutes = summary.WeeklyStudyGoalMinutes;
            MonthlyIncome = summary.MonthlyIncome;
            MonthlyExpenses = summary.MonthlyExpenses;
            CurrentBalance = summary.CurrentBalance;
            OverdueAssignmentsCount = summary.OverdueAssignmentsCount;

            ReplaceCollection(WeeklyHabitBars, summary.WeeklyHabitBars);
            ReplaceCollection(WeeklyStudyBars, summary.WeeklyStudyBars);
            ReplaceCollection(TodayTasks, summary.TodayTasks);
            ReplaceCollection(TomorrowTasks, summary.TomorrowTasks);
            ReplaceCollection(UpcomingDeadlines, summary.UpcomingDeadlines);
            ReplaceCollection(CourseProgress, summary.CourseProgress);
            ReplaceCollection(UpcomingExaminations, summary.UpcomingExaminations);
            ReplaceCollection(CalendarWeekDays, summary.CalendarWeekDays);

            ReplaceCollection(MorningTimeline, summary.SelectedDayTimeline.Where(x => x.PeriodOfDay == "Morning"));
            ReplaceCollection(NoonTimeline, summary.SelectedDayTimeline.Where(x => x.PeriodOfDay == "Noon"));
            ReplaceCollection(EveningTimeline, summary.SelectedDayTimeline.Where(x => x.PeriodOfDay == "Evening"));
            OnPropertyChanged(nameof(HasAnyTimelineItems));
        });
    }

    [RelayCommand]
    private async Task SelectFilterAsync(string filter)
    {
        SelectedFilter = filter;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SelectCalendarDayAsync(CalendarDayChipDto day)
    {
        SelectedDate = day.Date;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleTaskAsync(DashboardTaskItemDto task)
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.ToggleTaskCompletionAsync(task.Id);
        });
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenQuickAddTask(string? dayHint)
    {
        QuickTaskTitle = string.Empty;
        QuickTaskDate = string.Equals(dayHint, "Tomorrow", StringComparison.OrdinalIgnoreCase)
            ? DateTime.Today.AddDays(1)
            : SelectedDate.ToDateTime(TimeOnly.MinValue);
        IsQuickAddTaskOpen = true;
    }

    [RelayCommand]
    private void CloseQuickAddTask() => IsQuickAddTaskOpen = false;

    [RelayCommand]
    private async Task SaveQuickTaskAsync()
    {
        if (string.IsNullOrWhiteSpace(QuickTaskTitle))
        {
            ErrorMessage = "Please enter a task title.";
            return;
        }

        await RunSafeAsync(async () =>
        {
            TimeOnly? parsedTime = TimeOnly.TryParse(QuickTaskTime, out var t) ? t : null;
            using var scope = _scopeFactory.CreateScope();
            var planner = scope.ServiceProvider.GetRequiredService<PlannerService>();
            await planner.SaveTaskAsync(new SavePlannerTaskRequest(
                null,
                QuickTaskTitle,
                null,
                QuickTaskCategory,
                DateOnly.FromDateTime(QuickTaskDate),
                parsedTime,
                null,
                PriorityLevel.Medium,
                TaskRecurrence.None,
                null,
                null,
                QuickTaskCategory switch
                {
                    "Academic" => "#A8C7FA",
                    "Health" => "#97D8C8",
                    _ => "#E6927E"
                }));
            IsQuickAddTaskOpen = false;
        }, "Task added.");

        await LoadAsync();
    }

    [RelayCommand]
    private void NavigateTo(AppRoute route) => _navigate?.Invoke(route);

    private static void ReplaceCollection<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source) target.Add(item);
    }
}
