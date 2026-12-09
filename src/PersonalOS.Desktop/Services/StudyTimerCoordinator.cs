using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Application.Services;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Desktop.Services;

public partial class StudyTimerCoordinator : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IActivityObserverService _observer;
    private readonly ILogger<StudyTimerCoordinator> _logger;
    private readonly DispatcherTimer _timer;
    private int _ticksSincePersist;

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private bool _isIdleDetected;
    [ObservableProperty] private bool _isBreakPhase;
    [ObservableProperty] private Guid? _activeSessionId;
    [ObservableProperty] private Guid? _selectedCourseId;
    [ObservableProperty] private Guid? _selectedAssignmentId;
    [ObservableProperty] private string _courseLabel = "General Study";
    [ObservableProperty] private StudySessionMode _mode = StudySessionMode.Pomodoro;
    [ObservableProperty] private int _activeSeconds;
    [ObservableProperty] private int _idleSeconds;
    [ObservableProperty] private int _pausedSeconds;
    [ObservableProperty] private int _pomodoroFocusMinutes = 25;
    [ObservableProperty] private int _pomodoroShortBreakMinutes = 5;
    [ObservableProperty] private int _pomodoroLongBreakMinutes = 15;
    [ObservableProperty] private int _phaseRemainingSeconds = 25 * 60;
    [ObservableProperty] private int _completedPomodoroCycles;
    [ObservableProperty] private int _idleThresholdMinutes = 3;
    [ObservableProperty] private bool _autoObserveActivity;
    [ObservableProperty] private string? _observedAppName;
    [ObservableProperty] private string _notes = string.Empty;

    public string FormattedTimer =>
        Mode == StudySessionMode.Pomodoro
            ? TimeSpan.FromSeconds(Math.Max(0, PhaseRemainingSeconds)).ToString(@"mm\:ss")
            : TimeSpan.FromSeconds(Math.Max(0, ActiveSeconds)).ToString(@"hh\:mm\:ss");

    public string TopBarStatusText =>
        !IsRunning
            ? "Focus Idle"
            : IsPaused
                ? $"Paused · {FormattedTimer}"
                : IsBreakPhase
                    ? $"Break · {FormattedTimer}"
                    : $"{CourseLabel} · {FormattedTimer}";

    public event EventHandler? SessionStateChanged;

    public StudyTimerCoordinator(
        IServiceScopeFactory scopeFactory,
        IActivityObserverService observer,
        ILogger<StudyTimerCoordinator> logger)
    {
        _scopeFactory = scopeFactory;
        _observer = observer;
        _logger = logger;

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += OnTick;
    }

    partial void OnActiveSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(FormattedTimer));
        OnPropertyChanged(nameof(TopBarStatusText));
    }

    partial void OnPhaseRemainingSecondsChanged(int value)
    {
        OnPropertyChanged(nameof(FormattedTimer));
        OnPropertyChanged(nameof(TopBarStatusText));
    }

    partial void OnIsRunningChanged(bool value) => OnPropertyChanged(nameof(TopBarStatusText));
    partial void OnIsPausedChanged(bool value) => OnPropertyChanged(nameof(TopBarStatusText));
    partial void OnIsBreakPhaseChanged(bool value) => OnPropertyChanged(nameof(TopBarStatusText));

    public async Task StartAsync(Guid? courseId, Guid? assignmentId, string courseLabel, StudySessionMode mode, string? notes)
    {
        if (IsRunning && ActiveSessionId.HasValue)
        {
            await StopAsync(flagForReview: false);
        }

        SelectedCourseId = courseId;
        SelectedAssignmentId = assignmentId;
        CourseLabel = string.IsNullOrWhiteSpace(courseLabel) ? "General Study" : courseLabel;
        Mode = mode;
        Notes = notes ?? string.Empty;

        ActiveSeconds = 0;
        IdleSeconds = 0;
        PausedSeconds = 0;
        CompletedPomodoroCycles = 0;
        IsBreakPhase = false;
        IsPaused = false;
        IsIdleDetected = false;
        PhaseRemainingSeconds = PomodoroFocusMinutes * 60;

        using var scope = _scopeFactory.CreateScope();
        var studyService = scope.ServiceProvider.GetRequiredService<StudyService>();
        var session = await studyService.StartSessionAsync(
            courseId,
            assignmentId,
            mode,
            mode == StudySessionMode.Pomodoro ? PomodoroFocusMinutes : null,
            mode == StudySessionMode.Pomodoro ? PomodoroShortBreakMinutes : null,
            notes,
            null);

        ActiveSessionId = session.Id;
        IsRunning = true;
        _ticksSincePersist = 0;
        _timer.Start();
        SessionStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        if (!IsRunning || IsPaused) return;
        IsPaused = true;
        _ = PersistProgressAsync(StudySessionStatus.Paused);
        SessionStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Resume()
    {
        if (!IsRunning || !IsPaused) return;
        IsPaused = false;
        IsIdleDetected = false;
        _ = PersistProgressAsync(StudySessionStatus.Active);
        SessionStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task StopAsync(bool flagForReview = false)
    {
        _timer.Stop();
        var sessionId = ActiveSessionId;
        var active = ActiveSeconds;
        var idle = IdleSeconds;
        var paused = PausedSeconds;
        var cycles = CompletedPomodoroCycles;
        var notes = Notes;

        IsRunning = false;
        IsPaused = false;
        IsBreakPhase = false;
        IsIdleDetected = false;
        ActiveSessionId = null;

        if (sessionId.HasValue)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var studyService = scope.ServiceProvider.GetRequiredService<StudyService>();
                await studyService.CompleteSessionAsync(
                    sessionId.Value,
                    active,
                    idle,
                    paused,
                    cycles,
                    notes,
                    flagForReview || (Mode == StudySessionMode.Automatic));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to finalize study session {SessionId}", sessionId);
            }
        }

        SessionStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!IsRunning) return;

        if (IsPaused)
        {
            PausedSeconds++;
        }
        else if (AutoObserveActivity || Mode == StudySessionMode.Automatic)
        {
            var snapshot = _observer.CaptureSnapshot(TimeSpan.FromMinutes(Math.Max(1, IdleThresholdMinutes)));
            ObservedAppName = snapshot.ActiveProcessName;
            if (snapshot.IsIdle)
            {
                IsIdleDetected = true;
                IdleSeconds++;
            }
            else
            {
                IsIdleDetected = false;
                AdvanceActiveStudySecond();
            }
        }
        else
        {
            IsIdleDetected = false;
            AdvanceActiveStudySecond();
        }

        _ticksSincePersist++;
        if (_ticksSincePersist >= 30)
        {
            _ticksSincePersist = 0;
            _ = PersistProgressAsync(IsPaused ? StudySessionStatus.Paused : StudySessionStatus.Active);
        }
    }

    private void AdvanceActiveStudySecond()
    {
        if (Mode == StudySessionMode.Pomodoro)
        {
            if (IsBreakPhase)
            {
                PhaseRemainingSeconds--;
                if (PhaseRemainingSeconds <= 0)
                {
                    IsBreakPhase = false;
                    PhaseRemainingSeconds = PomodoroFocusMinutes * 60;
                }
            }
            else
            {
                ActiveSeconds++;
                PhaseRemainingSeconds--;
                if (PhaseRemainingSeconds <= 0)
                {
                    CompletedPomodoroCycles++;
                    IsBreakPhase = true;
                    var breakMins = CompletedPomodoroCycles % 4 == 0 ? PomodoroLongBreakMinutes : PomodoroShortBreakMinutes;
                    PhaseRemainingSeconds = breakMins * 60;
                }
            }
        }
        else
        {
            ActiveSeconds++;
        }
    }

    private async Task PersistProgressAsync(StudySessionStatus status)
    {
        if (!ActiveSessionId.HasValue) return;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var studyService = scope.ServiceProvider.GetRequiredService<StudyService>();
            await studyService.UpdateSessionProgressAsync(
                ActiveSessionId.Value,
                ActiveSeconds,
                IdleSeconds,
                PausedSeconds,
                CompletedPomodoroCycles,
                ObservedAppName,
                status);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Periodic progress persistence failed for session {SessionId}", ActiveSessionId);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}
