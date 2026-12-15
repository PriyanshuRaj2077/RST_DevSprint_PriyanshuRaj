namespace ExamSphere.Api.Models;

public enum UserRole
{
    Admin,
    Examiner,
    Student
}

public enum DifficultyLevel
{
    Easy,
    Medium,
    Hard
}

public enum AttemptStatus
{
    InProgress,
    Submitted,
    TimedOut,
    Evaluated
}

public enum ActivityEventType
{
    ExamStarted,
    AnswerSaved,
    TabSwitched,
    WindowBlurred,
    ExamSubmitted,
    ExamTimedOut,
    TabSwitch,
    WindowBlur,
    FullscreenExit,
    CopyPaste,
    ContextMenu
}
