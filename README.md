# InnSide

**Real-time communication between hotel departments.**

InnSide gives front desk, housekeeping and maintenance teams one place to send requests, share room updates, hand off between shifts and message each other. It replaces radio calls, sticky notes and paper logbooks. It does not replace the hotel's property management system.

> **Status:** early MVP, under active development.

## The problem

In most hotels, departments coordinate through radios, phone calls, group texts and a paper logbook at the front desk. Requests get missed, room updates arrive late, and whatever happened on the night shift gets lost by morning.

## What InnSide does

- **Requests between departments.** Anyone can send a request to housekeeping, maintenance or the front desk, tied to a room or area. Each department works from a live queue: Open → In progress → Done.
- **Room updates.** Housekeeping taps an update on a room (Started, Ready, Needs maintenance), and the front desk sees it the moment it's posted. Needs maintenance turns into a maintenance request in one tap.
- **Shift log.** Notes are handed from one shift to the next. Notes marked "Must read" stay at the top until the incoming shift acknowledges them.
- **Messaging.** A channel per department, an all-staff channel and direct messages.

Everything updates live across browsers and phones.

## Tech stack

- [.NET 11](https://dotnet.microsoft.com/) with Blazor and .NET MAUI Blazor Hybrid. The web app and the mobile app share one Razor UI library.
- ASP.NET Core minimal APIs, SignalR and ASP.NET Core Identity
- Entity Framework Core with PostgreSQL
- [.NET Aspire](https://aspire.dev/) for local development: one command starts the database and the app, with a dashboard for logs and traces
- [MudBlazor](https://mudblazor.com/) components

## Project structure

```
src/
  InnSide.AppHost/      Aspire AppHost: starts PostgreSQL and the web app for local development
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
- [Docker](https://www.docker.com/) for the local PostgreSQL database and the integration tests
- Optional, for the mobile app: the MAUI workload (`dotnet workload install maui`) plus an Android emulator or device

### Run the web app

```bash
git clone https://github.com/<your-username>/InnSide.git
cd InnSide
dotnet run --project src/InnSide.AppHost
```

The AppHost starts PostgreSQL in Docker, then the web app, and opens the Aspire dashboard. Open the web app from the dashboard's resource list. The first run applies migrations and seeds a demo hotel, "Lakeside Inn".

### Demo accounts

These are seeded in Development and Demo environments only.

| Username | Department | Password |
|---|---|---|
| `alex` | Front desk | `Demo123!` |
| `maria` | Housekeeping | `Demo123!` |
| `dave` | Maintenance | `Demo123!` |
| `jordan` | General manager | `Demo123!` |
| `sam` | Front desk, nights | `Demo123!` |

With `Demo:Enabled` set to `true`, the login page shows a one-tap login button for each account.

### Run the mobile app

The Android app uses the same pages as the web app and signs in with a bearer token instead of a cookie. It's told the server's address when it's built.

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

### Run the tests

```bash
dotnet test tests/InnSide.Tests
```

The tests start their own throwaway PostgreSQL container, so Docker must be running.

## Try the demo

Open the web app on a laptop as `alex` and on a phone as `maria`. Send an urgent request from the front desk to housekeeping, and watch it appear on the phone. Then mark room 305 Ready from the phone, and watch it turn green on the laptop's room board.

## Roadmap

- Multiple properties per hotel group, plus admin screens
- Subscription plans priced by number of staff
- Two-factor authentication and shared-device PIN switching
- Push notifications, with quiet hours when staff are off shift
- Integrations with property management systems
- Photo attachments
- Spanish and other languages
- Reports and analytics
- iOS app

## Development notes

`docs/MVP-PLAN.md` holds the phased build plan and the demo script. `docs/DEPLOY.md` covers deploying to Azure (Bicep and GitHub Actions). `CLAUDE.md` describes the coding conventions.

## License

TBD