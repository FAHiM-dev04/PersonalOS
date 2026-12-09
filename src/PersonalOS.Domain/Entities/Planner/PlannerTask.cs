using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Planner;

public class PlannerTask : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string CategoryTag { get; set; } = "Personal";
    public DateOnly ScheduledDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public PriorityLevel Priority { get; set; } = PriorityLevel.Medium;
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public TaskRecurrence Recurrence { get; set; } = TaskRecurrence.None;
    public Guid? LinkedAssignmentId { get; set; }
    public Guid? LinkedCourseId { get; set; }
    public string ColorHex { get; set; } = "#E6927E";

    public Assignment? LinkedAssignment { get; set; }
    public Course? LinkedCourse { get; set; }

    public void ToggleComplete(DateTime utcNow)
    {
        IsCompleted = !IsCompleted;
        CompletedAtUtc = IsCompleted ? utcNow : null;
        Touch(utcNow);
    }
}
