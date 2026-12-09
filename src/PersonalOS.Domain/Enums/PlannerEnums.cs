namespace PersonalOS.Domain.Enums;

public enum TaskRecurrence
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public enum HabitFrequency
{
    Daily = 0,
    Weekdays = 1,
    Weekly = 2
}

public enum NotificationType
{
    AssignmentDeadline = 0,
    AssignmentOverdue = 1,
    Examination = 2,
    StudyGoal = 3,
    BudgetThreshold = 4,
    Reminder = 5,
    System = 6
}

public enum AppThemeMode
{
    Dark = 0,
    Light = 1,
    System = 2
}
