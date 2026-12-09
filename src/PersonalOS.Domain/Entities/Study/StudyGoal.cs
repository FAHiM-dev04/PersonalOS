using PersonalOS.Domain.Common;
using PersonalOS.Domain.Entities.Academic;

namespace PersonalOS.Domain.Entities.Study;

public class StudyGoal : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public Guid? CourseId { get; set; }
    public int DailyTargetMinutes { get; set; } = 120;
    public int WeeklyTargetMinutes { get; set; } = 840;
    public bool IsActive { get; set; } = true;

    public Course? Course { get; set; }

    public void Validate()
    {
        if (DailyTargetMinutes <= 0 || WeeklyTargetMinutes <= 0)
        {
            throw new DomainException("Study goal targets must be positive minutes.");
        }
    }

    public decimal CalculateCompletionPercent(int actualMinutes, bool weekly)
    {
        var target = weekly ? WeeklyTargetMinutes : DailyTargetMinutes;
        if (target <= 0) return 0m;
        return Math.Min(100m, Math.Round((actualMinutes / (decimal)target) * 100m, 1, MidpointRounding.AwayFromZero));
    }
}
