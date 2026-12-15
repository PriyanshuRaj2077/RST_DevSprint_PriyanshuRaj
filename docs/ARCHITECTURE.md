# ExamSphere Architecture Specification

## 1. Layered Backend Design

ExamSphere follows a clean, thin-controller layered architecture on **.NET 10 ASP.NET Core Web API**:

```text
HTTP Request
  -> ExceptionHandlingMiddleware (uniform { statusCode, message, errors } JSON)
  -> Cors ("AllowFrontend": ALLOWED_ORIGINS env var + local dev origins)
  -> Authentication & Authorization (JWT Bearer + OnTokenValidated IsActive DB check)
  -> Controllers (thin route binding, claim extraction, HTTP status codes) + GET /health
  -> Services (business rules, role ownership scoping, validation, transactions)
  -> AppDbContext (EF Core 10 + Npgsql PostgreSQL 18; auto-migrated & seeded on startup)
```

### Dependency Injection Registration (`backend/Program.cs`)
- `AppDbContext` (`Scoped` via `AddDbContext` + `UseNpgsql`)
- Domain Services (`Scoped`): `AuthService`, `UserService`, `SubjectService`, `QuestionService`, `ExamService`, `EvaluationService`, `AttemptService`, `ResultService`, `MonitoringService`, `DashboardService`
- Hosted Background Worker (`Singleton` hosted service): `ExamAutoFinalizerService` creating isolated `IServiceScope` instances per tick/attempt via `IServiceScopeFactory`.

---

## 2. Security, RBAC & DTO Isolation

- **Password Security:** All passwords are hashed with ASP.NET Identity `PasswordHasher<User>`. `UserResponseDto` and `AuthUserDto` explicitly omit `PasswordHash`.
- **Active Account Enforcement:** `JwtBearerEvents.OnTokenValidated` verifies in PostgreSQL (`AsNoTracking()`) that the token's user still exists and has `IsActive == true`, failing deactivated tokens immediately.
- **Role-Based Access Control:**
  - `Admin`: Full user management, global dashboard analytics, all subjects/questions/exams/results/monitoring.
  - `Examiner`: Subjects/questions authoring, plus exams/results/monitoring strictly scoped to `Examination.CreatedById == currentUserId` (`403 Forbidden` otherwise).
  - `Student`: Assigned published exams, own in-progress attempts, own activity event logging, and own published results.
- **Zero Answer-Key Leakage & Gated Answer Review (`QuestionDtos.cs`, `ResultService.cs`):**
  - `QuestionAdminDto` includes `Options[{ id, optionText, isCorrect, orderIndex }]` for Admin/Examiner endpoints only.
  - `QuestionStudentDto` includes `Options[{ id, optionText, orderIndex }]` and strictly omits `IsCorrect` and `Explanation` on all in-progress student attempt endpoints (`StudentAttemptPage` also allows option deselection via nullable `SelectedOptionId`).
  - `ResultService.GetMyResultDetailAsync` (`GET /api/results/my/{examId}`) enforces a double server-side gate: both `Exam.ResultsPublished == true` and `Exam.AllowAnswerReview == true` must hold (`403 Forbidden` otherwise) before exposing `Correct`/`Wrong`/`Unanswered` question statuses, chosen vs. correct options, and explanations.

---

## 3. Server-Side UTC Time Policy

- All persisted timestamps use `DateTime.UtcNow` stored in PostgreSQL `timestamp with time zone`.
- Frontend scheduling forms (`ExamsManagePage`) convert browser `datetime-local` inputs to UTC ISO-8601 strings (`new Date(val).toISOString()`) and format returned UTC timestamps in the user's local timezone (`toLocaleString()`).
- On `POST /api/attempts/start/{examId}`, the server computes:
  ```csharp
  var durationEnd = exam.DurationMinutes > 0 ? now.AddMinutes(exam.DurationMinutes) : exam.EndTimeUtc;
  var effectiveDeadline = durationEnd < exam.EndTimeUtc ? durationEnd : exam.EndTimeUtc;
  ```
- The student countdown (`StudentAttemptPage`) computes `serverOffsetMs = Date.parse(serverUtcNow) - Date.now()` to stay synchronized with server UTC time even if the client system clock drifts.

---

## 4. Dual-Layer Auto-Finalization & Concurrency Safety

Expired attempts are finalized through two complementary layers calling `EvaluationService.FinalizeAndEvaluateAsync`:

1. **Lazy Guard (Request-Time):** `GET /api/attempts/{attemptId}/state`, `PUT /api/attempts/{attemptId}/answers`, and `POST /api/attempts/start/{examId}` check `DateTime.UtcNow >= attempt.ExpiresAt` and immediately finalize expired attempts before responding.
2. **Background Sweeper (`ExamAutoFinalizerService`):** A `PeriodicTimer` running every 15 seconds scans `ExamAttempts` where `Status == InProgress && ExpiresAt <= DateTime.UtcNow` and finalizes them even if the student closed the browser.
3. **PostgreSQL Row-Lock & Transaction Safety:**
   - `FinalizeAndEvaluateAsync` opens a database transaction and executes `SELECT 1 FROM "ExamAttempts" WHERE "Id" = {attemptId} FOR UPDATE`.
   - Concurrent background and user requests serialize cleanly: auto-finalization returns the existing `ExamResult` idempotently when already finalized, while manual resubmission throws `ConflictException` (`409`).

---

## 5. Best-Effort Browser & Local Camera Monitoring Design

- `useExamMonitor` attaches listeners while `attempt.status === "InProgress"` based on the exam's proctoring configuration (`StrictnessLevel`: `Relaxed|Standard|Hardest|Custom`, `FullscreenPolicy`: `Off|WarnOnly|HardLock`, `TrackTabSwitch`, `BlockCopyPaste`, `MaxViolationsBeforeAutoSubmit`).
- `useCameraMonitor` runs `@mediapipe/tasks-vision` (BlazeFace local face detector) completely in the student's browser when `EnableCameraMonitoring == true`.
- **Zero-Media Privacy Rule:** Video frames and base64 image payloads are **never** uploaded or stored. Only plain-text summaries (`<= 500` chars) with `Source = "Camera"` and `IsViolation` (`false` for `CameraSummary` heartbeats, `true` for camera alerts) are saved to `ExamActivityLogs`.
- The server stamps `OccurredAt = DateTime.UtcNow`, rejects any `data:image/`, `data:video/`, or `;base64,` payload with `400 Bad Request`, and auto-finalizes attempts via `EvaluationService.FinalizeAndEvaluateAsync` if `MaxViolationsBeforeAutoSubmit` is reached.
- **Explicit Disclaimer:** Browser and camera monitoring relies on standard Web APIs and is **best-effort only** — surfaced in API responses and the Examiner review UI as review signals rather than cryptographic proof of misconduct.
