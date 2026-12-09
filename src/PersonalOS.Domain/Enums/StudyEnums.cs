namespace PersonalOS.Domain.Enums;

public enum StudySessionMode
{
    Manual = 0,
    Pomodoro = 1,
    Automatic = 2
}

public enum StudySessionStatus
{
    Active = 0,
    Paused = 1,
    Completed = 2,
    FlaggedForReview = 3,
    Discarded = 4
}
