# InnSide — guide for Claude Code

InnSide is a communication tool for hotel departments (front desk, housekeeping, maintenance): requests between departments, room updates, a shift handover log, and team messaging. It works alongside the hotel's existing property management system (PMS) and never replaces it.

This repo is an **MVP for a short entrepreneurship-class pitch**. Optimize for a smooth live demo, not completeness. The build plan and checklist live in `docs/MVP-PLAN.md`. The UI design lives in `docs/DESIGN.md`, with reference mockups in `docs/design/screens/`.

## Stack

- .NET 11 / C# 15
- Blazor Web App (Interactive WebAssembly, prerendering off) + .NET MAUI Blazor Hybrid, sharing one Razor class library
- ASP.NET Core minimal APIs, SignalR, ASP.NET Core Identity
- EF Core 11 with PostgreSQL (Npgsql)
- BullMQ (.NET package) on Redis for background jobs
- .NET Aspire for local development: the AppHost runs Postgres and Redis in Docker and wires up the connection strings; ServiceDefaults adds OpenTelemetry, health checks and HTTP resilience
- MudBlazor for UI components
- xUnit v3 + `WebApplicationFactory` for tests, against a real Postgres and Redis from Testcontainers (Docker required)

## Solution layout

```
src/
  InnSide.AppHost/      Aspire AppHost: runs Postgres (+ pgAdmin), Redis and InnSide.Web for local dev
  InnSide.ServiceDefaults/  Aspire defaults: OpenTelemetry, health checks, resilience
  InnSide.Web/          ASP.NET Core host: API endpoints (Features/*), EF Core DbContext,
                        Identity, SignalR hub, seed data; serves the WASM client
  InnSide.Web.Client/   thin Blazor WebAssembly entry point (cookie auth)
  InnSide.UI/           shared Razor class library: all pages and components, plus
                        Services/ (typed API client, realtime client, auth state)
  InnSide.Contracts/    DTOs, enums, validation attributes, SignalR client interface
  InnSide.Maui/         MAUI Blazor Hybrid host (Phase 6; bearer-token auth)
tests/
  InnSide.Tests/        API integration tests
```

## Commands

```
dotnet build src/InnSide.Web
dotnet build InnSide.slnx                    # everything, including the MAUI app
dotnet run --project src/InnSide.AppHost
dotnet test tests/InnSide.Tests
dotnet tool restore                          # once, for the local dotnet-ef 11
dotnet ef migrations add <Name> --project src/InnSide.Web --output-dir Data/Migrations
dotnet build src/InnSide.Maui -f net11.0-android
```

Notes:

- The solution file is `InnSide.slnx`. Package versions live in `Directory.Packages.props` (central package management), so `PackageReference` items have no `Version`.
- The AppHost uses Aspire 17's `AddDotnetProject(name, path)`; there's no generated `Projects.*` class or project reference.
- The web app applies migrations on startup. Stop the AppHost before building or testing, or the running app locks `InnSide.Web/bin`.
- Tests run on Microsoft.Testing.Platform (set in `global.json`) and need Docker running. All tests share one app and database (`InnSideAppFactory`), which starts once before any test, so tests that add data use unique names (see `OtherProperty`).
- Demo users (password `Demo123!`) are seeded in Development and Demo; `Demo:Enabled` turns on the sign-in page's quick-login list and turns off lockout. `Demo:Password` replaces the password, for existing demo users too.
- CI (`.github/workflows/ci.yml`) runs on PRs and pushes to `main`: it builds the AppHost and the test project one by one (not `InnSide.slnx`, which includes the MAUI app), checks for missing migrations with `dotnet ef migrations has-pending-model-changes`, and runs the tests on Testcontainers. When it passes on a push to `main`, the Deploy workflow (`.github/workflows/deploy.yml`) publishes `InnSide.Web` to Azure App Service. The Android workflow (`.github/workflows/android.yml`) then publishes a signed release APK as the `android-latest` prerelease. The Infrastructure workflow (`.github/workflows/infra.yml`) deploys `infra/main.bicep`. Both sign in with OIDC through the `production` environment; see `docs/DEPLOY.md`.

Keep this section accurate if the scaffold ends up different.

## Conventions

- Organize the server by feature: `InnSide.Web/Features/<Feature>/` holds that feature's endpoints, logic and EF configuration, with one `Map<Feature>Endpoints()` extension per feature.
- No mediator library and no AutoMapper. Use plain classes and map to Contracts DTOs by hand.
- A feature service's change that can be refused returns `ServiceResult<T>` (`Features/ServiceResult.cs`): the DTO, or a `ServiceFailure` (not found, forbidden, conflict, invalid) with a message the app shows as is. Endpoints return `.ToOk()` or `Failure.ToProblem()`.
- DTOs and their validation attributes live in `InnSide.Contracts`, so Blazor forms and the API validate the same way.
- Components never use `HttpClient` directly. They go through the typed API client and realtime service in `InnSide.UI/Services`, which both the web and MAUI hosts use.
- Pages require a signed-in user by default (`Pages/_Imports.razor`); mark public ones `[AllowAnonymous]`. API endpoints call `RequireAuthorization()`. Pages that show live data register `RealtimeClient.OnReconnected` to reload, since events sent while offline are lost.
- Every tenant-owned entity has `OrganizationId` and `PropertyId`. Global query filters scope reads to the signed-in user's property. Never call `IgnoreQueryFilters` in feature code.
  - Implement `ITenantOwned` and `InnSideDbContext` adds the foreign keys and the filter. With nobody signed in, the filter matches nothing (users excepted, so Identity can sign people in).
  - The DbContext is pooled, so the filter reads the property from the singleton `TenantContext` (the user's claims). Code that runs with nobody signed in, like seeding, wraps its reads in `TenantContext.BeginScope(propertyId)`.
- Register the DbContext with Aspire's `AddNpgsqlDbContext` using the connection name `innsidedb`. `InnSide.Web` must still run without the AppHost (tests and Azure supply `ConnectionStrings:innsidedb` directly), so don't depend on anything only the AppHost provides.
- Send SignalR events only after `SaveChanges` succeeds.
- To react to a change in the background, add an `OutboxEvent` in the same `SaveChanges`; never add a BullMQ job from a feature service. `OutboxRelay` turns events into jobs, using the event's ID as the job ID so a resend isn't queued twice.
  - Job workers derive from `JobWorker<TJob>` and live in their feature's folder; `JobQueues.Open` opens a queue to add to. They run with nobody signed in, so they read inside `TenantContext.BeginScope(propertyId)`, check that the job still applies, and let errors throw so BullMQ retries.
  - The relay and workers are registered in `AddJobQueue`, only when there's a `redis` connection string. The app must keep working without one.
  - Push notifications go through `PushWorker`, one job per phone, and only when `Push:ServiceAccountJson` (a secret) is set. Their text can show on a locked phone, so leave out anything people typed.
  - Use BullMQ's Redis backend: its PostgreSQL one doesn't work with Npgsql 11 (as of BullMQ 1.4.1).
- Store times as UTC `DateTimeOffset`. Display them in the property's time zone.
- Design the UI for phones first (bottom navigation on small screens), then scale up to desktop.
- Build every screen to `docs/DESIGN.md` and its mockup in `docs/design/screens/`. Read both before starting a screen. Use MudBlazor components with the shared theme rather than copying the mockups' inline styles. Room statuses, request statuses and priorities always show a color, an icon and a label.
- Enable nullable reference types. Treat warnings as errors in `src/`.

## Documentation

- Keep docs short and to the point: say what the reader needs to do or know, then stop.
- Prefer lists, tables and commands over prose. No intros, recaps or filler.
- Don't repeat what another doc, the code or `--help` already says; link to it instead.
- Delete text that's out of date rather than adding notes around it.

## Workflow

- Work through `docs/MVP-PLAN.md` one phase at a time, and tick its checklist as items land.
- Build and run tests before every commit.
- Use Conventional Commits (`feat:`, `fix:`, `chore:`, `test:`, `docs:`). Do not add `Co-Authored-By` or any other AI attribution lines.
- At the end of each phase, stop and summarize what changed and how to try it.
- Everything under "Not in the MVP" in the plan is out of scope. Don't build it, and ask before adding anything the plan doesn't list.
