# InnSide UI design

This is the approved UI for the MVP. Build every screen in [MVP-PLAN.md](MVP-PLAN.md) to match this document and the reference screens in [design/screens/](design/screens/).

- **Order of precedence:** the plan decides scope, this document decides how screens look and behave, and the mockups show the detail. If this document and a mockup disagree, follow this document.
- **Reference screens:** each file in `design/screens/` is one screen: a 390×844 phone frame, or a full-width desktop page.
  - Read the markup and inline styles for layout, sizes, colors and copy. The `href`s show where each tap goes.
  - The files are design-canvas sources and won't run on their own. `{{ }}`, `<sc-if>` and `<sc-for>` are template syntax, not Blazor.
- **Live canvas (clickable prototype):** https://claude.ai/code/artifact/116eca83-66b2-4e1f-b84a-4c342e77e18f. It's private to the owner. If the canvas changes, copy the files here again.
- **Rebuild, don't paste:** don't copy the mockups' inline styles into Razor. Build each screen from MudBlazor components themed with the tokens below. Use CSS isolation (`.razor.css`) only for what the theme can't express, such as room tiles and the stacked status bar.

## Principles

- **Phone first.** Design at 390px wide, then let the layout grow.
  - Below 960px: bottom navigation.
  - From 960px (MudBlazor `Breakpoint.MdAndUp`): side navigation.
- **Never color alone.** Every room status, request status and priority shows a color, an icon and a text label.
- **Touch targets** are at least 44×44px. Primary buttons are 44–52px tall.
- **One primary action per screen:** a filled teal button, or the New request button. Everything else is secondary.
- **No PMS data.** InnSide never shows reservations, checkout times or folios.
  - Room tiles show the latest InnSide update, or a free-text note someone posted.
  - The login page and the room board each carry one line saying the PMS stays the system of record (see [Copy](#copy)).
- **Light theme only.** A dark theme isn't in the plan.

## Design tokens

### Color

| Token | Hex | Use |
|---|---|---|
| `primary` | `#1C4F63` | Primary buttons, links, the user's own chat bubbles, active nav, "NEW" badge |
| `primary-dark` | `#123847` | Hover and pressed states |
| `primary-tint` | `#DCE9EE` | Active nav pill, All-staff channel icon |
| `background` | `#F4F3EF` | Page background (warm neutral) |
| `surface` | `#FFFFFF` | Cards, app bars, navigation, sheets |
| `border` | `#E3E1DB` | Card, app bar and nav borders |
| `divider` | `#EEEDE8` | Row dividers inside cards, neutral chip background |
| `input-border` | `#CFCDC6` | Inputs, unselected options |
| `text` | `#17191C` | Primary text; also the toast background |
| `text-secondary` | `#50555C` | Secondary text, inactive nav |
| `text-muted` | `#6A6F76` | Meta lines, timestamps |
| `icon-muted` | `#9A9EA4` | Chevrons |
| `danger` | `#C42B15` | Count badges, unread dot, urgent accent bar |
| `urgent-text` / `urgent-tint` | `#B42A14` / `#FBE6E1` | Urgent chip, urgent room badge, selected Urgent toggle (filled `urgent-text`) |
| `mustread-text` / `mustread-tint` / `mustread-border` | `#7A4E00` / `#FFF5DC` / `#EACB80` | Must-read banner and card |
| `success-text` / `success-tint` | `#18663A` / `#DCF0E3` | Done chip, confirmations |
| `info-text` / `info-tint` | `#1F4FA3` / `#E3ECFB` | In progress chip |

### Type

- **Inter** (400, 500, 600, 700) for all UI text.
- **Space Grotesk** (500, 600, 700) for page titles, the home greeting, room numbers and the InnSide wordmark.
- Load both from Google Fonts in each host page: the web host's `App.razor`, and the MAUI host's `wwwroot/index.html`.

| Role | Size and weight |
|---|---|
| Desktop page title | 28 / 600, Space Grotesk |
| Phone page title | 24 / 600, Space Grotesk (request title: 23) |
| Home greeting | 21 / 600, Space Grotesk |
| Room number on a tile | 22 / 600, Space Grotesk |
| App bar title (detail pages), section heading | 17 / 600 |
| Body, list row title | 15 / 400 (titles 600) |
| Links, secondary actions | 14 / 600 |
| Meta lines, timestamps | 13 / 400 |
| Chips, captions, nav labels | 12 / 600–700 |

### Shape, spacing and elevation

- **Radius:**
  - 12px: buttons, inputs, small badges
  - 14px: room tiles, banners
  - 16px: cards
  - 18px: desktop panels
  - 24px: the top corners of a bottom sheet
  - Fully rounded: chips and the nav pill
- **Spacing:**
  - Page gutter: 16px on phones, 28px on desktop.
  - 22px between sections on Home; 10px from a section heading to its card.
  - List rows: 12px vertical and 14px horizontal padding.
- **Elevation:** cards are flat, with a 1px `border`. Only the New request button, the toast and the bottom sheet have shadows.

### MudBlazor theme

Put one `MudTheme` in `InnSide.UI` and use it from both hosts. Check the property names against the installed MudBlazor version.

| MudBlazor setting | Token |
|---|---|
| `PaletteLight.Primary` | `primary` |
| `PaletteLight.Background` | `background` |
| `PaletteLight.Surface`, `AppbarBackground`, `DrawerBackground` | `surface` |
| `PaletteLight.AppbarText`, `TextPrimary` | `text` |
| `PaletteLight.TextSecondary` | `text-secondary` |
| `PaletteLight.LinesDefault` | `border` |
| `PaletteLight.Divider` | `divider` |
| `PaletteLight.Error` | `danger` |
| `PaletteLight.Success` | `success-text` |
| `PaletteLight.Info` | `info-text` |
| `PaletteLight.Warning` | `mustread-text` |
| `Typography.Default.FontFamily` | Inter, system-ui, sans-serif |
| Heading font families (H4–H6) | Space Grotesk, Inter, sans-serif |
| `LayoutProperties.DefaultBorderRadius` | 12px |

## Status and department colors

### Room status

| Status | Tile label | Tile background | Tile text and icon | Tile border | Strong color (bar, selected button) | Icon (Material equivalent) |
|---|---|---|---|---|---|---|
| Ready | Ready | `#D4EEDD` | `#14633A` | `#B5DEC3` | `#1E8449` | Check in a circle (`CheckCircle`) |
| Started | Started | `#E3ECFB` | `#1F4FA3` | `#C6D7F5` | `#2F64C8` | Play in a circle (`PlayCircle`) |
| Inspecting | Inspecting | `#FAEFD3` | `#7A4E00` | `#EED9A3` | `#D09A1E` | Magnifier (`Search`) |
| Needs maintenance | Needs maint. | `#FBE0D3` | `#A53A12` | `#F1BFA8` | `#C9501F` | Wrench (`Build`) |
| Not started | Not started | `#FFFFFF` | `#50555C` | `#E3E1DB` | `#D3D1CA` | Empty circle (`RadioButtonUnchecked`) |

A room with no updates is shown as Not started, with "No update yet" as its sub line.

### Requests

| Chip | Background | Text | Notes |
|---|---|---|---|
| Urgent | `#FBE6E1` | `#B42A14` | Lightning-bolt icon. Urgent rows also get a 4px `danger` accent bar on the left. |
| Open | `#EEEDE8` | `#50555C` | |
| In progress | `#E3ECFB` | `#1F4FA3` | Reads "You · In progress" when the viewer claimed it. |
| Done | `#DCF0E3` | `#18663A` | |
| Cancelled | `#EEEDE8` | `#6A6F76` | Not mocked. Use the neutral style with the label "Cancelled". |

Normal priority has no chip.

### Departments

| Department | Tint | Text and icon | Dot (picker, selected border) |
|---|---|---|---|
| Front desk | `#E5EDFB` | `#1F4FA3` | `#2C63C9` |
| Housekeeping | `#DFF2EC` | `#0D6352` | `#12806A` |
| Maintenance | `#FBEBDC` | `#8F4A0F` | `#C8661A` |
| Management | `#ECE7FA` | `#5034A0` | `#6B4BC1` |
| All staff | `#DCE9EE` | `#1C4F63` | n/a |

These colors are used in four places:
- avatars: the user's initial on their department's tint
- channel icons
- author names in chat
- the "To {department}" chips and the department picker

## App shell

**Phone (below 960px)**
- **App bar:** each page has its own white top bar with a 1px bottom border.
  - Top-level pages show a large title.
  - Detail pages show a 44px back button, a 17px title and an optional muted subtitle.
- **Bottom navigation:** five items in this order: Home, Requests, Rooms, Shift log, Messages.
  - Each icon is 22px, inside a 56×32 pill. The active item uses `primary` on a `primary-tint` pill, with a 600-weight label.
  - Count badges are `danger` with a white 2px ring:
    - Requests: requests for the user's department that arrived since they last opened Requests. Tracking this on the client is fine.
    - Shift log: unacknowledged must-read notes.
    - Messages: total unread messages.
- **New request button:** a floating button on Home and Requests, 16px from the right edge and just above the nav. It opens New request.
- **Toast:** a dark card (`text` background, white text) that sits just above the bottom nav. It has a View action and a dismiss button.

**Desktop (960px and up)**
- **Side navigation:** about 220px wide, on `surface`. It holds the logo and the property name, the same five items with badges, and a user card at the bottom (avatar, name, "Department · shift", sign out).
- **Page header row:** title, Live chip, search and a primary New request button. The header button replaces the floating button.
- **Room board:** shows all floors at once. A right rail (about 320px wide) holds "Sent by you" and a shift log status card, and wraps below the board on narrower screens.

## Screens

Routes are suggestions. The plan doesn't fix them.

| Screen | Route | Phase | Reference |
|---|---|---|---|
| Sign in | `/login` | 1 | [Login.dc.html](design/screens/Login.dc.html) |
| Home | `/` | 1 (shell), with sections added in 2–5 | [Main.dc.html](design/screens/Main.dc.html) |
| Requests (department queue, sent by me) | `/requests` | 2 | [Requests.dc.html](design/screens/Requests.dc.html) |
| Request detail | `/requests/{number}` | 2 | [RequestDetail.dc.html](design/screens/RequestDetail.dc.html) |
| New request | dialog, opened from anywhere | 2 | [NewRequest.dc.html](design/screens/NewRequest.dc.html) |
| Room board | `/rooms` | 3 | [Rooms.dc.html](design/screens/Rooms.dc.html) (phone), [Desktop.dc.html](design/screens/Desktop.dc.html) (desktop) |
| Room detail | `/rooms/{number}` | 3 | [RoomDetail.dc.html](design/screens/RoomDetail.dc.html) |
| Shift log | `/shift-log` | 4 | [ShiftLog.dc.html](design/screens/ShiftLog.dc.html) |
| Messages | `/messages` | 5 | [Messages.dc.html](design/screens/Messages.dc.html) |
| Conversation | `/messages/{id}` | 5 | [Chat.dc.html](design/screens/Chat.dc.html) |

### Sign in

- **Header:** the logo (a door-arch SVG with a brass knob, in the mockup) and the "InnSide" wordmark.
- **Form:** username, password and Sign in.
- **Demo accounts:** when `Demo:Enabled` is true, a "Demo accounts" list has one row per seeded user, showing avatar, name and department. The mockup shows four; add `sam`.
- **Footer:** the PMS line from [Copy](#copy).

### Home

The page is per user; the mockup shows Maria. Sections from top to bottom:

1. **Header:**
   - Avatar.
   - "Good morning, {first name}", switching to afternoon or evening by property time.
   - "{Department} · {Shift} shift, 7:00–15:00".
   - Skip the mockup's bell icon: the plan has no notification list.
2. **Must-read banner:** shown only while the user has unacknowledged must-read notes.
   - It's one amber row: pin icon, "**N must-read note(s)** from the {shift} shift", then "Review ›".
   - The whole row links to the Shift log.
   - Acknowledging happens on the Shift log, not on Home.
3. **Department queue:**
   - Heading "{Department} queue", "N open" and a "See all" link.
   - Below it, one card with the next request: Urgent first, then oldest.
   - The card shows an eyebrow ("Urgent · Room 305", or just the room or area for Normal), the title, and "{creator} · {age}". It links to the request.
   - With nothing open, the card reads "Nothing open right now."
4. **Rooms today:** a stacked bar with a two-column legend of counts per status, plus an "Open board" link. See [Extras](#extras-the-plan-doesnt-list).
5. **Unread messages:** up to two conversations with unread messages, each showing its last message and unread count, plus an "All messages" link. Hide the section when nothing is unread.
6. **New request** floating button.

### Requests

- **Tabs:** "{Department} · N" and "Sent by me · N".
- **Department tab:** grouped into Urgent, Open and In progress, with a collapsed "Done today · N" row at the end.
  - Each row has a 48px room badge: the room number in Space Grotesk, or a pin icon for areas.
  - Then the title, "R-#### · {creator} · {age}", and a "NEW" badge until the user has seen it.
- **Sent by me tab:** one card per request, showing:
  - a "To {department}" chip
  - the number and room
  - a status chip and the title
  - the latest activity (e.g. `Dave claimed it 4 min ago: "On my way up."`)
- **Live toast:** when a request arrives, show "New urgent request" (or "New request") with "{room} · {title} · {creator}", a View action and a dismiss button.
- **Unclaimed toast:** when an urgent request has waited too long, show "Urgent request unclaimed" with "{department} · {room} · {title}" to managers, that department and the sender. It uses the same red bell as a new urgent request.

### Request detail

- **Header:** chips for priority and "To {department}", then the title.
- **Stepper:** three steps, Open → In progress → Done.
- **Details list:** room or area (with its floor), who it's from, and details.
- **Activity:** creation, comments and status changes, oldest first, with the comment input below.
- **Sticky footer,** by status:
  - Open: "Claim request".
  - In progress and claimed by the viewer: "Update room {n}" (secondary; it opens Room detail) and "Mark done".
  - Done: a confirmation, "Done · {creator} sees it now".
  - The creator also gets a secondary "Cancel request" while the request is Open or In progress. This isn't mocked.

### New request

- **Container:** a bottom sheet on phones, a centered dialog on desktop. It can be opened from any page.
- **Fields, in order:**
  1. **Send to:** a 2×2 grid of departments, each with its colored dot. The selected one gets its tint and a 2px border in its dot color.
  2. **Title.**
  3. **Room or area:** a picker button.
  4. **Priority:** a Normal | Urgent segmented toggle. A selected Urgent is filled with `urgent-text`.
  5. **Details:** optional.
- **Submit:** "Send to {department}".

### Room board

**Phone**
- Title, a Live chip, and count chips per status.
- Floor tabs (segmented), then a three-column grid of tiles.
- Each tile shows the room number with its status icon, the status label and a sub line.
  - The sub line is "{author} · {age}", "Note: {text}" or "No update yet".
- A tile updated in the last minute gets a green ring (`#1E8449`, with a 2px `background` gap).
- Footer: the PMS line from [Copy](#copy).

**Desktop**
- All floors stacked, each with a short summary line.
- Tiles in an auto-fill grid with a 112px minimum width, plus the right rail described under [App shell](#app-shell).

**Data note:** a note-only update has a null status. It keeps the room's previous status and shows "Note: {text}" as the sub line. The front desk posts these (the plan's "notes or asks").

### Room detail

- **Header:** room number and floor, with the current status.
- **Status buttons:** five one-tap buttons in a two-column grid; Needs maintenance spans both columns. The selected button uses its status's strong color.
- **Note field.**
- **Maintenance switch:** selecting Needs maintenance shows an "Also send to Maintenance" switch, on by default, with a preview of the request it will create.
- **History:** who, what and when.
- **Footer button:**
  - It reads "Post update", or "Post update + send to Maintenance" when the switch is on.
  - After posting, it changes to "Posted · R-#### sent to Maintenance".

### Shift log

- **Header:** "Shift log", the subtitle "Now: {Shift} shift · {date}", and a "+ Note" button.
- **Filter chips:** date range, shift, department.
- **Must-read cards:** unacknowledged ones are pinned to the top. Each amber card shows:
  - "Must read" and "To {audience}"
  - author · department · shift, time
  - the note text and an Acknowledge button
  - an acknowledged-by row of avatars, e.g. "Dave and Jordan · 2 of 4 acknowledged"
  - After acknowledging, a green line replaces the button: "You acknowledged this, {time}".
- **Notes:** grouped by shift ("Night · Fri, Dec 4 · 23:00–7:00"), newest first. Each note shows author, time, a "To {department}" chip in that department's colors, and the text.

### Messages

- **Top:** search and a compose button (the new direct message picker).
- **Lists:** "Channels" (All staff, then each department), then "Direct messages".
- **Each row:** icon or avatar; the name, with the department for direct messages; a preview ("Name: text", "You: text" or "Message deleted"); the time; and an unread badge. Unread rows are bold.
- **Footer:** "Direct messages are private between the two of you."

### Conversation

- **App bar:** back button, channel icon or avatar, name, and a subtitle such as "Department channel · anyone can post".
- **Messages area:**
  - "Load earlier messages" at the top (paging).
  - Day dividers, and a red "New" divider before the first unread message.
  - Other people's messages sit on the left, with avatar, name (in their department color) and time.
  - The user's own messages sit on the right, in `primary` bubbles.
  - Consecutive messages from the same person are grouped.
  - Right-click or tap and hold on your own message opens a menu with **Delete**, which asks first. From the keyboard, focus the message and press Delete. A deleted message stays in place as a muted, dashed "Message deleted" bubble.
- **Typing line:** just above the composer, muted: "Maria is typing…", "Maria and Alex are typing…", then "Several people are typing…". It clears when their message arrives, or 5 seconds after they stop.
- **Composer:** a rounded input and a round send button.

## Extras the plan doesn't list

The mockups include a few touches beyond the plan. Build each one only if the phase's "Done when" already passes and there's time:

- Home's "Rooms today" summary.
- The desktop room board's "Live activity" feed (in the right rail).
- Request cards inside chat messages (Chat mockup, R-1047).
- Search on Messages and on the desktop room board.

## Demo data shown in the mockups

Seeded times are relative to the current shift date: night notes belong to last night, and channel messages are from earlier today. Users are listed in the plan's [seed data](MVP-PLAN.md#demo-hotel-seed-data).

**Requests.** The demo creates R-1047 (305 early check-in) and R-1048 (211 faucet) live, so seed numbers up to R-1046. Fill R-1040, R-1045 and R-1046 with requests that were completed earlier today.

| # | To | From | Room or area | Title | Status |
|---|---|---|---|---|---|
| R-1039 | Front desk | maria | 312 | Guest asked about a 1 PM late checkout | Done (by alex) |
| R-1041 | Housekeeping | jordan | Pool | Restock pool towels | In progress (maria) |
| R-1042 | Housekeeping | jordan | Lobby | Coffee spill by the elevator | Open |
| R-1043 | Housekeeping | alex | 112 | Crib needed before 3 PM | Open |
| R-1044 | Housekeeping | alex | 210 | Extra towels and two pillows | Open |

**Room updates.** maria posts the housekeeping updates over the last hour; jordan posts the inspections.

| Floor | Ready | Started | Inspecting | Notes |
|---|---|---|---|---|
| 1 | 101, 102, 106, 110 | 103 | 107 | 108 "left early"; 112 "crib by 3 PM" |
| 2 | 202, 206, 212 | 203, 210 | 208 | none |
| 3 | 301, 304, 309 | 303, 311 | 308 | 312 "late checkout 1 PM" |

Every other room has no update. 305 and 211 start with no update: during the demo, 305 goes Started → Ready and 211 becomes Needs maintenance.

**Shift notes.**

| Shift | Author | Time | To | Text |
|---|---|---|---|---|
| Night | sam | 2:14 AM | Everyone, **must read** | Guest in 211 reported a leaking faucet around 2 AM. Towels placed; guest declined a room move. Maintenance, please check first thing. |
| Night | sam | 3:05 AM | Front desk | 108 left early for a 6 AM flight. Key left in the room; folio already settled in the PMS. |
| Night | sam | 4:40 AM | Housekeeping | Lobby restroom ran out of paper towels. Restocked from laundry, so the cart needs refilling. |
| Swing | alex | 6:15 PM | Maintenance | Ice machine on floor 2 is loud again. The guest in 207 asked about it. |
| Swing | jordan | 9:30 PM | Everyone | Fire alarm test Monday at 10 AM. Please mention it to guests at check-in. |

dave and jordan have already acknowledged the must-read note, so it shows "2 of 4".

**Messages.**

| Conversation | Messages |
|---|---|
| All staff | jordan, yesterday: "Fire alarm test Monday at 10 AM" |
| Housekeeping | jordan, 6:55 AM: "Inspection walk at 10, floors 2 and 3." · "Maria, can you start with 3?"<br>maria, 7:02 AM: "On it. Starting on 3 now." |
| Front desk | alex, 7:20 AM: "312 late checkout approved for 1 PM" |
| Maintenance | dave, yesterday: "Ice machine part arrives Tuesday" |
| Management | jordan, two days ago: "Holiday schedule draft is posted" |
| alex ↔ maria | alex, 7:52 AM: "Is 210 likely ready by noon?" (unread for maria) |
| maria ↔ dave | maria, 7:35 AM: "Thanks, towels are down in 211" |
| jordan ↔ maria | jordan, yesterday: "Great work on the inspection." |

The Chat mockup's later Housekeeping messages (Alex's heads-up, "305 is ready.", "Thanks Maria!") happen during the demo; they aren't seeded.

## Copy

- **Login footer:** "Works alongside your PMS. It never replaces it."
- **Room board footer:** "Room updates are messages between teams. The PMS still holds the official room status."
- **Relative times:** "just now" (under a minute), "N min ago", "N hr ago". After that, show the clock time in the property's time zone. The shift log and chat always show clock times.
- **Request numbers** always use the form `R-####`.
