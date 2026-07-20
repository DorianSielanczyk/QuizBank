# QuizBank

> This application was built using the **Claude Fable 5** model, to test it and to create
> something useful for everyday use.

## Description

A personal question bank for interview practice, with adaptive multiple-choice testing. You add
a question and the correct answer; an LLM (Groq) generates wrong answers in the background and
checks them twice before saving. Tests work as a repeat loop inside one session — questions you
answer wrong come back in random order until you answer all of them correctly. The app supports
both single-choice and multi-select questions, and the AI also checks the answers you type in and
flags possible mistakes.

## Technologies

- Backend: ASP.NET Core Web API (.NET 8, C# 12), Entity Framework Core + Npgsql
- Database: PostgreSQL 16
- Frontend: React + Vite (TypeScript)
- LLM: Groq API (`llama-3.3-70b-versatile` + `openai/gpt-oss-120b`)
- No login — this is a single-user tool, with no user accounts.

## Installation

### Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download) (or newer)
- [Node.js LTS](https://nodejs.org)
- PostgreSQL 16 (`winget install PostgreSQL.PostgreSQL.16` on Windows, or `docker compose up -d`
  using the included [docker-compose.yml](docker-compose.yml)) — the app expects login
  `postgres`/`postgres` on `localhost:5432` by default
- A Groq API key (free, no credit card needed): https://console.groq.com

### Configuration

If your PostgreSQL login is different, update `ConnectionStrings:QuizDb` in
`backend/QuizBank.Api/appsettings.json`. Set the Groq key using user-secrets (never commit it):

```powershell
cd backend/QuizBank.Api
dotnet user-secrets set "Groq:ApiKey" "gsk_your_key_here"
```

### Running the app

```powershell
# Terminal 1 — backend (creates the database and tables automatically on first run)
cd backend/QuizBank.Api
dotnet run

# Terminal 2 — frontend
cd frontend
npm install
npm run dev
```

Open **http://localhost:5173**. The backend listens on http://localhost:5000.

### Running with Docker Compose

Alternatively, run everything (Postgres, backend, frontend) in containers with
[docker-compose.yml](docker-compose.yml):

```powershell
# In the repo root, create a .env file with your Groq key (never commit it — it's already
# in .gitignore):
echo "GROQ_API_KEY=gsk_your_key_here" > .env

docker compose up -d --build
```

The `backend` service reads the key from the `GROQ_API_KEY` environment variable on the host
(via `.env`) — `dotnet user-secrets` has no effect here, since it's not visible inside a
container. If `.env` is missing or empty, the backend starts fine but every generation request
fails with `Groq API returned HTTP 401`.

Open **http://localhost:5173** the same as above. To apply a changed Groq key, recreate the
backend container: `docker compose up -d backend`.
