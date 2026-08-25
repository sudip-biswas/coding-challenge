# Fan Events — task runner. Run `just` on its own to list everything.
# Install just: https://github.com/casey/just (scoop install just / brew install just)

# Recipes get the repository-root .env, the same file the app and Docker read.
set dotenv-load := true

api_dir := "backend/FanEvents.Api"
test_dir := "backend/FanEvents.Api.Tests"
web_dir := "frontend"

# List the available recipes
default:
    @just --list

# ─── Setup ───────────────────────────────────────────────────────────────────

# First run on a fresh clone: .env, database, frontend dependencies
setup: env-init web-install db-up
    @echo ""
    @echo "Ready. Open two terminals: 'just api' and 'just web'."

# Create .env from the template (leaves an existing .env alone)
env-init:
    #!/usr/bin/env sh
    if [ -f .env ]; then
        echo ".env already exists — leaving it alone."
    else
        cp .env.example .env
        echo "Created .env from .env.example."
    fi

# ─── Database ────────────────────────────────────────────────────────────────

# Start Postgres in the background
db-up:
    docker compose up -d
    docker compose ps

# Stop Postgres, keeping its data
db-down:
    docker compose down

# Throw the database away and re-seed it from backend/seed.sql
db-reset:
    docker compose down -v
    docker compose up -d

# Follow the database logs
db-logs:
    docker compose logs -f db

# Open a psql prompt inside the container
psql:
    docker compose exec db psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"

# ─── Backend ─────────────────────────────────────────────────────────────────

# Compile the API
api-build:
    dotnet build {{api_dir}}

# Run the API (applies pending migrations on startup)
api:
    dotnet run --project {{api_dir}}

# Run the API, restarting on file changes
api-watch:
    dotnet watch --project {{api_dir}} run

# ─── Tests ───────────────────────────────────────────────────────────────────

# Run the whole backend suite (needs the database up)
test:
    dotnet test {{test_dir}}

# Run tests matching a filter, e.g. just test-only Concurrent
test-only filter:
    dotnet test {{test_dir}} --filter {{filter}}

# ─── Frontend ────────────────────────────────────────────────────────────────

# Install frontend dependencies
web-install:
    npm --prefix {{web_dir}} install

# Serve the Angular app on http://localhost:4200
web:
    npm --prefix {{web_dir}} start

# Production build of the Angular app
web-build:
    npm --prefix {{web_dir}} run build

# Run the frontend unit tests once, headless
web-test:
    npm --prefix {{web_dir}} test

# Run the frontend tests and re-run them on every change
web-test-watch:
    npm --prefix {{web_dir}} run test:watch

# Regenerate frontend/src/environments/environment.ts from .env
web-env:
    npm --prefix {{web_dir}} run env

# ─── Everything ──────────────────────────────────────────────────────────────

# Build both halves
build: api-build web-build

# What CI would run: build and test both halves
check: api-build test web-test web-build

# Remove build output
clean:
    dotnet clean {{api_dir}}
    dotnet clean {{test_dir}}
    rm -rf {{web_dir}}/dist {{web_dir}}/.angular
