using PersonalOS.Domain.Common;

namespace PersonalOS.Domain.Entities.Academic;

public class CourseResource : BaseEntity
{
    public Guid CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ResourceType { get; set; } = "File";
    public string FilePathOrUrl { get; set; } = string.Empty;
    public string? Notes { get; set; }

    public Course? Course { get; set; }
}
