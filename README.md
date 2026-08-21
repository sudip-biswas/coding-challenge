# Fan Events — Coding Challenge

**Duration:** 90 minutes
**AI tools:** Allowed and encouraged — we want to see how you use them effectively.

---

## Context

You're building a feature for a fan engagement platform. Artists can create events (already seeded in the database), and fans can RSVP to attend. Events have a capacity limit — once full, no more RSVPs should be accepted.

The backend stub and Angular frontend shell are ready for you. Your job is to implement the feature end-to-end.

---

## Tasks

### Task 1 — List events with RSVP counts (backend)

Implement `GET /api/events` in `backend/FanEvents.Api/Controllers/EventsController.cs`.

**Returns** an array of events, each including:
- All fields from the `events` table (`eventId`, `name`, `description`, `eventDate`, `maxCapacity`)
- `rsvpCount` — how many RSVPs exist for this event
- `spotsRemaining` — `maxCapacity - rsvpCount`

---

### Task 2 — Submit an RSVP (backend)

Implement `POST /api/rsvp`.

**Request body:**
```json
{ "eventId": 1, "fanName": "Alice", "email": "alice@example.com" }
```

**Rules:**
- Return `400` if any field is missing or the email is invalid.
- Return `404` if the `eventId` does not exist.
- Return `409` if the event has reached `maxCapacity`.
- Return `201` with the created RSVP on success.

> **Note:** You will need to create the `rsvps` table yourself. Think carefully about the schema — what columns do you need? Are there any constraints worth enforcing at the database level?

---

### Task 3 — List RSVPs for an event (backend)

Implement `GET /api/events/{id}/rsvps`.

- Return `404` if the event does not exist.
- Return the list of RSVPs ordered by sign-up time (newest first).

---

### Task 4 — Events UI (frontend)

Implement the events page in `frontend/src/app/components/events/`.

Each event card should show:
- Name, description, formatted date
- Spots remaining, e.g. `"12 / 200 spots taken"`
- A **"Sold out"** badge when `spotsRemaining === 0`
- An RSVP form with **Fan name** and **Email address** fields
- A loading state on the submit button while the request is in flight
- A success message after a successful RSVP (and hide/disable the form)
- An inline error message when the API returns an error (e.g. event full, invalid email)

You are free to design the UI however you like. Basic CSS is fine too.


- Prevent duplicate RSVPs from the same email address for the same event (backend + frontend feedback).
- Add a simple search/filter box on the events page (client-side filtering by name).
- Write a unit test for the capacity-check logic in the RSVP endpoint.
- Replace `any` types in the frontend service and component with proper TypeScript interfaces.


## Setup

### Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for the database)
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org/) and npm

> **Using GitHub Codespaces?** Open the repo in Codespaces — the devcontainer will install everything and start the database automatically. Skip to step 3.

### Step 1 — Start the database

```bash
docker compose up -d
```

This starts a PostgreSQL 16 container on port `5432` and runs `backend/seed.sql` automatically, which creates the `events` table and inserts 3 events.

### Step 2 — Start the backend

```bash
cd backend/FanEvents.Api
dotnet run
```

The API runs at **http://localhost:5000**. Verify it's working:
```bash
curl http://localhost:5000/api/events
# Should return 501 Not Implemented until you implement Task 1
```

### Step 3 — Start the frontend

```bash
cd frontend
npm install
npm start
```

The app runs at **http://localhost:4200**.

---

## What's provided

| File | What it is |
|---|---|
| `backend/FanEvents.Api/DAL/DatabaseHelper.cs` | Opens a `NpgsqlConnection` — inject and use inside a `using` block |
| `backend/FanEvents.Api/Controllers/EventsController.cs` | Three stubbed endpoints with TODO comments |
| `backend/FanEvents.Api/Models/Models.cs` | `Event` record + hints for models you'll need to add |
| `backend/seed.sql` | Creates the `events` table, inserts 3 events |
| `frontend/src/app/services/api.service.ts` | `HttpClient` wrapper with method stubs |
| `frontend/src/app/components/events/events.component.ts` | Component shell with injected `ApiService` and `FormBuilder` |
| `frontend/src/app/components/events/events.component.html` | Empty template with guidance comments |

---

## Notes

- The `rsvps` table does **not** exist yet — you need to create it. You can do this inline in your first query, via a migration file, or by connecting to the DB directly. Your choice.
- There is no authentication layer — keep the API simple and public.
- Don't spend time on deployment, Docker optimization, or CSS polish beyond what's needed to demonstrate the feature.
- Commit regularly with clear messages so we can see your progress.

---

## Database connection

```
Host:     localhost
Port:     5432
Database: fan_events
Username: fanuser
Password: fanpass
```

Connect with psql:
```bash
docker exec -it $(docker compose ps -q db) psql -U fanuser -d fan_events
```
