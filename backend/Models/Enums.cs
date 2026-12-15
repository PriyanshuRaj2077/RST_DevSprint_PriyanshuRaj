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

public enum ExamStrictness
{
    Relaxed,
    Standard,
    Hardest,
    Custom
}

public enum FullscreenPolicy
{
    Off,
    WarnOnly,
    HardLock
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
    ContextMenu,
    CameraNoFace,
    CameraMultipleFaces,
    CameraObstructed,
    CameraDisconnected,
    CameraSummary,
    AudioNoiseDetected
}
