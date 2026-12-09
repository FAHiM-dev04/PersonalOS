namespace PersonalOS.Domain.Enums;

public enum AssignmentType
{
    Homework = 0,
    LabReport = 1,
    Project = 2,
    Presentation = 3,
    Quiz = 4,
    MidtermPrep = 5,
    FinalPrep = 6,
    Research = 7,
    Other = 8
}

public enum AssignmentStatus
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,
    Submitted = 3,
    Overdue = 4
}

public enum PriorityLevel
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum ExaminationType
{
    Quiz = 0,
    Midterm = 1,
    Final = 2,
    Practical = 3,
    Viva = 4,
    Other = 5
}
