using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;

namespace PersonalOS.Domain.Entities.Planner;

public class Note : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Guid? CourseId { get; set; }
    public bool IsPinned { get; set; }
    public string? TagsCsv { get; set; }
    public string ColorHex { get; set; } = "#92D5C6";

    public Course? Course { get; set; }
}
