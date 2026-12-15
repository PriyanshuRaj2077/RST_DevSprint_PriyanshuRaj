# ExamSphere — Online Examination & Monitoring System

ExamSphere is a full-stack online examination, auto-grading, and browser-activity review platform built with **.NET 10 ASP.NET Core Web API**, **PostgreSQL 18 + EF Core**, and **React + TypeScript + Vite**.

---

## 1. Problem Statement

Educational institutions and technical assessment teams need an online examination platform that prevents client-side timer tampering, isolates answer keys from test-takers, recovers cleanly from browser refreshes or network drops, and surfaces exam integrity signals without fragile client-only enforcement.

ExamSphere solves this by enforcing UTC examination windows and per-attempt deadlines on the server, persisting every answer atomically in PostgreSQL, running a dual-layer (lazy + `BackgroundService`) auto-finalizer, supporting per-exam strictness controls (`Relaxed`, `Standard`, `Hardest`, `Custom`, `HardLock` fullscreen, max-violation auto-submit), and capturing best-effort browser + local in-browser camera text-summary signals (`<= 500` chars plain text only; zero image/video uploads).

> **Monitoring Note:** Browser activity and local camera face-detection monitoring are **best-effort only** and provide review signals for Examiners and Administrators rather than cryptographic proctoring guarantees.

---

## 2. Tech Stack Used

- **Backend:** .NET 10 (`net10.0`) ASP.NET Core Web API, Entity Framework Core 10, `Npgsql.EntityFrameworkCore.PostgreSQL`
- **Database:** PostgreSQL 18 (`examsphere`, 11 normalized tables, `uuid` PKs, string-converted enums)
- **Authentication & RBAC:** JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`), ASP.NET `PasswordHasher<User>`, role-scoped policies (`Admin`, `Examiner`, `Student`)
- **Frontend:** React 19, TypeScript, Vite, Axios, React Router, `@mediapipe/tasks-vision` (local in-browser BlazeFace text-summary detector), left-sidebar UI styled with `DESIGN.md` tokens
- **API Tooling:** Swashbuckle OpenAPI / Swagger UI (`10.1.0`) & Postman Collection v2.1 (`docs/ExamSphere.postman_collection.json`)

---

## 3. Demo Credentials

Seeded automatically on first startup by `DbSeeder`:

| Role | Email | Password | Capabilities |
|---|---|---|---|
| **Admin** | `admin@examsphere.dev` | `Admin@12345` | Manage users, global dashboard, all subjects/questions/exams/reviews |
| **Examiner** | `examiner@examsphere.dev` | `Examiner@12345` | Manage subjects/MCQs, schedule own exams, assign students, review results/logs |
| **Student 1** | `student1@examsphere.dev` | `Student@12345` | Take assigned published exams, auto-save answers, view published results |
| **Student 2** | `student2@examsphere.dev` | `Student@12345` | Take assigned published exams, auto-save answers, view published results |

---

## 4. Installation Steps

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`global.json` pins `10.0.405`) + `dotnet-ef` (`10.0.0`)
- [PostgreSQL 18](https://www.postgresql.org/) running locally on port `5432`
- [Node.js 20+](https://nodejs.org/) & `npm`

### 1) Create PostgreSQL Database
```bash
psql -h localhost -p 5432 -U postgres -c "CREATE DATABASE examsphere;"
```

### 2) Configure Environment
Copy [`backend/.env.example`](./backend/.env.example) / [`backend-env-example.env`](./backend-env-example.env) and create `backend/appsettings.Development.json` (gitignored) with your PostgreSQL connection string and a 32+ character JWT secret. See [docs/HOW-TO-RUN.md](./docs/HOW-TO-RUN.md) for the full configuration snippet.

### 3) Apply Migrations & Run Backend
```bash
dotnet restore backend/ExamSphere.Api.csproj
dotnet ef database update --project backend/ExamSphere.Api.csproj
dotnet run --project backend/ExamSphere.Api.csproj --urls http://localhost:5000
```
Swagger UI: `http://localhost:5000/swagger/index.html`

### 4) Run Frontend
```bash
cd frontend
npm install
npm run dev -- --port 5173
```
Web UI: `http://localhost:5173`

---

## 5. API Endpoints

All endpoints return uniform error JSON `{ "statusCode", "message", "errors" }` via `ExceptionHandlingMiddleware`. See the complete specification in [docs/API-DOCUMENTATION.md](./docs/API-DOCUMENTATION.md) and the executable suite in [docs/ExamSphere.postman_collection.json](./docs/ExamSphere.postman_collection.json).

| Group | Endpoints | Access |
|---|---|---|
| **Authentication** | `POST /api/auth/login`, `GET /api/auth/me` | Public / Authenticated |
| **Users** | `GET /api/users`, `POST /api/users`, `PUT /api/users/{id}`, `PATCH /api/users/{id}/deactivate` | `Admin` |
| **Subjects** | `GET /api/subjects`, `POST /api/subjects`, `PUT /api/subjects/{id}`, `DELETE /api/subjects/{id}` | `Admin`, `Examiner` |
| **Questions** | `GET /api/questions`, `GET /api/questions/{id}`, `POST /api/questions`, `PUT /api/questions/{id}`, `DELETE /api/questions/{id}` | `Admin`, `Examiner` |
| **Examinations** | `GET /api/exams`, `GET /api/exams/students`, `GET /api/exams/{id}`, `POST /api/exams`, `PUT /api/exams/{id}`, `PATCH /api/exams/{id}/publish`, `PATCH /api/exams/{id}/publish-results`, `PATCH /api/exams/{id}/answer-review`, `PATCH /api/exams/{id}/proctoring`, `POST /api/exams/{id}/assign` | `Admin`, `Examiner` |
| **Attempts & Answers** | `GET /api/student/exams`, `POST /api/attempts/start/{examId}`, `GET /api/attempts/{attemptId}/state`, `PUT /api/attempts/{attemptId}/answers`, `POST /api/attempts/{attemptId}/submit` | `Student` |
| **Results** | `GET /api/results/my`, `GET /api/results/my/{examId}`, `GET /api/results/exam/{examId}` | `Student` / `Admin`, `Examiner` |
| **Monitoring & Dashboard** | `POST /api/monitoring/events`, `GET /api/monitoring/exam/{examId}`, `GET /api/monitoring/exam/{examId}/student/{studentId}`, `GET /api/dashboard/summary`, `GET /health` | `Student` / `Admin`, `Examiner` / Public |

---

## 6. Screenshots

UI screenshots (stored under `docs/screenshots/`):

- **Login & Demo Accounts:** [docs/screenshots/login.png](./docs/screenshots/login.png)
- **Admin / Examiner Dashboard:** [docs/screenshots/dashboard.png](./docs/screenshots/dashboard.png)
- **MCQ & Exam Builder:** [docs/screenshots/exam-builder.png](./docs/screenshots/exam-builder.png)
- **Student Exam Workspace & Timer:** [docs/screenshots/student-exam.png](./docs/screenshots/student-exam.png)
- **Results & Monitoring Review:** [docs/screenshots/monitoring-review.png](./docs/screenshots/monitoring-review.png)

---

## 7. Database Schema

ExamSphere uses **11 normalized PostgreSQL tables** (managed via 4 EF Core migrations) with `uuid` primary keys, string-stored enums, unique composite constraints, per-exam strictness/answer-review controls (`AllowAnswerReview`), and `DeleteBehavior.Restrict` across user and cross-aggregate foreign keys (`Cascade` only on `Question -> QuestionOptions` and `Examination -> ExamQuestions`):

`Users` · `Subjects` · `Questions` · `QuestionOptions` · `Examinations` · `ExamQuestions` · `ExamAssignments` · `ExamAttempts` · `StudentAnswers` · `ExamResults` · `ExamActivityLogs`

Full Mermaid ER diagram and column specifications: [docs/ER-DIAGRAM.md](./docs/ER-DIAGRAM.md)
Architecture & concurrency documentation: [docs/ARCHITECTURE.md](./docs/ARCHITECTURE.md)

---

## 8. Future Improvements

- Automated unit & integration test suite (`xUnit` + Testcontainers for PostgreSQL)
- Support for descriptive/subjective questions with rubric-based Examiner manual grading
- Question randomization / per-student option shuffling seeded deterministically per attempt
- Exportable CSV/PDF scorecards and audit reports for Examiners
- Optional SignalR live proctoring dashboard for real-time active attempt status
