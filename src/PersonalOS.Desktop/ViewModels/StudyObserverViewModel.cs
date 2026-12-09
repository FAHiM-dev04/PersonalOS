using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.DTOs;
using PersonalOS.Application.Services;
using PersonalOS.Desktop.Services;
using PersonalOS.Domain.Enums;
using SkiaSharp;

namespace PersonalOS.Desktop.ViewModels;

public partial class StudyObserverViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;

    [ObservableProperty] private int _selectedTabIndex; // 0=Focus Timer, 1=Sessions, 2=Analytics
    [ObservableProperty] private CourseSummaryDto? _selectedCourse;
    [ObservableProperty] private AssignmentDto? _selectedAssignment;
    [ObservableProperty] private StudySessionMode _selectedMode = StudySessionMode.Pomodoro;
    [ObservableProperty] private string _sessionNotes = string.Empty;

    // Analytics metrics
    [ObservableProperty] private int _todayMinutes;
    [ObservableProperty] private int _weeklyMinutes;
    [ObservableProperty] private int _monthlyMinutes;
    [ObservableProperty] private int _completedSessionsCount;
    [ObservableProperty] private double _averageSessionMinutes;
    [ObservableProperty] private int _currentStreakDays;
    [ObservableProperty] private int _dailyGoalMinutes = 120;
    [ObservableProperty] private int _weeklyGoalMinutes = 840;
    [ObservableProperty] private decimal _dailyGoalPercent;
    [ObservableProperty] private decimal _weeklyGoalPercent;

    [ObservableProperty] private ISeries[] _weeklyStudySeries = [];
    [ObservableProperty] private Axis[] _weeklyStudyXAxes = [];

    // Review modal
    [ObservableProperty] private bool _isReviewModalOpen;
    [ObservableProperty] private Guid _reviewSessionId;
    [ObservableProperty] private int _reviewAdjustedMinutes;
    [ObservableProperty] private Guid? _reviewCourseId;
    [ObservableProperty] private string _reviewNotes = string.Empty;

    // Goal modal
    [ObservableProperty] private bool _isGoalModalOpen;
    [ObservableProperty] private string _goalTitle = "Daily & Weekly Focus Target";
    [ObservableProperty] private int _goalDailyMinutes = 120;
    [ObservableProperty] private int _goalWeeklyMinutes = 840;

    public StudyTimerCoordinator Timer { get; }
    public ObservableCollection<CourseSummaryDto> Courses { get; } = [];
    public ObservableCollection<AssignmentDto> Assignments { get; } = [];
    public ObservableCollection<StudySessionDto> Sessions { get; } = [];
    public ObservableCollection<CourseStudyBreakdownDto> CourseBreakdown { get; } = [];
    public IReadOnlyList<StudySessionMode> SessionModes { get; } = Enum.GetValues<StudySessionMode>();

    public StudyObserverViewModel(
        IServiceScopeFactory scopeFactory,
        StudyTimerCoordinator timer,
        ILogger<StudyObserverViewModel> logger)
        : base(logger)
    {
        _scopeFactory = scopeFactory;
        Timer = timer;
        Timer.SessionStateChanged += async (_, _) => await LoadAsync();
    }

    public void SetSection(AppRoute route)
    {
        SelectedTabIndex = route switch
        {
            AppRoute.StudyFocusTimer => 0,
            AppRoute.StudySessions => 1,
            AppRoute.StudyAnalytics => 2,
            _ => 0
        };
    }

    public override Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var academic = scope.ServiceProvider.GetRequiredService<AcademicService>();
            var study = scope.ServiceProvider.GetRequiredService<StudyService>();

            var courses = await academic.GetCoursesAsync(includeArchived: false);
            Courses.Clear();
            foreach (var c in courses) Courses.Add(c);

            var assignments = await academic.GetAssignmentsAsync(includeArchived: false);
            Assignments.Clear();
            foreach (var a in assignments.Where(x => x.EffectiveStatus is not (AssignmentStatus.Completed or AssignmentStatus.Submitted)))
                Assignments.Add(a);

            var sessions = await study.GetSessionsAsync();
            Sessions.Clear();
            foreach (var s in sessions) Sessions.Add(s);

            var analytics = await study.GetAnalyticsAsync();
            TodayMinutes = analytics.TodayMinutes;
            WeeklyMinutes = analytics.WeeklyMinutes;
            MonthlyMinutes = analytics.MonthlyMinutes;
            CompletedSessionsCount = analytics.CompletedFocusSessions;
            AverageSessionMinutes = analytics.AverageSessionMinutes;
            CurrentStreakDays = analytics.CurrentStreakDays;
            DailyGoalMinutes = analytics.DailyGoalMinutes;
            WeeklyGoalMinutes = analytics.WeeklyGoalMinutes;
            DailyGoalPercent = analytics.DailyGoalPercent;
            WeeklyGoalPercent = analytics.WeeklyGoalPercent;

            CourseBreakdown.Clear();
            foreach (var b in analytics.CourseBreakdown) CourseBreakdown.Add(b);

            WeeklyStudySeries =
            [
                new ColumnSeries<int>
                {
                    Name = "Minutes",
                    Values = analytics.DailyBars.Select(b => b.Value).ToArray(),
                    Fill = new SolidColorPaint(SKColor.Parse("#97D8C8")),
                    Rx = 8,
                    Ry = 8
                }
            ];

            WeeklyStudyXAxes =
            [
                new Axis
                {
                    Labels = analytics.DailyBars.Select(b => b.ShortLabel).ToArray(),
                    LabelsPaint = new SolidColorPaint(SKColor.Parse("#949AA6"))
                }
            ];
        });
    }

    [RelayCommand]
    private async Task StartSessionAsync()
    {
        var label = SelectedCourse is null ? "General Study" : $"{SelectedCourse.Code} · {SelectedCourse.Name}";
        await Timer.StartAsync(SelectedCourse?.Id, SelectedAssignment?.Id, label, SelectedMode, SessionNotes);
    }

    [RelayCommand]
    private void PauseOrResume()
    {
        if (Timer.IsPaused) Timer.Resume();
        else Timer.Pause();
    }

    [RelayCommand]
    private async Task StopSessionAsync() => await Timer.StopAsync(flagForReview: false);

    [RelayCommand]
    private void OpenReviewSession(StudySessionDto session)
    {
        ReviewSessionId = session.Id;
        ReviewAdjustedMinutes = Math.Max(1, session.ActiveSeconds / 60);
        ReviewCourseId = session.CourseId;
        ReviewNotes = session.Notes ?? string.Empty;
        IsReviewModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveReviewedSessionAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var study = scope.ServiceProvider.GetRequiredService<StudyService>();
            await study.ReviewAndAdjustSessionAsync(ReviewSessionId, ReviewAdjustedMinutes, ReviewCourseId, ReviewNotes, discard: false);
            IsReviewModalOpen = false;
        }, "Study session updated.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DiscardReviewedSessionAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var study = scope.ServiceProvider.GetRequiredService<StudyService>();
            await study.ReviewAndAdjustSessionAsync(ReviewSessionId, 0, null, null, discard: true);
            IsReviewModalOpen = false;
        }, "Session discarded.");
        await LoadAsync();
    }

    [RelayCommand]
    private void OpenGoalEditor()
    {
        GoalDailyMinutes = DailyGoalMinutes;
        GoalWeeklyMinutes = WeeklyGoalMinutes;
        IsGoalModalOpen = true;
    }

    [RelayCommand]
    private async Task SaveStudyGoalAsync()
    {
        await RunSafeAsync(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var study = scope.ServiceProvider.GetRequiredService<StudyService>();
            await study.SaveGoalAsync(null, GoalTitle, null, GoalDailyMinutes, GoalWeeklyMinutes);
            IsGoalModalOpen = false;
        }, "Study goal updated.");
        await LoadAsync();
    }

    [RelayCommand]
    private void CloseModals()
    {
        IsReviewModalOpen = false;
        IsGoalModalOpen = false;
    }
}
