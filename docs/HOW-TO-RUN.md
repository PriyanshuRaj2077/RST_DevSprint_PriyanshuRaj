# How to Run ExamSphere Locally

## 1. Prerequisites
- **.NET 10 SDK** (`10.0.x` — pinned in [`global.json`](../global.json))
- **EF Core CLI (`dotnet-ef` `10.0.0`):**
  ```bash
  dotnet tool install --global dotnet-ef --version 10.0.0
  ```
- **PostgreSQL 18** (running locally on `localhost:5432`)
- **Node.js 20+ & npm**

---

## 2. Database Setup (PostgreSQL)

Ensure the `examsphere` database exists locally:
```bash
psql -h localhost -p 5432 -U postgres -c "CREATE DATABASE examsphere;"
```

---

## 3. Environment & Configuration

Example templates are committed at:
- [`backend-env-example.env`](../backend-env-example.env) and [`backend/.env.example`](../backend/.env.example)
- [`frontend-env-example.env`](../frontend-env-example.env) and [`frontend/.env.example`](../frontend/.env.example)

Create `backend/appsettings.Development.json` (already gitignored) with your PostgreSQL credentials and a 32+ character JWT secret:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=examsphere;Username=postgres;Password=YOUR_POSTGRES_PASSWORD"
  },
  "Jwt": {
    "Secret": "REPLACE_WITH_AT_LEAST_32_CHARACTER_SECRET_KEY",
    "Issuer": "ExamSphere.Api",
    "Audience": "ExamSphere.Client",
    "ExpirationMinutes": 120
  }
}
```
*(Alternatively, set `DATABASE_CONNECTION_STRING` and `JWT_SECRET` environment variables.)*

---

## 4. Apply EF Core Migrations & Launch Backend

From the repository root:
```bash
dotnet restore backend/ExamSphere.Api.csproj
dotnet ef database update --project backend/ExamSphere.Api.csproj
dotnet run --project backend/ExamSphere.Api.csproj --urls http://localhost:5000
```
On first startup, `DbSeeder.SeedAsync` idempotently seeds:
- 4 demo accounts (`Admin`, `Examiner`, `Student 1`, `Student 2`)
- 1 Subject (`"Database & .NET Fundamentals"`)
- 5 MCQs (4 options each, 2 marks each)
- 1 active published Examination (`"Database & .NET Core Assessment"`) assigned to both demo students.

Open Swagger UI at: `http://localhost:5000/swagger/index.html`

---

## 5. Launch Frontend (React + Vite)

In a second terminal from the repository root:
```bash
cd frontend
npm install
npm run dev -- --port 5173
```
Open the web app at: `http://localhost:5173`

---

## 6. Importing the Postman Collection

1. Open Postman and click **Import**.
2. Select [`docs/ExamSphere.postman_collection.json`](./ExamSphere.postman_collection.json).
3. Ensure `baseUrl` is `http://localhost:5000`.
4. Run requests in **1. Authentication** (`Login as Admin`, `Login as Examiner`, `Login as Student 1`) first so `adminToken`, `examinerToken`, and `studentToken` populate automatically, or run folders sequentially using **Collection Runner**.

---

## 7. Troubleshooting

- **`.NET SDK version mismatch (`.NET 11` installed alongside `.NET 10`):** Verify `dotnet --version` inside the repo root prints `10.0.405` (controlled by `global.json`).
- **PostgreSQL `fe_sendauth` / password error:** Verify `Password` in `backend/appsettings.Development.json` or `DATABASE_CONNECTION_STRING` matches your local `postgres` user.
- **CORS error on frontend requests:** Ensure backend runs on `http://localhost:5000` and frontend runs on `http://localhost:5173` or `http://localhost:3000` (or set `ALLOWED_ORIGINS` to your deployed frontend URL).
- **`dotnet ef` not found:** Add `%USERPROFILE%\.dotnet\tools` (Windows) or `$HOME/.dotnet/tools` (Linux/macOS) to `PATH`.

---

## 8. Free Cloud Deployment (Neon + Render + Cloudflare / Vercel)

ExamSphere runs at **$0/month** across three free tiers:

1. **PostgreSQL Database (`Neon`):**
   - Create a free project at [neon.tech](https://neon.tech/) and copy its connection string (`postgresql://...`).
2. **Backend `.NET 10` API (`Render`):**
   - Create a **New Blueprint** or **Web Service (Docker)** linked to this repository (`render.yaml` and `backend/Dockerfile` are included).
   - Set environment variables:
     - `DATABASE_CONNECTION_STRING`: your Neon `postgresql://...` connection string (auto-normalized for Npgsql, and EF Core automatically migrates and seeds on first startup).
     - `JWT_SECRET`: auto-generated or any 32+ char secret.
     - `ALLOWED_ORIGINS`: your deployed frontend URL (e.g., `https://examsphere.priyanshuraj2077.workers.dev`).
     - `ENABLE_SWAGGER`: `true` (optional).
3. **Frontend SPA (`Cloudflare Workers Assets` or `Vercel`):**
   - **Cloudflare Workers (`wrangler.jsonc` at repo root):** Set Build command `npm --prefix frontend ci && npm --prefix frontend run build`, Deploy command `npx wrangler deploy`, plus Build variables `VITE_API_URL` = your Render backend URL and `NODE_VERSION` = `22`.
   - **Vercel (`frontend/vercel.json`):** Set **Root Directory** = `frontend`, Build Command = `npm run build`, Output Directory = `dist`, and `VITE_API_URL` = your Render backend URL.
