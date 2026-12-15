# <img src="frontend/public/favicon.svg" alt="ExamSphere Logo" width="28" height="28" /> ExamSphere — Online Examination & Monitoring System

ExamSphere is a full-stack online examination, automatic MCQ evaluation, and browser-activity review platform built with **.NET 10 ASP.NET Core Web API**, **PostgreSQL 18 + Entity Framework Core 10**, and **React 19 + TypeScript + Vite**. It supports three role-isolated portals (**Administrator**, **Examiner**, and **Student**) with server-authoritative UTC exam windows, automatic deadline finalization, configurable proctoring strictness, and student self-registration.

**Documentation & API Suite:**
- [API Documentation](docs/API-DOCUMENTATION.md)
- [Database Schema & ER Diagram](docs/ER-DIAGRAM.md)
- [Architecture Specification](docs/ARCHITECTURE.md)
- [Local Setup & Cloud Hosting Guide](docs/HOW-TO-RUN.md)
- [Postman Collection v2.1](docs/ExamSphere.postman_collection.json)

---

## 1. Problem Statement

Educational institutions and technical assessment teams need an online examination platform that prevents client-side timer tampering, keeps answer keys isolated from test-takers, recovers cleanly from browser refreshes or network interruptions, and records integrity review signals without fragile client-only enforcement.

ExamSphere solves these challenges by:
- Enforcing role-based access control (**Admin**, **Examiner**, **Student**) with active-account database checks on every JWT-authenticated request.
- Validating examination start/end windows and per-attempt deadlines strictly using server UTC timestamps, backed by dual-layer (lazy request-time + 15-second `BackgroundService`) auto-finalization.
- Separating admin/examiner DTOs from student attempt DTOs so `IsCorrect` and answer explanations never leak during active tests.
- Providing instant MCQ auto-grading, configurable auto-publish vs. manual result release, optional student question-by-question breakdown review, and best-effort browser, camera text-summary, and speech-band audio monitoring signals for post-exam review.

---

## 2. Tech Stack Used

| Layer | Technology | Purpose |
|---|---|---|
| **Backend API** | C# · `.NET 10` (`net10.0`) ASP.NET Core Web API | REST controllers, layered services, centralized error middleware, background auto-finalizer |
| **ORM & Database** | Entity Framework Core `10.0.0` · `Npgsql.EntityFrameworkCore.PostgreSQL` · PostgreSQL 18 | Relational persistence across 11 tables, EF migrations, transactional row locking (`FOR UPDATE`) |
| **Auth & Security** | `Microsoft.AspNetCore.Authentication.JwtBearer` `10.0.0` · ASP.NET Identity `PasswordHasher<User>` | HS256 JWT authentication, salted password hashing, role + ownership RBAC |
| **Frontend** | React `19.3` · TypeScript · Vite `8.4` · Axios · React Router `7` | Role-scoped SPA with left-sidebar navigation, local-timezone rendering, and `F5` attempt recovery |
| **Client Proctoring** | Browser DOM Events · `@mediapipe/tasks-vision` · Web Audio API | Best-effort tab/focus/fullscreen/clipboard tracking, local face-count text summaries, speech detection |
| **API Docs & Testing** | Swashbuckle OpenAPI / Swagger UI `10.1.0` · Postman Collection v2.1 | Interactive OpenAPI explorer and automated positive/negative verification suite |

### Architecture Overview

```text
React 19 SPA (Vite + Axios + ProtectedRoute + useExamMonitor / useCameraMonitor / useAudioMonitor)
  │  HTTPS / JSON + Authorization: Bearer <JWT>
  ▼
ASP.NET Core .NET 10 Pipeline (backend/Program.cs)
  ├─ ExceptionHandlingMiddleware   ──▶ Uniform { statusCode, message, errors } JSON (400/401/403/404/409/500)
  ├─ CORS ("AllowFrontend")        ──▶ ALLOWED_ORIGINS + local dev origins
  ├─ JWT Bearer + OnTokenValidated ──▶ Validates signature, expiry & live User.IsActive in PostgreSQL
  ├─ Thin Controllers              ──▶ Route binding, role checks, claim extraction, GET /health
  ├─ Domain Services (Scoped)      ──▶ UTC window rules, Examiner ownership checks, FOR UPDATE grading tx
  └─ ExamAutoFinalizerService      ──▶ 15s PeriodicTimer background sweeper finalizing expired attempts
        │
        ▼
AppDbContext (EF Core 10 + Npgsql) ──▶ PostgreSQL (11 normalized tables, string enums, UTC timestamps)
```

- **Strict DTO Isolation:** Student attempt endpoints return `QuestionStudentDto` (no `IsCorrect` or `Explanation`), and `GET /api/results/my/{examId}` stays blocked (`403`) unless both `ResultsPublished` and `AllowAnswerReview` are enabled.
- **Authoritative UTC & Dual-Layer Auto-Finalization:** Effective deadlines (`min(StartedAt + Duration, EndTimeUtc)`) are enforced server-side both lazily on API requests and proactively every 15 seconds by `ExamAutoFinalizerService` inside a PostgreSQL row-locked (`FOR UPDATE`) transaction.
- **Zero-Media Privacy Proctoring:** Camera face checks (`@mediapipe/tasks-vision`) and speech-band audio energy checks run locally in the browser; only plain-text event summaries (`<= 500` chars) are stored, while image/video blobs and `base64` payloads are rejected (`400`).

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the complete architecture specification.

---

## 3. Demo Credentials

Seeded automatically on startup by [`DbSeeder.cs`](backend/Data/DbSeeder.cs):

| Role | Email | Password | Capabilities |
|---|---|---|---|
| **Administrator** (`Admin`) | `admin@examsphere.dev` | `Admin@12345` | Full user CRUD & deactivation, global dashboard metrics, all subjects, MCQs, exams, results, and monitoring logs |
| **Examiner** | `examiner@examsphere.dev` | `Examiner@12345` | Create/manage subjects & 4-option MCQs, schedule & publish own exams, configure strictness/review toggles, assign students, review results/logs |
| **Student 1** | `student1@examsphere.dev` | `Student@12345` | Take assigned active exams, save/clear answers, submit attempts, and view published results & question breakdowns |
| **Student 2** | `student2@examsphere.dev` | `Student@12345` | Take assigned active exams, save/clear answers, submit attempts, and view published results & question breakdowns |

*(Students can also self-register via `/register` / `POST /api/auth/register`.)*

---

## 4. Installation Steps

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.405` or newer; [`global.json`](global.json) uses `latestFeature` roll-forward — if you have an earlier `.NET 10.0.x` SDK installed, update `version` in `global.json` to match `dotnet --version`)
- [PostgreSQL](https://www.postgresql.org/) `14+` (tested on PostgreSQL 18) running locally on `localhost:5432`
- [Node.js](https://nodejs.org/) `20+` (or `22+`) & `npm`
- *(Optional)* EF Core CLI if you want to run migrations manually:
  ```bash
  dotnet tool install --global dotnet-ef --version 10.0.0
  ```

### Step-by-Step Local Setup

1. **Clone the repository:**
   ```bash
   git clone https://github.com/PriyanshuRaj2077/RST_DevSprint_PriyanshuRaj.git
   cd RST_DevSprint_PriyanshuRaj
   ```

2. **Create the local PostgreSQL database (`examsphere`):**
   ```bash
   psql -h localhost -p 5432 -U postgres -c "CREATE DATABASE examsphere;"
   ```
   *(Or create an empty database named `examsphere` using pgAdmin.)*

3. **Configure the backend (choose Option A or Option B):**
   > **Note:** ASP.NET Core does **not** auto-load `.env` files. Use `backend/appsettings.Development.json` (recommended) or export shell environment variables matching [`backend-env-example.env`](backend-env-example.env) / [`backend/.env.example`](backend/.env.example).

   - **Option A — `backend/appsettings.Development.json` (Recommended, gitignored):**
     Create `backend/appsettings.Development.json` and replace `<YOUR_POSTGRES_PASSWORD>` with your local PostgreSQL password:
     ```json
     {
       "ConnectionStrings": {
         "DefaultConnection": "Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<YOUR_POSTGRES_PASSWORD>"
       },
       "Jwt": {
         "Secret": "replace-with-a-local-dev-jwt-secret-at-least-32-chars",
         "Issuer": "ExamSphere.Api",
         "Audience": "ExamSphere.Client",
         "ExpirationMinutes": 120
       }
     }
     ```
   - **Option B — Shell environment variables:**
     ```powershell
     # PowerShell
     $env:DATABASE_CONNECTION_STRING="Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<YOUR_POSTGRES_PASSWORD>"
     $env:JWT_SECRET="replace-with-a-local-dev-jwt-secret-at-least-32-chars"
     ```
     ```bash
     # Bash / macOS / Linux
     export DATABASE_CONNECTION_STRING="Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=<YOUR_POSTGRES_PASSWORD>"
     export JWT_SECRET="replace-with-a-local-dev-jwt-secret-at-least-32-chars"
     ```

4. **Configure the frontend (optional for default localhost):**
   - By default, the frontend connects to `http://localhost:5000`.
   - If you want to customize the API URL, copy [`frontend/.env.example`](frontend/.env.example) (or [`frontend-env-example.env`](frontend-env-example.env)) to `frontend/.env`:
     ```env
     VITE_API_URL=http://localhost:5000
     ```

5. **Run the backend (Terminal 1):**
   ```bash
   dotnet restore backend/ExamSphere.Api.csproj
   dotnet ef database update --project backend/ExamSphere.Api.csproj
   dotnet run --project backend/ExamSphere.Api.csproj --urls http://localhost:5000
   ```
   *(Note: Startup also runs EF Core migrations automatically and seeds the demo users/exam in [`DbSeeder.cs`](backend/Data/DbSeeder.cs).)*
   - Backend API: `http://localhost:5000`
   - Health check: `http://localhost:5000/health`
   - Swagger UI: `http://localhost:5000/swagger/index.html`

6. **Run the frontend (Terminal 2 — keep Terminal 1 running):**
   ```bash
   cd frontend
   npm install
   npm run dev -- --port 5173
   ```
   - Open `http://localhost:5173` in your browser and sign in with any Demo Account above (or use the one-click Demo Accounts fill cards on the login screen).

For full environment variable reference, cloud hosting (Neon + Render + Cloudflare/Vercel), and troubleshooting tips, see [docs/HOW-TO-RUN.md](docs/HOW-TO-RUN.md).

---

## 5. API Endpoints

Protected endpoints require the HTTP header:
```http
Authorization: Bearer <jwt_token>
```

| Group | Endpoints | Access |
|---|---|---|
| **Authentication** | `POST /api/auth/login`, `POST /api/auth/register`, `GET /api/auth/me` | Public / Authenticated |
| **Users** | `GET /api/users`, `POST /api/users`, `PUT /api/users/{id}`, `PATCH /api/users/{id}/deactivate` | `Admin` |
| **Subjects** | `GET /api/subjects`, `POST /api/subjects`, `PUT /api/subjects/{id}`, `DELETE /api/subjects/{id}` | `Admin`, `Examiner` |
| **Questions** | `GET /api/questions`, `GET /api/questions/{id}`, `POST /api/questions`, `PUT /api/questions/{id}`, `DELETE /api/questions/{id}` | `Admin`, `Examiner` |
| **Examinations** | `GET /api/exams`, `GET /api/exams/students`, `GET /api/exams/{id}`, `POST /api/exams`, `PUT /api/exams/{id}`, `PATCH /api/exams/{id}/publish`, `PATCH /api/exams/{id}/publish-results`, `PATCH /api/exams/{id}/answer-review`, `PATCH /api/exams/{id}/proctoring`, `POST /api/exams/{id}/assign` | `Admin`, `Examiner` |
| **Student Exams & Attempts** | `GET /api/student/exams`, `POST /api/attempts/start/{examId}`, `GET /api/attempts/{attemptId}/state`, `POST /api/attempts/{attemptId}/submit` | `Student` |
| **Answers** | `PUT /api/attempts/{attemptId}/answers` | `Student` |
| **Results** | `GET /api/results/my`, `GET /api/results/my/{examId}`, `GET /api/results/exam/{examId}` | `Student` / `Admin`, `Examiner` |
| **Monitoring & Dashboard** | `POST /api/monitoring/events`, `GET /api/monitoring/exam/{examId}`, `GET /api/monitoring/exam/{examId}/student/{studentId}`, `GET /api/dashboard/summary` | `Student` / `Admin`, `Examiner` |
| **Health** | `GET /health` | Public |

### Sample Login Request & Response (`POST /api/auth/login`)
Request:
```json
{
  "email": "student1@examsphere.dev",
  "password": "Student@12345"
}
```
Response (`200 OK`):
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAtUtc": "2026-12-15T12:30:00Z",
  "user": {
    "id": "fa45c25c-da6f-4cc0-b9b5-854ce9c362a6",
    "fullName": "Aarav Sharma",
    "email": "student1@examsphere.dev",
    "role": "Student"
  }
}
```

### Sample Start/Resume Attempt Response (`POST /api/attempts/start/{examId}`)
```json
{
  "attemptId": "42397d76-5b53-4353-9d58-a2766af890b5",
  "examId": "eb031a3a-8861-49ca-bd1f-8e813e0990b2",
  "examTitle": "Database & .NET Core Assessment",
  "status": "InProgress",
  "effectiveDeadlineUtc": "2026-12-15T07:05:18Z",
  "serverUtcNow": "2026-12-15T06:35:18Z",
  "remainingSeconds": 1800,
  "violationCount": 0,
  "questions": [
    {
      "id": "c4b5f6f7-2b22-42b0-9f89-3bc22171f2f4",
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

Full request/response schemas and error specifications: [docs/API-DOCUMENTATION.md](docs/API-DOCUMENTATION.md) · Automated test suite: [docs/ExamSphere.postman_collection.json](docs/ExamSphere.postman_collection.json).

---

## 6. Screenshots

### Login & Registration Entry
![ExamSphere Login Screen](docs/screenshots/login.png)
Role-agnostic institutional sign-in screen with Student self-registration navigation (`/register`).

### Admin Platform Overview Dashboard
![ExamSphere Admin Dashboard](docs/screenshots/dashboard.png)
Administrator portal displaying live user counts, examination windows, browser/audio/camera monitoring signal totals, and exam participation outcomes.

### Examination Scheduler & Proctoring Configuration
![ExamSphere Examination Builder](docs/screenshots/exam-builder.png)
Admin/Examiner exam scheduling interface with local-to-UTC window inputs, auto-publish and answer-review toggles, and granular proctoring strictness presets.

### Student Examination Portal
![ExamSphere Student Examinations Portal](docs/screenshots/student-exam.png)
Student portal listing assigned examinations with local-timezone schedule windows, proctoring policy badges, completion badges, and server-gated launch actions.

### Examiner Results & Activity Review
![ExamSphere Monitoring & Results Review](docs/screenshots/monitoring-review.png)
Examiner review console displaying student scores, best-effort monitoring notice, and clickable per-student browser, audio, and camera activity summaries.

---

## 7. Database Schema

ExamSphere uses **11 normalized PostgreSQL tables** managed across 4 EF Core migrations (`uuid` primary keys, string-converted enums, `timestamp with time zone` UTC columns, `Cascade` delete only on `Question -> QuestionOptions` and `Examination -> ExamQuestions`, and `Restrict` delete rules elsewhere):

- `Users` — accounts, salted password hashes, `Admin`/`Examiner`/`Student` roles, and active flag (`UNIQUE Email`)
- `Subjects` — subject catalog (`UNIQUE Name`)
- `Questions` — subject-linked MCQs with difficulty (`Easy`/`Medium`/`Hard`), marks, and explanations
- `QuestionOptions` — 4 ordered options per MCQ with `IsCorrect` kept strictly server-side during attempts
- `Examinations` — UTC start/end windows, optional duration, passing/total marks, `IsPublished`, `ResultsPublished`, `AllowAnswerReview`, and 7 proctoring policy columns
- `ExamQuestions` — ordered composite join `(ExamId, QuestionId)` linking questions to exams
- `ExamAssignments` — student-to-exam assignment records (`UNIQUE (ExamId, StudentId)`)
- `ExamAttempts` — per-student attempt tracking (`UNIQUE (ExamId, StudentId)`), server `ExpiresAt` deadline, and `Status`
- `StudentAnswers` — idempotent answer persistence supporting option selection or clearing (`UNIQUE (AttemptId, QuestionId)`)
- `ExamResults` — transactional evaluation results (`UNIQUE AttemptId`), scores, percentage, and pass/fail outcome
- `ExamActivityLogs` — server-timestamped browser, Web Audio, and camera text-summary logs (`Details` max 500 chars; indexed on `(ExamId, StudentId, OccurredAt)`)

Full Mermaid ER diagram and column specifications: [docs/ER-DIAGRAM.md](docs/ER-DIAGRAM.md).

---

## 8. Future Improvements

- Subjective, short-answer, and automated code-execution question types with rubric-assisted Examiner grading
- Per-student question order randomization and option shuffling seeded deterministically per attempt
- Batch CSV / Excel student enrollment and exportable PDF/CSV scorecards and audit reports
- Redis distributed caching and API rate limiting for large concurrent cohorts
- Real-time SignalR proctor dashboard streaming active attempt heartbeats and live integrity alerts

> **Monitoring Note:** Client-side browser, Web Audio (`AudioNoiseDetected`), and local MediaPipe camera signals (`TabSwitch`, `WindowBlur`, `FullscreenExit`, `CopyPaste`, `ContextMenu`, `Camera*`) serve strictly as **best-effort review indicators** rather than absolute cheat prevention; no audio or image blobs are ever stored or uploaded.
