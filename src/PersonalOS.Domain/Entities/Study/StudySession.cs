using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Study;

public class StudySession : BaseEntity
{
    public Guid? CourseId { get; set; }
    public Guid? AssignmentId { get; set; }
    public StudySessionMode Mode { get; set; } = StudySessionMode.Manual;
    public StudySessionStatus Status { get; set; } = StudySessionStatus.Active;
    public DateTime StartTimeUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndTimeUtc { get; set; }
    public int ActiveSeconds { get; set; }
    public int IdleSeconds { get; set; }
    public int PausedSeconds { get; set; }
    public int? PomodoroFocusMinutes { get; set; }
    public int? PomodoroBreakMinutes { get; set; }
    public int PomodoroCyclesCompleted { get; set; }
    /// <summary>
    /// Stores only the high-level foreground application name (never keystrokes or screenshots) when automatic tracking is enabled.
    /// </summary>
    public string? ObservedApplicationName { get; set; }
    public string? Notes { get; set; }
    public bool IsReviewed { get; set; }

    public Course? Course { get; set; }
    public Assignment? Assignment { get; set; }

    /// <summary>
    /// Effective net study duration explicitly excluding idle and paused intervals.
    /// </summary>
    public TimeSpan NetStudyDuration => TimeSpan.FromSeconds(Math.Max(0, ActiveSeconds));

    public void RecordActiveInterval(int seconds)
    {
        if (seconds < 0) throw new DomainException("Interval seconds cannot be negative.");
        ActiveSeconds += seconds;
    }

    public void RecordIdleInterval(int seconds)
    {
        if (seconds < 0) throw new DomainException("Interval seconds cannot be negative.");
        IdleSeconds += seconds;
    }

    public void RecordPausedInterval(int seconds)
    {
        if (seconds < 0) throw new DomainException("Interval seconds cannot be negative.");
        PausedSeconds += seconds;
    }

    public void Complete(DateTime utcNow, bool flagForReview = false)
    {
        EndTimeUtc = utcNow;
        Status = flagForReview ? StudySessionStatus.FlaggedForReview : StudySessionStatus.Completed;
        IsReviewed = !flagForReview;
        Touch(utcNow);
    }

    public void AdjustDuration(int activeSeconds, string? reviewNote, DateTime utcNow)
    {
        if (activeSeconds < 0)
        {
            throw new DomainException("Active study duration cannot be negative.");
        }

        ActiveSeconds = activeSeconds;
        Notes = string.IsNullOrWhiteSpace(reviewNote) ? Notes : reviewNote;
        Status = StudySessionStatus.Completed;
        IsReviewed = true;
        Touch(utcNow);
    }
}
