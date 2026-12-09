using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Planner;

public class Reminder : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Message { get; set; }
    public DateTime RemindAtUtc { get; set; }
    public NotificationType Type { get; set; } = NotificationType.Reminder;
    public Guid? RelatedEntityId { get; set; }
    public bool IsTriggered { get; set; }
    public bool IsDismissed { get; set; }
}
