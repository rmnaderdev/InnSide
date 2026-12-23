# InnSide

**Real-time communication between hotel departments.**

InnSide gives front desk, housekeeping and maintenance teams one place to send requests, share room updates, hand off between shifts and message each other. It replaces radio calls, sticky notes and paper logbooks. It does not replace the hotel's property management system.

> **Status:** early MVP, under active development.

## What InnSide does

- **Requests between departments.** Anyone can send a request to housekeeping, maintenance or the front desk, tied to a room or area. Each department works from a live queue: Open → In progress → Done. If nobody claims an urgent one within 5 minutes, managers, the department and the sender are alerted.
- **Room updates.** Housekeeping taps an update on a room (Started, Ready, Needs maintenance), and the front desk sees it the moment it's posted. Needs maintenance turns into a maintenance request in one tap.
- **Shift log.** Notes are handed from one shift to the next. Notes marked "Must read" stay at the top until the incoming shift acknowledges them.
- **Messaging.** A channel per department, an all-staff channel and direct messages.

Everything updates live across browsers and phones.

## Tech stack

- [.NET 11](https://dotnet.microsoft.com/) with Blazor and .NET MAUI Blazor Hybrid. The web app and the mobile app share one Razor UI library.
- ASP.NET Core minimal APIs, SignalR and ASP.NET Core Identity
- Entity Framework Core with PostgreSQL
- [BullMQ](https://bullmq.io/) on Redis for background jobs
- [.NET Aspire](https://aspire.dev/) for local development: one command starts the database, Redis and the app, with a dashboard for logs and traces
- [MudBlazor](https://mudblazor.com/) components

## Project structure

```
src/
  InnSide.AppHost/      Aspire AppHost: starts PostgreSQL, Redis and the web app for local development
  InnSide.ServiceDefaults/  Shared Aspire setup: telemetry, health checks, resilience
  InnSide.Web/          ASP.NET Core host: API, SignalR hub, data, auth; serves the web app
  InnSide.Web.Client/   Blazor WebAssembly entry point
  InnSide.UI/           Shared Razor pages, components and client services
  InnSide.Contracts/    DTOs and types shared by server and clients
  InnSide.Maui/         .NET MAUI Blazor Hybrid app (Android, Windows)
tests/
  InnSide.Tests/        Integration tests
```

## Getting started

### Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) for local PostgreSQL and Redis, and the integration tests
- Optional, for the mobile app: the MAUI workload (`dotnet workload install maui`) plus an Android emulator or device

### Run the web app

```bash
git clone https://github.com/<your-username>/InnSide.git
cd InnSide
dotnet run --project src/InnSide.AppHost
```

The AppHost starts PostgreSQL and Redis in Docker, then the web app, and opens the Aspire dashboard. Open the web app from the dashboard's resource list. The first run applies migrations and seeds a demo hotel, "Lakeside Inn".

### Demo accounts

Seeded in Development and Demo only. The password for all of them is `Demo123!`, unless `Demo:Password` sets another. Set it on any site others can reach.

| Username | Department |
|---|---|
| `alex` | Front desk |
| `maria` | Housekeeping |
| `dave` | Maintenance |
| `jordan` | General manager |
| `sam` | Front desk, nights |

With `Demo:Enabled` set to `true`, the login page shows a one-tap login button for each account. With it off, five wrong passwords lock an account for five minutes.

### Run the mobile app

The Android app uses the same pages as the web app and signs in with a bearer token instead of a cookie. It's told the server's address when it's built.

**Install the latest build:** on the phone, download [innside.apk](https://github.com/rmnaderdev/InnSide/releases/download/android-latest/innside.apk) and allow the browser to install apps when asked. It uses the live site, and each push to `main` replaces it.

**Android emulator, against the web app on this machine:**

```bash
dotnet run --project src/InnSide.Web --launch-profile http     # serves http://localhost:5215
dotnet build src/InnSide.Maui -t:Run -f net11.0-android
```

The emulator reaches your machine's `localhost` at `10.0.2.2`, which is the app's default. Start the web app with its `http` profile, as above: under the AppHost it may redirect to an HTTPS port the emulator can't reach.

**A real phone:** point the app at a URL the phone can reach. That's the deployed site, or a [dev tunnel](https://learn.microsoft.com/azure/developer/dev-tunnels/) to the web app on your machine:

```bash
devtunnel host -p 5215 --allow-anonymous                       # prints https://<id>-5215.<region>.devtunnels.ms
dotnet build src/InnSide.Maui -t:Run -f net11.0-android -p:InnSideApiBaseUrl=https://<id>-5215.<region>.devtunnels.ms/
```

**Push notifications** need `src/InnSide.Maui/google-services.json`, from a [Firebase](https://console.firebase.google.com/) project with an Android app named `com.innside.app`. It isn't in the repo. Without it, the app builds and works, but gets no notifications.

### Run the tests

```bash
dotnet test tests/InnSide.Tests
```

The tests start their own throwaway PostgreSQL and Redis containers, so Docker must be running.

### Change the database schema

Stop the AppHost, change the entities, then add a migration:

```bash
dotnet tool restore                                            # once, for dotnet-ef
dotnet ef migrations add <Name> --project src/InnSide.Web --output-dir Data/Migrations
```

- The web app applies migrations on startup, so there's no `database update` step.
- To undo the latest migration before it's applied: `dotnet ef migrations remove --project src/InnSide.Web`
- To check for a missing migration, as CI does: `dotnet ef migrations has-pending-model-changes --project src/InnSide.Web`

## Docs

- [docs/MVP-PLAN.md](docs/MVP-PLAN.md): scope, build phases, roadmap and the demo script
- [docs/DESIGN.md](docs/DESIGN.md): UI design
- [docs/DEPLOY.md](docs/DEPLOY.md): deploying to Azure
- [CLAUDE.md](CLAUDE.md): coding conventions

## License

TBD