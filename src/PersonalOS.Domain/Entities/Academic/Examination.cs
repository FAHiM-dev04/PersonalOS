using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Academic;

public class Examination : BaseEntity
{
    public Guid CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public ExaminationType Type { get; set; } = ExaminationType.Midterm;
    public DateTime ExamDateUtc { get; set; }
    public int DurationMinutes { get; set; } = 90;
    public string? Location { get; set; }
    public string? SyllabusNotes { get; set; }
    public decimal? TotalMarks { get; set; }
    public decimal? ObtainedMarks { get; set; }
    public bool IsCompleted { get; set; }

    public Course? Course { get; set; }

    public void Validate()
    {
        if (DurationMinutes <= 0)
        {
            throw new DomainException("Examination duration must be positive.");
        }

        if (ObtainedMarks.HasValue && TotalMarks.HasValue && ObtainedMarks.Value > TotalMarks.Value)
        {
            throw new DomainException("Obtained marks cannot exceed total marks.");
        }

        if (ObtainedMarks is < 0 || TotalMarks is < 0)
        {
            throw new DomainException("Marks cannot be negative.");
        }
    }
}
