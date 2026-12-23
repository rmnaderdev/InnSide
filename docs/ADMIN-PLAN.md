# InnSide admin plan

Tenant administration for real customers, built after the MVP. The demo in [MVP-PLAN.md](MVP-PLAN.md) keeps working as is.

## Roles

| Role | Can do |
|---|---|
| Platform admin (InnSide operator) | Create and suspend organizations, add hotels, assign property admins. Sees setup only: never requests, room updates, shift notes or messages |
| Property admin | Manage staff, rooms and areas, departments, shifts and hotel details for each hotel they're granted, all in one organization |
| Manager (existing flag) | Unchanged: acts on any department's requests and gets unclaimed-urgent alerts. Separate from property admin |

Staff belong to one hotel and one department.

## Rules

**Sign-in**

- Sign-in takes an organization code, username and password. The device remembers the code.
- Usernames are unique within an organization. A code can't change once created.
- Admins create a one-time setup link and share it themselves; the staff member picks their own password. The same link resets a password. InnSide sends no email.

**Access changes**

- Deactivating a user, changing their department or roles, or suspending their organization takes effect immediately, on the web, in the app and on live connections.
- A changed user has to sign in again.
- A hotel can't lose its last active property admin.

**Hotel setup**

- A new hotel starts with the four standard departments, an all-staff channel, a channel per department, and the Day, Swing and Night shifts. It has no rooms.
- Rooms, areas, departments and shifts are retired, never deleted, because history refers to them.
- Standard departments can be renamed but not retired. Custom ones use a neutral color.
- A department with active staff or open requests can't be retired.
- Active shifts cover the full day with no gaps or overlaps.
- Shift notes keep the shift and date they were filed under. A renamed shift shows its new name on old notes.

## Design

**Data**

| Entity | Change |
|---|---|
| `Organization` | `Code` (unique), `SuspendedAt` |
| `AppUser` | `IsPlatformAdmin`, `DeactivatedAt` |
| `PropertyAdmin` (new) | Grants a user admin rights on a hotel: `UserId`, `PropertyId`, `OrganizationId` |
| `Location`, `Department`, `ShiftDefinition` | `RetiredAt` |

- `UserName` is stored as `maria@lakeside`, so Identity's uniqueness check and lookup work unchanged. Usernames can't contain `@`. Screens show only the part before it.
- Platform admins belong to a hidden internal organization and hotel. The `AppUser` tenant filter shows every user when there's no current hotel, so a signed-in user must always have one.

**Server**

- Features go in `Features/Platform` (`/api/platform/…`) and `Features/Admin` (`/api/admin/properties/{propertyId}/…`).
- An endpoint filter on the admin group checks the user's `PropertyAdmin` grant, then runs the request inside `TenantContext.BeginScope(propertyId)`. Platform code that touches a hotel's rows uses `BeginScope` too. Nothing calls `IgnoreQueryFilters`.
- Hotel switching exists only in `/admin`. Daily screens stay on the user's home hotel, because the tenant filter hides authors from other hotels.
- Each request compares the user's security stamp and status with a cached copy; admin changes update the stamp and clear the cache. A singleton tracks hub connections by user so they can be closed. Both assume one server instance.
- Setup links use Identity's password reset tokens, which stop working once used. The token goes in the URL fragment so it stays out of server logs.
- Reads are single queries projected to DTOs. Changes return `ServiceResult<T>`.
- Creating departments and channels moves out of `DemoSeeder` into code that new hotels share.

**UI**

- Admin screens live under `/admin` in `InnSide.UI`. Property admins open it from the account menu. Platform admins land there and don't see the hotel navigation.
- Pickers and boards hide retired items; history still shows them.
- `PropertyCatalog` caches lists for the session, so a live event tells it to reload after a setup change.

## Phases

### Phase 1: Access

- [ ] Persist Data Protection keys, so sign-ins and setup links survive a restart or deploy.
- [ ] Add the organization code, and move existing users to `username@code`.
- [ ] Add the code to the sign-in page. Decide how installed Android apps that don't send a code are handled. Demo quick login still takes one tap.
- [ ] Setup links: token, endpoint and the page where a user picks a password.
- [ ] Immediate cutoff for cookies, bearer tokens and hub connections.
- [ ] `IsPlatformAdmin` and `PropertyAdmin`, with the permission checks for both admin areas.
- [ ] Refuse platform admins on the daily API and the hub.
- **Done when:** two organizations can each have a `maria`, and tests prove that a deactivated user's cookie, token and hub connection stop working at once.

### Phase 2: Platform admin

- [ ] Add the layouts for all admin screens to [DESIGN.md](DESIGN.md).
- [ ] Create the first platform admin on startup from configuration, if there is none.
- [ ] Screens: organization list, new organization (with first hotel and first admin), organization detail.
- [ ] Add a hotel, grant and remove property admins, suspend and restore an organization.
- **Done when:** a new customer's first admin can sign in through a setup link, and suspending the organization signs its users out.

### Phase 3: Staff

- [ ] `/admin` for property admins, with a hotel switcher when they have more than one.
- [ ] Staff list, add and edit; setup link; deactivate and reactivate.
- [ ] Grant and remove manager and property admin rights.
- [ ] Hide deactivated staff from the new direct message picker, and keep their name on past work.
- **Done when:** a property admin can add a staff member who then signs in, and can't reach a hotel they aren't granted.

### Phase 4: Hotel setup

- [ ] Rooms and areas: add one, add a range (101–112), rename, retire.
- [ ] Departments: add with a channel, rename, reorder, retire.
- [ ] Shifts, hotel name and time zone.
- [ ] Reload open apps when setup changes.
- **Done when:** a hotel created in phase 2 can be set up entirely from the UI and used for requests, rooms and the shift log.

### Phase 5: Hardening

- [ ] Required two-factor sign-in (authenticator app, with recovery codes) for platform admins.
- [ ] Tenant isolation tests for every admin and platform endpoint.
- **Done when:** a platform admin can't sign in with only a password, and every admin endpoint has a test for a user without the grant.

Don't onboard a real customer before phase 5 is done.

## Not in this plan

- Organization admins, self-service sign-up, billing
- Audit log of admin changes (add before there are several paying customers)
- Two-factor sign-in for property admins and staff
- Staff working in more than one hotel
- Support access to a hotel's data, or signing in as a user
