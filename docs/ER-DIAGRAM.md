# ExamSphere Database Schema & ER Diagram

PostgreSQL 18 database (`examsphere`) managed via Entity Framework Core 10 (`Npgsql.EntityFrameworkCore.PostgreSQL`). All primary keys are `uuid` (`Guid`), all enum columns are stored as `character varying(32)` string values for readability, and all timestamps are stored as `timestamp with time zone` (`UTC`).

## 1. Entity-Relationship Diagram

```mermaid
erDiagram
    Users ||--o{ Subjects : "creates (Restrict)"
    Users ||--o{ Questions : "authors (Restrict)"
    Users ||--o{ Examinations : "schedules (Restrict)"
    Users ||--o{ ExamAssignments : "assigned_to (Restrict)"
    Users ||--o{ ExamAssignments : "assigned_by (Restrict)"
    Users ||--o{ ExamAttempts : "takes (Restrict)"
    Users ||--o{ ExamResults : "receives (Restrict)"
    Users ||--o{ ExamActivityLogs : "triggers (Restrict)"

    Subjects ||--o{ Questions : "contains (Restrict)"
    Subjects ||--o{ Examinations : "categorizes (Restrict)"

    Questions ||--|{ QuestionOptions : "has_options (Cascade)"
    Questions ||--o{ ExamQuestions : "attached_to (Restrict)"
    Questions ||--o{ StudentAnswers : "answered_in (Restrict)"

    QuestionOptions ||--o{ StudentAnswers : "selected_in (Restrict)"

    Examinations ||--|{ ExamQuestions : "includes (Cascade)"
    Examinations ||--o{ ExamAssignments : "assigned_via (Restrict)"
    Examinations ||--o{ ExamAttempts : "attempted_in (Restrict)"
    Examinations ||--o{ ExamResults : "summarized_in (Restrict)"
    Examinations ||--o{ ExamActivityLogs : "monitored_in (Restrict)"

    ExamAttempts ||--o{ StudentAnswers : "stores (Restrict)"
    ExamAttempts ||--o| ExamResults : "evaluated_by (Restrict)"
    ExamAttempts ||--o{ ExamActivityLogs : "logs (Restrict)"

    Users {
        uuid Id PK
        varchar_150 FullName
        varchar_255 Email UK
        text PasswordHash
        varchar_32 Role
        boolean IsActive
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    Subjects {
        uuid Id PK
        varchar_150 Name UK
        varchar_500 Description
        uuid CreatedById FK
        timestamptz CreatedAt
    }

    Questions {
        uuid Id PK
        uuid SubjectId FK
        uuid CreatedById FK
        varchar_2000 Text
        varchar_32 Difficulty
        integer Marks
        varchar_2000 Explanation
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    QuestionOptions {
        uuid Id PK
        uuid QuestionId FK
        varchar_1000 Text
        boolean IsCorrect
        integer OrderIndex
    }

    Examinations {
        uuid Id PK
        varchar_200 Title
        varchar_2000 Description
        uuid SubjectId FK
        uuid CreatedById FK
        timestamptz StartTimeUtc
        timestamptz EndTimeUtc
        integer DurationMinutes
        integer TotalMarks
        integer PassingMarks
        boolean IsPublished
        boolean ResultsPublished
        boolean AllowAnswerReview
        varchar_32 StrictnessLevel
        boolean EnableCameraMonitoring
        boolean RequireCameraToStart
        varchar_32 FullscreenPolicy
        boolean TrackTabSwitch
        boolean BlockCopyPaste
        integer MaxViolationsBeforeAutoSubmit
        timestamptz CreatedAt
        timestamptz UpdatedAt
    }

    ExamQuestions {
        uuid ExamId PK,FK
        uuid QuestionId PK,FK
        integer OrderIndex
    }

    ExamAssignments {
        uuid Id PK
        uuid ExamId FK
        uuid StudentId FK
        uuid AssignedById FK
        timestamptz AssignedAt
    }

    ExamAttempts {
        uuid Id PK
        uuid ExamId FK
        uuid StudentId FK
        varchar_32 Status
        timestamptz StartedAt
        timestamptz SubmittedAt
        timestamptz ExpiresAt
        integer TabSwitchCount
    }

    StudentAnswers {
        uuid Id PK
        uuid AttemptId FK
        uuid QuestionId FK
        uuid SelectedOptionId FK
        boolean IsMarkedForReview
        timestamptz AnsweredAt
    }

    ExamResults {
        uuid Id PK
        uuid AttemptId PK_FK_UK
        uuid ExamId FK
        uuid StudentId FK
        integer Score
        integer TotalMarks
        numeric_5_2 Percentage
        boolean IsPassed
        integer CorrectCount
        integer WrongCount
        integer UnansweredCount
        timestamptz EvaluatedAt
    }

    ExamActivityLogs {
        uuid Id PK
        uuid ExamId FK
        uuid AttemptId FK
        uuid StudentId FK
        varchar_32 EventType
        varchar_32 Source
        boolean IsViolation
        varchar_500 Details
        timestamptz OccurredAt
    }
```

---

## 2. Table-by-Table Column & Constraint Specification

### 1. `Users`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | User unique identifier |
| `FullName` | `character varying(150)` | `NOT NULL` | Display name |
| `Email` | `character varying(255)` | `NOT NULL`, `UNIQUE` (`IX_Users_Email`) | Stored normalized lowercase |
| `PasswordHash` | `text` | `NOT NULL` | ASP.NET `PasswordHasher<User>` |
| `Role` | `character varying(32)` | `NOT NULL` | `Admin`, `Examiner`, `Student` |
| `IsActive` | `boolean` | `NOT NULL` | Verified on login and `OnTokenValidated` |
| `CreatedAt` | `timestamp with time zone` | `NOT NULL` | UTC creation timestamp |
| `UpdatedAt` | `timestamp with time zone` | `NULL` | UTC last update timestamp |

### 2. `Subjects`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Subject ID |
| `Name` | `character varying(150)` | `NOT NULL`, `UNIQUE` (`IX_Subjects_Name`) | Unique subject title |
| `Description` | `character varying(500)` | `NULL` | Optional syllabus summary |
| `CreatedById` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Creator user ID |
| `CreatedAt` | `timestamp with time zone` | `NOT NULL` | UTC creation timestamp |

### 3. `Questions`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Question ID |
| `SubjectId` | `uuid` | `FK -> Subjects(Id)` (`Restrict`) | Parent subject |
| `CreatedById` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Authoring user |
| `Text` | `character varying(2000)` | `NOT NULL` | Question prompt |
| `Difficulty` | `character varying(32)` | `NOT NULL` | `Easy`, `Medium`, `Hard` |
| `Marks` | `integer` | `NOT NULL` | Must be `> 0` |
| `Explanation` | `character varying(2000)` | `NULL` | Optional answer explanation |
| `CreatedAt` | `timestamp with time zone` | `NOT NULL` | UTC creation timestamp |
| `UpdatedAt` | `timestamp with time zone` | `NULL` | UTC last update timestamp |

### 4. `QuestionOptions`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Option ID |
| `QuestionId` | `uuid` | `FK -> Questions(Id)` (**`Cascade`**) | Parent question |
| `Text` | `character varying(1000)` | `NOT NULL` | Option label |
| `IsCorrect` | `boolean` | `NOT NULL` | Exactly 1 `true` per MCQ |
| `OrderIndex` | `integer` | `NOT NULL` | Display sequence (`1..4`) |

### 5. `Examinations`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Examination ID |
| `Title` | `character varying(200)` | `NOT NULL` | Exam title |
| `Description` | `character varying(2000)` | `NULL` | Instructions shown to students |
| `SubjectId` | `uuid` | `FK -> Subjects(Id)` (`Restrict`) | Subject scope |
| `CreatedById` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Exam owner (used for Examiner RBAC) |
| `StartTimeUtc` | `timestamp with time zone` | `NOT NULL` | UTC window start |
| `EndTimeUtc` | `timestamp with time zone` | `NOT NULL` | UTC window end |
| `DurationMinutes` | `integer` | `NOT NULL` | Attempt duration in minutes |
| `TotalMarks` | `integer` | `NOT NULL` | Auto-summed from attached `Questions.Marks` |
| `PassingMarks` | `integer` | `NOT NULL` | `0 <= PassingMarks <= TotalMarks` |
| `IsPublished` | `boolean` | `NOT NULL` | Visible to assigned students when `true` |
| `ResultsPublished` | `boolean` | `NOT NULL` | Controls student result visibility (can be auto-enabled at creation or toggled later) |
| `AllowAnswerReview` | `boolean` | `NOT NULL` | Default `true`; allows students to inspect right/wrong questions once results are published |
| `StrictnessLevel` | `character varying(32)` | `NOT NULL` | `Relaxed`, `Standard`, `Hardest`, `Custom` |
| `EnableCameraMonitoring` | `boolean` | `NOT NULL` | Enables local browser camera text-summary monitor |
| `RequireCameraToStart` | `boolean` | `NOT NULL` | Locks questions until webcam permission is active |
| `FullscreenPolicy` | `character varying(32)` | `NOT NULL` | `Off`, `WarnOnly`, `HardLock` |
| `TrackTabSwitch` | `boolean` | `NOT NULL` | Tracks `TabSwitch` and `WindowBlur` events |
| `BlockCopyPaste` | `boolean` | `NOT NULL` | Blocks `copy`, `paste`, and `contextmenu` |
| `MaxViolationsBeforeAutoSubmit` | `integer` | `NULL` | Auto-finalizes attempt after N violations (`1..50`) |
| `CreatedAt` | `timestamp with time zone` | `NOT NULL` | UTC creation timestamp |
| `UpdatedAt` | `timestamp with time zone` | `NULL` | UTC last update timestamp |

### 6. `ExamQuestions`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `ExamId` | `uuid` | `Composite PK`, `FK -> Examinations(Id)` (**`Cascade`**) | Parent exam |
| `QuestionId` | `uuid` | `Composite PK`, `FK -> Questions(Id)` (`Restrict`) | Attached question |
| `OrderIndex` | `integer` | `NOT NULL` | Question order inside exam |

### 7. `ExamAssignments`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Assignment ID |
| `ExamId` | `uuid` | `FK -> Examinations(Id)` (`Restrict`) | Target exam |
| `StudentId` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Assigned student |
| `AssignedById` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Assigning Admin/Examiner |
| `AssignedAt` | `timestamp with time zone` | `NOT NULL` | UTC assignment timestamp |
| — | `UNIQUE` | `IX_ExamAssignments_ExamId_StudentId` | Prevents duplicate assignments |

### 8. `ExamAttempts`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Attempt ID |
| `ExamId` | `uuid` | `FK -> Examinations(Id)` (`Restrict`) | Parent exam |
| `StudentId` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Attempting student |
| `Status` | `character varying(32)` | `NOT NULL` | `InProgress`, `Submitted`, `TimedOut`, `Evaluated` |
| `StartedAt` | `timestamp with time zone` | `NOT NULL` | UTC start timestamp |
| `SubmittedAt` | `timestamp with time zone` | `NULL` | UTC submit/finalization timestamp |
| `ExpiresAt` | `timestamp with time zone` | `NOT NULL` | Server-enforced effective deadline UTC |
| `TabSwitchCount` | `integer` | `NOT NULL` | Counter incremented on `TabSwitch` events |
| — | `UNIQUE` | `IX_ExamAttempts_ExamId_StudentId` | Single attempt per student per exam |

### 9. `StudentAnswers`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Answer row ID |
| `AttemptId` | `uuid` | `FK -> ExamAttempts(Id)` (`Restrict`) | Parent attempt |
| `QuestionId` | `uuid` | `FK -> Questions(Id)` (`Restrict`) | Target question |
| `SelectedOptionId` | `uuid` | `NULL`, `FK -> QuestionOptions(Id)` (`Restrict`) | Selected MCQ option |
| `IsMarkedForReview` | `boolean` | `NOT NULL` | Review flag |
| `AnsweredAt` | `timestamp with time zone` | `NOT NULL` | UTC upsert timestamp |
| — | `UNIQUE` | `IX_StudentAnswers_AttemptId_QuestionId` | Enables idempotent answer upserts |

### 10. `ExamResults`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Result ID |
| `AttemptId` | `uuid` | `FK -> ExamAttempts(Id)` (`Restrict`), `UNIQUE` (`IX_ExamResults_AttemptId`) | One result per attempt |
| `ExamId` | `uuid` | `FK -> Examinations(Id)` (`Restrict`) | Exam reference |
| `StudentId` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Student reference |
| `Score` | `integer` | `NOT NULL` | Marks obtained |
| `TotalMarks` | `integer` | `NOT NULL` | Exam total marks |
| `Percentage` | `numeric(5,2)` | `NOT NULL` | Rounded percentage (`0.00..100.00`) |
| `IsPassed` | `boolean` | `NOT NULL` | `Score >= PassingMarks` |
| `CorrectCount` | `integer` | `NOT NULL` | Count of correct answers |
| `WrongCount` | `integer` | `NOT NULL` | Count of incorrect answers |
| `UnansweredCount` | `integer` | `NOT NULL` | Count of unanswered questions |
| `EvaluatedAt` | `timestamp with time zone` | `NOT NULL` | UTC evaluation timestamp |

### 11. `ExamActivityLogs`
| Column | PostgreSQL Type | Constraints | Notes |
|---|---|---|---|
| `Id` | `uuid` | `PK` | Log ID |
| `ExamId` | `uuid` | `FK -> Examinations(Id)` (`Restrict`) | Exam scope (part of composite index `IX_ExamActivityLogs_ExamId_StudentId_OccurredAt`) |
| `AttemptId` | `uuid` | `FK -> ExamAttempts(Id)` (`Restrict`) | Active attempt reference |
| `StudentId` | `uuid` | `FK -> Users(Id)` (`Restrict`) | Student reference |
| `EventType` | `character varying(32)` | `NOT NULL` | `TabSwitch`, `WindowBlur`, `FullscreenExit`, `CopyPaste`, `ContextMenu`, `AudioNoiseDetected`, `CameraNoFace`, `CameraMultipleFaces`, `CameraObstructed`, `CameraDisconnected`, `CameraSummary` |
| `Source` | `character varying(32)` | `NOT NULL` | `"Browser"` or `"Camera"` |
| `IsViolation` | `boolean` | `NOT NULL` | `true` for active rule violations; `false` for `CameraSummary` or disabled rules |
| `Details` | `character varying(500)` | `NULL` | Plain-text summary only (base64/image payloads rejected) |
| `OccurredAt` | `timestamp with time zone` | `NOT NULL` | Server-stamped UTC timestamp |
