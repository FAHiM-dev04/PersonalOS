using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.System;

public class ApplicationSetting : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public string? Description { get; set; }
}

public class NotificationLog : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType Type { get; set; } = NotificationType.System;
    public bool IsRead { get; set; }
    public Guid? RelatedEntityId { get; set; }
}
