using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Academic;

public class Assignment : BaseEntity
{
    public Guid? CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AssignmentType Type { get; set; } = AssignmentType.Homework;
    public DateTime AssignedDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime DueDateUtc { get; set; }
    public PriorityLevel Priority { get; set; } = PriorityLevel.Medium;
    public AssignmentStatus Status { get; set; } = AssignmentStatus.NotStarted;
    public decimal EstimatedHours { get; set; }
    public decimal ActualHours { get; set; }
    public int CompletionPercentage { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public string? AttachmentPath { get; set; }
    public string? Notes { get; set; }
    public bool IsArchived { get; set; }

    public Course? Course { get; set; }

    /// <summary>
    /// Evaluates effective assignment status without ever marking a Completed or Submitted assignment as Overdue.
    /// </summary>
    public AssignmentStatus EvaluateEffectiveStatus(DateTime utcNow)
    {
        if (Status is AssignmentStatus.Completed or AssignmentStatus.Submitted)
        {
            return Status;
        }

        if (utcNow > DueDateUtc)
        {
            return AssignmentStatus.Overdue;
        }

        return Status == AssignmentStatus.Overdue ? AssignmentStatus.InProgress : Status;
    }

    public void RefreshOverdueStatus(DateTime utcNow)
    {
        var effective = EvaluateEffectiveStatus(utcNow);
        if (effective != Status)
        {
            Status = effective;
            Touch(utcNow);
        }
    }

    public void UpdateProgress(int percentage, DateTime utcNow)
    {
        if (percentage < 0 || percentage > 100)
        {
            throw new DomainException("Completion percentage must be between 0 and 100.");
        }

        CompletionPercentage = percentage;
        if (percentage == 100 && Status is AssignmentStatus.NotStarted or AssignmentStatus.InProgress or AssignmentStatus.Overdue)
        {
            Status = AssignmentStatus.Completed;
            CompletedAtUtc ??= utcNow;
        }
        else if (percentage is > 0 and < 100 && Status == AssignmentStatus.NotStarted)
        {
            Status = AssignmentStatus.InProgress;
        }
        else if (percentage == 0 && Status is AssignmentStatus.InProgress)
        {
            Status = AssignmentStatus.NotStarted;
        }

        Touch(utcNow);
    }

    public void MarkCompleted(DateTime utcNow)
    {
        Status = AssignmentStatus.Completed;
        CompletionPercentage = 100;
        CompletedAtUtc ??= utcNow;
        Touch(utcNow);
    }

    public void MarkSubmitted(DateTime utcNow)
    {
        Status = AssignmentStatus.Submitted;
        CompletionPercentage = 100;
        CompletedAtUtc ??= utcNow;
        SubmittedAtUtc ??= utcNow;
        Touch(utcNow);
    }
}
