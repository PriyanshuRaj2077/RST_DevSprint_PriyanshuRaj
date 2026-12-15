# ExamSphere API Documentation

Base URL (local development): `http://localhost:5000`
Interactive OpenAPI / Swagger UI: `http://localhost:5000/swagger/index.html`

---

## 1. Authentication Flow

ExamSphere uses stateless **JWT Bearer** authentication paired with an active-account database check on every authenticated request (`JwtBearerEvents.OnTokenValidated` verifies `Users.IsActive == true`).

1. Call `POST /api/auth/login` with `{ "email": "...", "password": "..." }`.
2. Receive `{ "token": "...", "expiresAtUtc": "...", "user": { "id", "fullName", "email", "role" } }`.
3. Send `Authorization: Bearer <token>` on all protected requests.
4. Claims embedded in the JWT:
   - `ClaimTypes.NameIdentifier` (User `Guid`)
   - `ClaimTypes.Email`
   - `ClaimTypes.Name` (`FullName`)
   - `ClaimTypes.Role` (`Admin` | `Examiner` | `Student`)

---

## 2. Centralized Error Response Format

All handled exceptions (`ExceptionHandlingMiddleware`) return uniform camelCase JSON:

```json
{
  "statusCode": 400,
  "message": "An MCQ question must have exactly 4 options.",
  "errors": null
}
```

| HTTP Status | Exception Class | Typical Cause |
|---|---|---|
| `400 Bad Request` | `BadRequestException` | Validation failure (invalid MCQ options, `ScheduledEndUtc <= ScheduledStartUtc`, outside exam window, self-deactivation) |
| `401 Unauthorized` | `UnauthorizedException` / JWT challenge | Missing/expired/invalid JWT, wrong credentials, or inactive account |
| `403 Forbidden` | `ForbiddenException` / `[Authorize(Roles=...)]` | Insufficient role or Examiner accessing another Examiner's exam |
| `404 Not Found` | `NotFoundException` | Missing user, subject, question, exam, or attempt |
| `409 Conflict` | `ConflictException` | Duplicate email/subject, deleting referenced entity, double submission, or saving after finalization |
| `500 Internal Server Error` | Unhandled `Exception` | Unexpected server error with sanitized message |

---

## 3. Complete Endpoint Reference

### System Health (`/health`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/health` | Public | Lightweight container health check returning `{ "status": "ok", "utc": "..." }` |

### Authentication (`/api/auth`)
| Method | Path | Role | Description |
|---|---|---|---|
| `POST` | `/api/auth/login` | Public | Authenticate user and issue JWT |
| `POST` | `/api/auth/register` | Public | Student-only self-registration (`Role` forced to `Student`; returns `201 Created` with JWT) |
| `GET` | `/api/auth/me` | Authenticated | Get current authenticated user profile |

### User Management (`/api/users`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/api/users` | `Admin` | List all users ordered by `CreatedAt` desc (omits `PasswordHash`) |
| `POST` | `/api/users` | `Admin` | Create new user (`201 Created`, `409` on duplicate email) |
| `PUT` | `/api/users/{id}` | `Admin` | Update `FullName`, `Role`, `IsActive`, and optional password reset |
| `PATCH` | `/api/users/{id}/deactivate` | `Admin` | Deactivate account (`400` if self-deactivating) |

### Subjects (`/api/subjects`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/api/subjects` | `Admin,Examiner` | List subjects with `questionCount` and `examCount` |
| `POST` | `/api/subjects` | `Admin,Examiner` | Create subject (`409` on duplicate name) |
| `PUT` | `/api/subjects/{id}` | `Admin,Examiner` | Update subject name/description |
| `DELETE` | `/api/subjects/{id}` | `Admin,Examiner` | Delete subject (`409` if referenced by questions or exams) |

### Questions (`/api/questions`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/api/questions` | `Admin,Examiner` | Filterable list (`?subjectId=&difficulty=`) returning `QuestionAdminDto` |
| `GET` | `/api/questions/{id}` | `Admin,Examiner` | Get single question (`QuestionAdminDto`) |
| `POST` | `/api/questions` | `Admin,Examiner` | Create 4-option MCQ with exactly 1 `isCorrect = true` |
| `PUT` | `/api/questions/{id}` | `Admin,Examiner` | Update MCQ prompt, marks, difficulty, and 4 options |
| `DELETE` | `/api/questions/{id}` | `Admin,Examiner` | Delete question (`409` if referenced in `ExamQuestions`) |

### Examinations (`/api/exams`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/api/exams` | `Admin,Examiner` | List exams (Examiners scoped to own exams) with `Upcoming`/`Active`/`Completed` status |
| `GET` | `/api/exams/students` | `Admin,Examiner` | List active `Student` accounts for assignment |
| `GET` | `/api/exams/{id}` | `Admin,Examiner` | Get full exam details, questions, and assigned students |
| `POST` | `/api/exams` | `Admin,Examiner` | Schedule exam with UTC window, duration, optional `resultsPublished`, `allowAnswerReview`, `proctoringPolicy`, and auto-computed `totalMarks` |
| `PUT` | `/api/exams/{id}` | `Admin,Examiner` | Update exam schedule, `resultsPublished`, `allowAnswerReview`, `proctoringPolicy`, and attached questions |
| `PATCH` | `/api/exams/{id}/publish` | `Admin,Examiner` | Toggle `isPublished` (`400` if 0 questions attached) |
| `PATCH` | `/api/exams/{id}/publish-results` | `Admin,Examiner` | Toggle `resultsPublished` |
| `PATCH` | `/api/exams/{id}/answer-review` | `Admin,Examiner` | Toggle `allowAnswerReview` (permits student question-by-question breakdown once published) |
| `PATCH` | `/api/exams/{id}/proctoring` | `Admin,Examiner` | Configure strictness preset (`Relaxed`, `Standard`, `Hardest`, `Custom`), camera flags, fullscreen policy, and `maxViolationsBeforeAutoSubmit` |
| `POST` | `/api/exams/{id}/assign` | `Admin,Examiner` | Idempotently assign active students (`{ "studentIds": [...] }`) |

### Student Exams & Attempts (`/api/student/exams`, `/api/attempts`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/api/student/exams` | `Student` | List assigned published exams with `windowStatus` and `serverUtcNow` |
| `POST` | `/api/attempts/start/{examId}` | `Student` | Start new attempt or resume active attempt (`QuestionStudentDto` omits `isCorrect`) |
| `GET` | `/api/attempts/{attemptId}/state` | `Student` | Recover workspace state, `remainingSeconds`, and saved answers (with lazy expiry check) |
| `PUT` | `/api/attempts/{attemptId}/answers` | `Student` | Upsert answer `{ "questionId", "selectedOptionId" }` (`409` if finalized/expired) |
| `POST` | `/api/attempts/{attemptId}/submit` | `Student` | Finalize and grade attempt transactionally (`409` if already finalized) |

### Results, Monitoring & Dashboard (`/api/results`, `/api/monitoring`, `/api/dashboard`)
| Method | Path | Role | Description |
|---|---|---|---|
| `GET` | `/api/results/my` | `Student` | Return current student's published exam results (`correctCount`, `wrongCount`, `unansweredCount`, `allowAnswerReview`) |
| `GET` | `/api/results/my/{examId}` | `Student` | Return question-by-question result breakdown (`Correct`/`Wrong`/`Unanswered`, chosen vs. correct option, explanation) when `resultsPublished == true` and `allowAnswerReview == true` (`403` otherwise) |
| `GET` | `/api/results/exam/{examId}` | `Admin,Examiner` | Exam pass/fail summary and per-student result rows |
| `POST` | `/api/monitoring/events` | `Student` | Log browser/camera event (`TabSwitch`, `WindowBlur`, `FullscreenExit`, `CopyPaste`, `ContextMenu`, `AudioNoiseDetected`, `CameraNoFace`, `CameraMultipleFaces`, `CameraObstructed`, `CameraDisconnected`, `CameraSummary`; plain-text summaries only, max 500 chars for camera) |
| `GET` | `/api/monitoring/exam/{examId}` | `Admin,Examiner` | Best-effort monitoring summary per student and chronological log |
| `GET` | `/api/monitoring/exam/{examId}/student/{studentId}` | `Admin,Examiner` | Per-student attempt monitoring summary and chronological timeline |
| `GET` | `/api/dashboard/summary` | `Admin,Examiner` | Live PostgreSQL metrics, exam participation, and activity totals |

---

## 4. Sample Request & Response Payloads

### `POST /api/auth/login`
Request:
```json
{
  "email": "admin@examsphere.dev",
  "password": "Admin@12345"
}
```
Response (`200 OK`):
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAtUtc": "2026-12-15T08:17:31.527943Z",
  "user": {
    "id": "b9fb9c18-02ea-4b8e-8c36-f3a67b4ccb3a",
    "fullName": "System Administrator",
    "email": "admin@examsphere.dev",
    "role": "Admin"
  }
}
```

### `POST /api/auth/register`
Request (role cannot be specified — server forces `Student`):
```json
{
  "fullName": "Neha Verma",
  "email": "neha.verma@examsphere.dev",
  "password": "Student@12345"
}
```
Response (`201 Created`): returns the same `LoginResponseDto` JWT payload (`role: "Student"`).

### `POST /api/questions`
Request:
```json
{
  "subjectId": "e4f1908d-7627-47a0-b122-022b2e17731e",
  "text": "Which HTTP status code indicates a resource conflict?",
  "difficulty": "Easy",
  "marks": 2,
  "explanation": "409 Conflict indicates a request conflict with the current state of the target resource.",
  "options": [
    { "optionText": "409 Conflict", "isCorrect": true },
    { "optionText": "404 Not Found", "isCorrect": false },
    { "optionText": "401 Unauthorized", "isCorrect": false },
    { "optionText": "204 No Content", "isCorrect": false }
  ]
}
```

### `POST /api/exams`
Request:
```json
{
  "title": "Database & .NET Core Assessment",
  "description": "Diagnostic assessment covering PostgreSQL and EF Core.",
  "subjectId": "e4f1908d-7627-47a0-b122-022b2e17731e",
  "scheduledStartUtc": "2026-12-15T06:30:00.000Z",
  "scheduledEndUtc": "2026-12-15T10:30:00.000Z",
  "durationMinutes": 30,
  "passingMarks": 6,
  "resultsPublished": false,
  "allowAnswerReview": true,
  "questionIds": ["c4b5f6f7-2b22-42b0-9f89-3bc22171f2f4"],
  "proctoringPolicy": {
    "strictnessLevel": "Standard",
    "enableCameraMonitoring": false,
    "requireCameraToStart": false,
    "fullscreenPolicy": "WarnOnly",
    "trackTabSwitch": true,
    "blockCopyPaste": true,
    "maxViolationsBeforeAutoSubmit": null
  }
}
```

### `PATCH /api/exams/{id}/proctoring`
Request:
```json
{
  "strictnessLevel": "Hardest",
  "enableCameraMonitoring": true,
  "requireCameraToStart": true,
  "fullscreenPolicy": "HardLock",
  "trackTabSwitch": true,
  "blockCopyPaste": true,
  "maxViolationsBeforeAutoSubmit": 3
}
```
Response (`200 OK`): returns the saved `ProctoringPolicyDto`.

### `POST /api/attempts/start/{examId}`
Response (`200 OK` — zero `isCorrect` fields):
```json
{
  "attemptId": "42397d76-5b53-4353-9d58-a2766af890b5",
  "examId": "eb031a3a-8861-49ca-bd1f-8e813e0990b2",
  "examTitle": "Database & .NET Core Assessment",
  "instructions": "Diagnostic assessment covering PostgreSQL schema design, EF Core tracking, and ASP.NET Core fundamentals.",
  "status": "InProgress",
  "startedAtUtc": "2026-12-15T06:35:18Z",
  "effectiveDeadlineUtc": "2026-12-15T07:05:18Z",
  "serverUtcNow": "2026-12-15T06:35:18Z",
  "remainingSeconds": 1800,
  "violationCount": 0,
  "proctoringPolicy": {
    "strictnessLevel": "Standard",
    "enableCameraMonitoring": false,
    "requireCameraToStart": false,
    "fullscreenPolicy": "WarnOnly",
    "trackTabSwitch": true,
    "blockCopyPaste": true,
    "maxViolationsBeforeAutoSubmit": null
  },
  "questions": [
    {
      "id": "c4b5f6f7-2b22-42b0-9f89-3bc22171f2f4",
      "subjectId": "e4f1908d-7627-47a0-b122-022b2e17731e",
      "text": "Which PostgreSQL constraint guarantees distinct values?",
      "difficulty": "Easy",
      "marks": 2,
      "orderIndex": 1,
      "options": [
        { "id": "b3bf1e61-0fed-44d0-b69a-23a6c72d3800", "optionText": "UNIQUE", "orderIndex": 1 }
      ]
    }
  ],
  "savedAnswers": []
}
```

### `PUT /api/attempts/{attemptId}/answers`
*(Pass `"selectedOptionId": null` to clear / deselect an existing answer.)*
Request:
```json
{
  "questionId": "c4b5f6f7-2b22-42b0-9f89-3bc22171f2f4",
  "selectedOptionId": "b3bf1e61-0fed-44d0-b69a-23a6c72d3800"
}
```
Response (`200 OK`):
```json
{
  "questionId": "c4b5f6f7-2b22-42b0-9f89-3bc22171f2f4",
  "selectedOptionId": "b3bf1e61-0fed-44d0-b69a-23a6c72d3800",
  "savedAtUtc": "2026-12-15T06:36:00Z"
}
```

### `GET /api/results/my/{examId}`
Response (`200 OK` — returned only when `resultsPublished == true` and `allowAnswerReview == true`):
```json
{
  "examId": "eb031a3a-8861-49ca-bd1f-8e813e0990b2",
  "attemptId": "42397d76-5b53-4353-9d58-a2766af890b5",
  "examTitle": "Database & .NET Core Assessment",
  "subjectName": "Database & .NET Fundamentals",
  "obtainedMarks": 8,
  "totalMarks": 10,
  "passingMarks": 6,
  "percentage": 80.00,
  "isPassed": true,
  "correctCount": 4,
  "wrongCount": 1,
  "unansweredCount": 0,
  "attemptStatus": "Submitted",
  "evaluatedAtUtc": "2026-12-15T07:05:18Z",
  "questions": [
    {
      "questionId": "c4b5f6f7-2b22-42b0-9f89-3bc22171f2f4",
      "orderIndex": 1,
      "text": "Which PostgreSQL constraint guarantees distinct values?",
      "difficulty": "Easy",
      "marks": 2,
      "awardedMarks": 0,
      "status": "Wrong",
      "selectedOptionId": "a1111111-0000-0000-0000-000000000002",
      "correctOptionId": "b3bf1e61-0fed-44d0-b69a-23a6c72d3800",
      "explanation": "A UNIQUE constraint enforces distinctness across rows.",
      "options": [
        { "id": "b3bf1e61-0fed-44d0-b69a-23a6c72d3800", "optionText": "UNIQUE", "orderIndex": 1, "isCorrect": true, "isSelected": false },
        { "id": "a1111111-0000-0000-0000-000000000002", "optionText": "CHECK", "orderIndex": 2, "isCorrect": false, "isSelected": true }
      ]
    }
  ]
}
```

### `POST /api/monitoring/events`
Request (Browser or Camera text-summary event — plain text `<= 500` chars only):
```json
{
  "attemptId": "42397d76-5b53-4353-9d58-a2766af890b5",
  "eventType": "CameraMultipleFaces",
  "source": "Camera",
  "details": "Multiple faces detected (2 faces visible in webcam frame)."
}
```
Response (`201 Created`):
```json
{
  "id": "5f826d0e-5210-4aef-9404-65037b732446",
  "eventType": "CameraMultipleFaces",
  "source": "Camera",
  "isViolation": true,
  "violationCount": 2,
  "maxViolations": 3,
  "autoFinalized": false,
  "message": null
}
```

### `GET /api/monitoring/exam/{examId}/student/{studentId}`
Response (`200 OK`):
```json
{
  "disclaimer": "Browser activity monitoring is best-effort and provides review signals only.",
  "student": {
    "studentId": "fa45c25c-da6f-4cc0-b9b5-854ce9c362a6",
    "studentName": "Maya Patel",
    "email": "student2@examsphere.dev",
    "attemptId": "42397d76-5b53-4353-9d58-a2766af890b5",
    "attemptStatus": "InProgress",
    "startedAtUtc": "2026-12-15T06:35:18Z",
    "submittedAtUtc": null
  },
  "counts": {
    "tabSwitchCount": 1,
    "windowBlurCount": 0,
    "fullscreenExitCount": 1,
    "copyPasteCount": 0,
    "contextMenuCount": 0,
    "audioNoiseCount": 0,
    "cameraNoFaceCount": 0,
    "cameraMultipleFacesCount": 1,
    "cameraObstructedCount": 0,
    "cameraDisconnectedCount": 0,
    "cameraSummaryCount": 2,
    "totalViolations": 3,
    "totalEvents": 5
  },
  "logs": [
    {
      "id": "5f826d0e-5210-4aef-9404-65037b732446",
      "attemptId": "42397d76-5b53-4353-9d58-a2766af890b5",
      "studentId": "fa45c25c-da6f-4cc0-b9b5-854ce9c362a6",
      "studentName": "Maya Patel",
      "email": "student2@examsphere.dev",
      "source": "Camera",
      "eventType": "CameraMultipleFaces",
      "isViolation": true,
      "occurredAtUtc": "2026-12-15T06:36:12.104Z",
      "details": "Multiple faces detected (2 faces visible in webcam frame)."
    }
  ]
}
```

### `GET /api/dashboard/summary` (Admin / Examiner)
**Response (`200 OK`)**
```json
{
  "totalStudents": 2,
  "totalExaminers": 1,
  "totalExams": 1,
  "upcomingExams": 0,
  "activeExams": 1,
  "completedExams": 0,
  "activitySummary": {
    "totalTabSwitches": 1,
    "totalWindowBlurs": 0,
    "totalFullscreenExits": 1,
    "totalCopyPastes": 0,
    "totalContextMenus": 0,
    "audioNoiseCount": 0,
    "totalCameraAlerts": 1,
    "totalCameraSummaries": 2
  },
  "examParticipation": [
    {
      "examId": "7f6b1e5c-93a0-49cc-9b2a-3f3f4a13f1c8",
      "title": "Database & .NET Core Assessment",
      "subjectName": "Database & .NET Fundamentals",
      "scheduledStartUtc": "2026-12-15T06:00:00Z",
      "scheduledEndUtc": "2026-12-15T10:00:00Z",
      "isPublished": true,
      "resultsPublished": true,
      "assignedCount": 2,
      "attemptedCount": 1,
      "passedCount": 1,
      "failedCount": 0,
      "totalActivityEvents": 5
    }
  ]
}
```
