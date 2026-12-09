using PersonalOS.Domain.Common;

namespace PersonalOS.Domain.Entities.Academic;

public class Semester : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsArchived { get; set; }
    public string? Notes { get; set; }

    public ICollection<Course> Courses { get; set; } = new List<Course>();

    public bool HasActiveDependencies() =>
        Courses.Any(c => !c.IsDeleted);

    public void ValidateDates()
    {
        if (EndDate < StartDate)
        {
            throw new DomainException("Semester end date cannot be earlier than start date.");
        }
    }
}
