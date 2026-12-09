using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Study;

namespace PersonalOS.Domain.Entities.Academic;

public class Course : BaseEntity
{
    public Guid SemesterId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Credit { get; set; }
    public string? Instructor { get; set; }
    public string? Description { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string ColorHex { get; set; } = "#E6927E";
    public bool IsArchived { get; set; }

    public Semester? Semester { get; set; }
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    public ICollection<Examination> Examinations { get; set; } = new List<Examination>();
    public ICollection<CourseResource> Resources { get; set; } = new List<CourseResource>();
    public ICollection<StudySession> StudySessions { get; set; } = new List<StudySession>();

    public bool HasDependentHistory() =>
        Assignments.Any(a => !a.IsDeleted) ||
        Examinations.Any(e => !e.IsDeleted) ||
        StudySessions.Any(s => !s.IsDeleted);

    public int CalculateProgressPercentage()
    {
        var activeAssignments = Assignments.Where(a => !a.IsDeleted && !a.IsArchived).ToList();
        if (activeAssignments.Count == 0) return 0;

        var totalProgress = activeAssignments.Sum(a =>
            a.Status is Enums.AssignmentStatus.Completed or Enums.AssignmentStatus.Submitted
                ? 100
                : Math.Clamp(a.CompletionPercentage, 0, 100));

        return (int)Math.Round(totalProgress / (double)activeAssignments.Count, MidpointRounding.AwayFromZero);
    }
}
