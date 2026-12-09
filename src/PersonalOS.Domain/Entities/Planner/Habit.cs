using PersonalOS.Domain.Common;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Domain.Entities.Planner;

public class Habit : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public HabitFrequency Frequency { get; set; } = HabitFrequency.Daily;
    public int TargetPerPeriod { get; set; } = 1;
    public string ColorHex { get; set; } = "#92D5C6";
    public bool IsArchived { get; set; }

    public ICollection<HabitRecord> Records { get; set; } = new List<HabitRecord>();
}

public class HabitRecord : BaseEntity
{
    public Guid HabitId { get; set; }
    public DateOnly Date { get; set; }
    public bool IsCompleted { get; set; }
    public string? Notes { get; set; }

    public Habit? Habit { get; set; }
}
