# InnSide MVP plan

## Goal

A working demo for a few-minute class pitch. It should make one moment obvious: a request or room update goes from one department to another instantly, and nothing gets lost at shift change.

## Product boundaries

- InnSide is the communication layer between departments. The hotel's PMS stays the system of record for rooms, reservations and billing. A room "status" in InnSide is an update one department sends another, not the official housekeeping status.
- The MVP has one demo hotel. The data model is still multi-tenant (`OrganizationId` and `PropertyId` on every tenant-owned row), so the SaaS story holds up, but there is no tenant admin UI.

## Design

- This plan decides scope. [DESIGN.md](DESIGN.md) decides how each screen looks and behaves.
- A screen item in a phase is done when it matches its mockup at phone width (390px) and on desktop.

## Demo hotel (seed data)

- Organization "Lakeside Hospitality", property "Lakeside Inn", time zone `America/New_York`.
- Rooms: 3 floors × 12 rooms (101–112, 201–212, 301–312). Areas: Lobby, Pool, Fitness room, Laundry, Parking lot.
- Departments: Front desk, Housekeeping, Maintenance, Management.
- Shifts: Day 7:00–15:00, Swing 15:00–23:00, Night 23:00–7:00. Shifts are set per property; the MVP seeds them and has no editing screen.
- Users. Password `Demo123!`, seeded only in Development and Demo environments:
  - `alex`: Front desk
  - `maria`: Housekeeping
  - `dave`: Maintenance
  - `jordan`: General manager (Management, manager flag)
  - `sam`: Front desk, works nights; writes last night's shift notes
- Seed some history so the demo doesn't start empty: a few open requests, room updates, notes from the previous shift (including one must-read), and a few channel and direct messages. Use the data in DESIGN.md's "Demo data shown in the mockups" so the screens match the mockups.
- Seeding is idempotent and runs on startup.

## Features in scope

### 1. Requests (the core demo loop)

- Any user can create a request for a department, with a title, an optional room or area, a priority (Normal or Urgent) and details.
- Each department has a queue of open requests that updates live, with Urgent ones first.
- Statuses: Open → In progress (someone claims it) → Done. The creator can cancel.
- Requests have comments.
- Each request gets a number per property, e.g. `R-1042`.
- When a new request arrives, the target department gets a toast and a badge. The requester sees status changes as they happen.
- If nobody claims an urgent request in time (5 minutes by default), managers, the target department and the sender get a toast.

### 2. Room updates

- A room board shows every room by floor, each with its latest update and how long ago it was posted.
- One-tap updates: Not started, Started, Inspecting, Ready, Needs maintenance, each with an optional note. Housekeeping mostly posts these. Front desk can post notes or asks such as "Early check-in at 11, please prioritize".
- Tapping Needs maintenance offers to create a Maintenance request for that room in one step.
- Each room has a short history of updates (who, what, when).
- New updates appear live on every open board.

### 3. Shift log

- A note belongs to a shift date and shift, and is addressed to one department or to everyone.
- An author can mark a note "Must read". The next shift sees unacknowledged must-read notes at the top and taps Acknowledge. The author can see who has acknowledged it.
- The log can be filtered by date, shift and department.

### 4. Messaging

- One channel per department, plus an all-staff channel.
- Direct messages between two users.
- Messages arrive live, with unread badges and simple paging through history.
- Messages are private. There is no admin view of direct messages in the MVP.

### Cross-cutting

- Sign-in uses a username and password through ASP.NET Core Identity, with a cookie for the web app. When `Demo:Enabled` is true, the login page shows one quick-login button per demo user.
- Permissions are simple: a user's department plus a manager flag.
- One SignalR hub at `/hubs/innside`, with groups per property, per department and per user.
- The home screen is per user. It shows open requests for the user's department, unacknowledged must-read notes and unread messages.

## Not in the MVP (roadmap slide)

- Multiple properties per customer; tenant admin and user management screens
- Subscription plans priced by seat, and billing
- 2FA (required for managers and admins, optional for staff), signed-in device management, PIN switching on shared devices
- Push notifications other than unclaimed urgent requests (Phase 9), and quiet hours when a user is off shift
- PMS integrations
- Photo attachments
- Spanish and other languages
- Admin export of messages, and retention settings
- Reports and analytics
- iOS app and app store releases

## Phases

### Phase 0: Scaffold

- [x] Create the solution with `dotnet new maui-blazor-web -o InnSide -I WebAssembly` (check `--help` for the exact option values). Then reshape it to the layout in `CLAUDE.md`: rename the shared project to `InnSide.UI`, and add `InnSide.Contracts` and `tests/InnSide.Tests`.
- [x] Turn prerendering off for the WebAssembly render mode.
- [x] Add MudBlazor, EF Core with Npgsql (PostgreSQL) and ASP.NET Core Identity.
- [x] Add the InnSide `MudTheme` from DESIGN.md (palette, Inter and Space Grotesk, 12px radius) in `InnSide.UI`, used by both hosts.
- [x] Add .NET Aspire: an `InnSide.AppHost` that runs a PostgreSQL container (with a persistent data volume and pgAdmin) holding database `innsidedb` and references `InnSide.Web`, and an `InnSide.ServiceDefaults` project that `InnSide.Web` calls. Register the DbContext with `AddNpgsqlDbContext("innsidedb")`.
- [x] Have the test project start PostgreSQL with Testcontainers and point `WebApplicationFactory` at it.
- [x] Add `Directory.Build.props` (net11.0, nullable on, warnings as errors in `src/`) and `Directory.Packages.props` (central package management).
- **Done when:** running the AppHost starts Postgres and the web app, the Aspire dashboard shows both as healthy, the web app shows a MudBlazor shell, the MAUI project builds for Windows or Android, and the test project runs one passing test.

### Phase 1: Foundations

- [x] Entities: Organization, Property, Department, AppUser, Location (room or area), ShiftDefinition. Add a global query filter by property.
- [x] Seed the demo hotel (users and locations now; history comes with each feature's phase).
- [x] Auth endpoints: login, logout, current user. Add the sign-in page with the demo quick-login buttons (DESIGN.md "Sign in").
- [x] App shell per DESIGN.md "App shell": bottom navigation on phones and side navigation from 960px, each with the five items and badge slots, plus a user menu.
- [x] Home page with the greeting header. Phases 2–5 each add their section.
- [x] SignalR hub that adds each user to their groups on connect. Put the `IInnSideClient` interface in Contracts. Add a client-side realtime service that reconnects automatically and tells pages to reload their data after a reconnect.
- **Done when:** you can sign in as each demo user, the shell shows their name and department, and an integration test proves a user can't read another property's data.

### Phase 2: Requests

- [x] Request and RequestComment entities, with per-property request numbers.
- [x] Endpoints to create, list (by department, or "mine"), claim, complete, cancel and comment.
- [x] Screens: department queue, my requests, request detail with comments, and a quick-create dialog that can be opened from anywhere (DESIGN.md "Requests", "Request detail", "New request").
- [x] Home: the department queue card, showing the next request and the open count.
- [x] Live events, plus a toast and badge when a request arrives for the user's department.
- [x] Seed the requests from DESIGN.md, numbered so the demo's first new request is R-1047.
- **Done when:** a request created as `alex` shows up in `maria`'s open queue within a second, without a refresh, and her status changes show up for `alex` the same way. Integration tests cover each status transition.

### Phase 3: Room updates

- [x] RoomUpdate entity (location, status, note, author, time). Status is null for a note-only update.
- [x] Room board grid by floor showing each room's latest update. Room detail shows its history (DESIGN.md "Room board", "Room detail").
- [x] One-tap status buttons, plus the "create maintenance request" shortcut on Needs maintenance.
- [x] Live updates on every open board.
- [x] Seed the room updates from DESIGN.md.
- **Done when:** `maria` marks 305 Ready on a phone-sized screen and `alex`'s board turns 305 green live.

### Phase 4: Shift log

- [x] ShiftNote and ShiftNoteAcknowledgment entities. Work out the current shift and shift date from the property's time zone and shift definitions; a Night shift that runs past midnight belongs to the date it started.
- [x] Screens: log feed with filters, new-note dialog, must-read cards pinned at the top of the log with an Acknowledge button, and an acknowledged-by list (DESIGN.md "Shift log").
- [x] Home: a one-line must-read banner that links to the shift log. Acknowledging happens only on the shift log.
- [x] Seed the notes from DESIGN.md: last night's notes by `sam`, including the must-read note, already acknowledged by `dave` and `jordan`.
- **Done when:** a must-read note written on the Night shift shows up for the Day shift until acknowledged, and unit tests cover the shift/date calculation across midnight.

### Phase 5: Messaging

- [x] Conversation (department, all-staff, direct), ConversationMember (last read time) and Message entities. Create the department and all-staff channels automatically.
- [x] Screens: conversation list with unread badges, conversation view with paging, and a "new direct message" picker (DESIGN.md "Messages", "Conversation").
- [x] Home: the unread messages section.
- [x] Live delivery, and unread counts that update as messages arrive and are read.
- [x] Seed the channel and direct messages from DESIGN.md.
- **Done when:** messages appear live for both people, and unread badges are correct after switching between conversations.

### Phase 6: MAUI app (stretch)

- [x] The MAUI host uses the same `InnSide.UI` pages and API client.
- [x] Bearer-token auth from the same login endpoint, with the token stored in `SecureStorage`. For SignalR, send the token through `AccessTokenProvider` and have the server read it from the query string on `/hubs` paths.
- [x] Point the app at the deployed URL, or at a dev tunnel during development.
- **Done when:** `maria`, signed in on the Android app, receives a request the moment `alex` creates it in a browser.

### Phase 7: Deploy and demo polish

- [ ] Deploy `InnSide.Web` to Azure App Service (single instance, WebSockets enabled). Use Azure Database for PostgreSQL Flexible Server (smallest Burstable tier) and pass its connection string as the App Service setting `ConnectionStrings__innsidedb`. The AppHost is for local development only; deploy `InnSide.Web` on its own. Apply migrations and seed on startup; use "Reset demo data" to get back to a clean state before the pitch.
- [x] Add a "Reset demo data" action for the manager, available only when `Demo:Enabled` is true.
- [x] Add a deploy job to CI: on push to `main`, publish `InnSide.Web` to App Service through a GitHub `production` environment, signing in to Azure with OIDC.
- [x] Add Application Insights (workspace-based, with a Log Analytics workspace that also gets App Service's logs) to `infra/main.bicep`, and export the app's OpenTelemetry to it with the Azure Monitor exporter when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set.
- [ ] Run the demo script below on a laptop plus a phone, and fix anything that's slow, confusing or broken.

### Phase 8: Unclaimed urgent requests

- [x] Save an outbox event with each urgent request, and relay it to BullMQ on Redis as a delayed job.
- [x] When the job comes due, alert managers, the target department and the sender if the request is still open.
- [x] Run Redis in the AppHost, the tests and the Swarm stack.
- **Done when:** `jordan` gets a toast about an urgent request nobody has claimed, and none about a claimed one.

### Phase 9: Push for unclaimed urgent requests (Android)

- [x] Server: register phones, and send one push per phone through Firebase when an urgent request goes unclaimed.
- [x] Android app: ask permission, register at sign-in, remove at sign-out, and open the request on tap.
- [x] Deploy: the Firebase key as an optional Swarm secret, the Firebase settings in the Android workflow, and setup docs.
- [ ] Set up the secrets and send a real notification (DEPLOY.md "Push notifications"). So far only a fake Firebase has been sent to.
- **Done when:** with the app closed, `jordan`'s phone shows a notification about an urgent request nobody has claimed, and tapping it opens the request.

## Demo script (about 2 minutes)

1. A laptop signed in as Alex (front desk) and a phone signed in as Maria (housekeeping), side by side.
2. Alex opens the shift log and sees last night's must-read note, "Guest in 211 reported a leaking faucet". He acknowledges it.
3. Alex creates an Urgent request for Housekeeping: "Room 305 early check-in at 11, please prioritize". It pops up on Maria's phone immediately.
4. Maria claims it, taps Started on room 305, then Ready. Room 305 turns green on Alex's board.
5. Maria taps Needs maintenance on 211, and a Maintenance request is created for Dave.
6. Alex posts "Thanks Maria!" in the Housekeeping channel, and it appears on her phone.

Presenter notes:

- One-tap sign-in and **Reset demo data** need `Demo:Enabled`, which is off on the live site.
- Beforehand, sign in as `jordan` and choose **Reset demo data** in the account menu (avatar on Home). All data goes back to the seed with fresh times, and open screens reload.
- In step 4, have Maria claim R-1047 within 30 seconds, or "Urgent request unclaimed" pops up on both screens. To show that off, wait for it before claiming.
- In step 4, after claiming R-1047, "Update room 305" opens the room, and Back returns to the request so Maria can mark it done.
- In step 5, type a note such as "Leaking faucet" before tapping **Post update + send to Maintenance**. It becomes the request's title; without one, it's just "Needs maintenance".
- Before step 6, have Maria's phone on **Messages → Housekeeping**. Messages don't toast, and detail screens have no nav badge.
