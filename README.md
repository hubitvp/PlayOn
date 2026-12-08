# 🏟️ PlayOn

> PlayOn is a web application for organising amateur sports matches: players find games, join or queue for a spot, and rate each other so that reliable players are easy to spot.

![.NET Version](https://img.shields.io/badge/.NET-10.0-purple)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core_MVC-10.0-blue)
![EF Core](https://img.shields.io/badge/EF_Core-10.0-blueviolet)
![Database](https://img.shields.io/badge/SQL_Server-LocalDB-red)
![License](https://img.shields.io/badge/license-MIT-green)

---

## 📋 Table of Contents

- [About the Project](#about-the-project)
- [Technologies Used](#technologies-used)
- [Prerequisites](#prerequisites)
- [Getting Started](#getting-started)
- [Project Structure](#project-structure)
- [Architecture and Design Decisions](#architecture-and-design-decisions)
- [Features](#features)
- [Business Rules](#business-rules)
- [Usage](#usage)
- [Database Setup](#database-setup)
- [Seeding](#seeding)
- [Validation and Security](#validation-and-security)
- [Configuration](#configuration)
- [Testing](#testing)
- [Screenshots](#screenshots)
- [Additional Documentation](#additional-documentation)
- [License](#license)
- [Contact](#contact)

---

## 📖 About the Project

Organising a friendly football, basketball or padel game usually means a messy group chat: nobody knows who will really show up, and spots are lost when people cancel at the last minute. PlayOn turns that into a structured flow. An organiser books a free time slot at a venue and opens a match, players join (or wait in a queue when the match is full), and after the game the organiser records who attended. Players then rate each other, which builds a reliability score, while late cancellations and no-shows are tracked as strikes.

The project was built as the individual project of the **ASP.NET Advanced** course at SoftUni (October 2026) and is an original idea, not a course sample.

## PlayOn Demo

https://github.com/user-attachments/assets/380b6913-8147-435e-84a2-546f4b214721

---

## 🛠️ Technologies Used

| Technology                        | Version | Purpose                                    |
|-----------------------------------|---------|--------------------------------------------|
| ASP.NET Core MVC                  | 10.0    | Web framework (controllers, Razor views)   |
| ASP.NET Core Identity (+ UI)      | 10.0    | Users, roles, authentication               |
| Entity Framework Core             | 10.0    | ORM, migrations, seeding                   |
| Microsoft SQL Server (LocalDB)    | -       | Database                                   |
| Bootstrap                         | 5.x     | Responsive layout                          |
| Bootstrap Icons, Font Awesome     | 1.13 / 7.3 | Icons                                   |
| flatpickr                         | 4.6     | Date picker                                |
| jQuery + jQuery Validation        | -       | Client-side validation                     |
| LibMan                            | -       | Client-side library management             |
| MSTest + Moq + Coverlet           | -       | Unit and integration testing               |
| Microsoft.EntityFrameworkCore.Sqlite | 10.0  | SQLite-backed test database                |

---

## ✅ Prerequisites

- [.NET SDK 10.0](https://dotnet.microsoft.com/download)
- [Visual Studio 2022+](https://visualstudio.microsoft.com/) or [JetBrains Rider](https://www.jetbrains.com/rider/) (Visual Studio 2026 is also supported)
- SQL Server or SQL Server LocalDB (installed with Visual Studio)
- [Git](https://git-scm.com/)
- [LibMan CLI](https://learn.microsoft.com/aspnet/core/client-side/libman/) (`dotnet tool install -g Microsoft.Web.LibraryManager.Cli`), or Visual Studio, which restores client libraries on build

---

## 🚀 Getting Started

### 1. Clone the repository

```bash
git clone https://github.com/hubitvp/PlayOn.git
cd PlayOn
```

### 2. Restore dependencies and client-side libraries

```bash
dotnet restore
cd PlayOn.Web
libman restore
cd ..
```

Install the LibMan CLI if it is not already available:

```bash
dotnet tool install -g Microsoft.Web.LibraryManager.Cli
```

`libman restore` downloads Bootstrap, jQuery, Flatpickr, Bootstrap Icons and Font Awesome into `PlayOn.Web/wwwroot/lib`. The restored files are committed in the repository, so this step is normally only needed after changing `libman.json` or restoring a clean checkout.

For HTTPS development, trust the local development certificate:

```bash
dotnet dev-certs https --trust
```

### 3. Check the connection string

The default connection string in `PlayOn.Web/appsettings.json` points to LocalDB (`PlayOnDbContext`). Change it if you use another SQL Server instance (see [Configuration](#configuration)).

### 4. Run the application

```bash
dotnet run --project PlayOn.Web
```

On start-up the application applies all pending migrations and seeds the database automatically, so no separate `dotnet ef database update` is needed. The seed process creates repeatable demo data and skips records that already exist.

The app is available at `https://localhost:7078` or `http://localhost:5183`. **Use the HTTPS address**: the application cookie is `Secure`, so signing in over plain HTTP may fail in some browsers. The launch profiles use the `Development` environment and the fixed clock in `appsettings.Development.json`; a different environment uses the real clock (see [Application clock](#application-clock)).


---

## 📁 Project Structure

```
PlayOn/
│
├── PlayOn.Common/            # Constants, enums, validation attributes, shared helpers
├── PlayOn.Data.Models/       # Entities (ApplicationUser, Match, Venue, ...)
├── PlayOn.Data/              # DbContext, entity configurations, migrations, repository, seeding
├── PlayOn.Services.Data/     # Request data, response models, ServiceResponse, paging types
├── PlayOn.Services/          # Business logic: services, service contracts, data builders, constants
├── PlayOn.Services.Tests/    # Service unit and integration tests using MSTest, Moq and SQLite
├── PlayOn.Web.ViewModels/    # Input models and view models
├── PlayOn.Web/               # MVC controllers, Admin and Identity areas, Razor views, web data builders, JS/CSS
│   ├── Areas/Admin/          # Administration area (dashboard, users, sports, venues)
│   ├── Areas/Identity/       # Scaffolded Identity pages (two-step registration)
│   ├── ApiControllers/       # Notification counter endpoint
│   ├── Clock/                # Configurable application clock
│   ├── Controllers/          # Public MVC controllers
│   ├── DataBuilders/         # Map service response models to view models
│   ├── SeedData/             # playon-seed.json
│   └── Views/                # Razor views and partial views
├── PlayOn.Web.Tests/         # Web data-builder, formatter and HTTP integration tests using MSTest
├── PlayOn.Snapshots/         # Console tool that saves PNG snapshots of all pages (Playwright)
├── docs/                     # Project and technical PDF documentation and screenshots
└── PlayOn.slnx               # Solution
```

---

## 🧱 Architecture and Design Decisions

The solution is split into layers that only depend downwards:

```
PlayOn.Web  ──►  PlayOn.Services  ──►  PlayOn.Data  ──►  PlayOn.Data.Models
    │                  │                                          │
    ▼                  ▼                                          ▼
PlayOn.Web.ViewModels  PlayOn.Services.Data                 PlayOn.Common
```

| Layer | Responsibility |
|-------|----------------|
| **Data.Models** | Entities and their relationships. |
| **Data** | `PlayOnDbContext`, Fluent API configurations, migrations, generic `IRepository<T>`, data seeder. |
| **Services.Data** | Plain objects shared between the web and service layers: request data, response models, `ServiceResponse<T>`, `PageRequestData`, `PageResult<T>`. |
| **Services** | All business rules. Services use only repositories, never other services. |
| **Web.ViewModels** | Input models (with validation) and view models. |
| **Web** | Thin controllers, web data builders, views. |

Key design decisions:

- **Controller service boundaries.** Public and administration controllers use feature-specific service contracts and web data builders. A service uses only the repositories it needs and never calls another service. `MatchesController` combines match management with attendance operations through `IMatchService` and `IAttendanceService`.
- **One service call per action.** An action calls one service method, and everything the page needs (including filter options such as the list of sports) comes back in the response model.
- **`ServiceResponse<T>`** carries a status (`Success`, `InvalidInput`, `NotFound`, `Forbidden`, `TimeLocked`, `Conflict`) and validation errors, so controllers translate results to HTTP responses without exceptions for normal failures.
- **Data builders** convert input models to service request data and response models to view models. Dates, times and prices are formatted in one place (`IDisplayFormatter`).
- **Repository pattern.** `IRepository<T>` wraps `DbSet<T>`; services are therefore easy to test with fake repositories.
- **Projections.** Queries project straight into response models, so only the needed columns are loaded.
- **Pagination.** Every list uses a shared `PageRequestData` / `PageResult<T>` pair and a shared pagination partial that keeps the active filters in the links.
- **Concurrency.** `Match` has a `RowVersion`; joining and leaving run in serializable transactions with a bounded retry on conflicts and deadlocks.
- **Time handling.** All dates and times are venue-local and read through `TimeProvider`, so business rules can be tested with a fake clock and demonstrated with a fixed date (see [Configuration](#configuration)).
- **Constants instead of magic values.** Validation limits live in `PlayOn.Common`; service messages and rule numbers live in `PlayOn.Services/Constants`.
- **Silent correction, strict identifiers.** A bad page number or tab falls back to the default; a tampered `returnUrl` is ignored; Guid identifiers are validated strictly.

---

## ✨ Features

**Public visitors**
- [x] Home page with a hero search (sport, city, date) and upcoming matches
- [x] Browse and search matches (title, venue, sport, city, skill level, free spots, date) with sorting (soonest, cheapest, most spots)
- [x] Match details with the roster and organiser reliability
- [x] Venue slots that already host a match
- [x] Custom 404 and 500 pages

**Registered users**
- [x] Two-step registration (credentials, then profile) and login with ASP.NET Identity
- [x] Organise a match: pick a sport, court and free venue slot, set players, skill range and price
- [x] Join a match or the waiting list, leave a match, automatic promotion from the waiting list
- [x] "My matches" with Upcoming / Waiting list / Past / Cancelled tabs
- [x] Edit or cancel own match (cancellation reason, participants are notified)
- [x] Record attendance after the match and rate the other players (1–5 with an optional comment)
- [x] Player profiles: reliability score, attendance history, skills, comments
- [x] Edit own profile and sport skill levels
- [x] Notifications with an unread counter in the navigation bar

**Administrators** (`Admin` area, role `Administrator`)
- [x] Dashboard with key counts and upcoming matches
- [x] Users: search, filter by status, activate or deactivate, grant or revoke administrator rights
- [x] Sports: create, edit, delete (blocked while the sport is in use)
- [x] Venue slots: create, edit, soft delete and restore

**Technical**
- [x] More than 10 views, more than 5 controllers, 10 application domain entities plus Identity user and role
- [x] Pagination and search/filtering on all lists
- [x] Server-side and client-side validation, database constraints
- [x] Database seeding from a JSON file
- [x] AJAX notification counter (`GET /api/notifications`)

---

## 📐 Business Rules

| Rule | Value |
|------|-------|
| Booking window | A slot can be booked at least 3 days ahead |
| Match duration | 30–180 minutes in 15-minute steps |
| Players per match | 2–60, and not more than the court capacity |
| Price per player | 0–500 |
| Late cancellation | Leaving a joined spot less than 2 hours before the start is a strike |
| No-show | Marked by the organiser after the match and counts as a strike |
| Strike limit | 3 strikes within 60 days block joining for 14 days |
| Skill range | A player's skill for the sport must be within the match range |
| Overlap | A player cannot join two overlapping matches |
| Waiting list | When a spot opens, the first eligible waiting player is promoted and notified |
| Confirmation | A match becomes *Confirmed* when it reaches the minimum number of players |
| Attendance | Can be recorded only after the match has ended, once |
| Ratings | Score 1–5, only between players of a completed match, one per pair per match |
| Reliability | Shown after at least 3 records |

Match statuses: `Open → Confirmed → Completed`, or `Cancelled`. Participant statuses: `Joined`, `Waitlisted`, `Cancelled`, `Attended`, `NoShow`.

- A joined player becomes `Confirmed` in the match's participation flow when the minimum player count is reached.
- A cancelled match prevents further joining or waiting-list participation.
- An organiser cannot leave their own match through the participation flow.
- Attendance can only be submitted after the match has ended and only by the organiser or an administrator.
- Once attendance is recorded, the match becomes `Completed` and teammate ratings become available to attendees.

---

## 💻 Usage

```
1. Open the site and browse "Matches" or use the search on the home page.
2. Register at /Identity/Account/Register (step 1: e-mail and password, step 2: profile).
3. Open a match and press "Join". If it is full you are put on the waiting list.
4. Use "Organise" to create your own match on a free venue slot.
5. After your match ends, open it and choose "Mark attendance", then players can rate each other.
6. Administrators open "Admin" in the navigation bar to manage users, sports and venue slots.
```

Main routes:

| Route | Description |
|-------|-------------|
| `/` | Home page |
| `/Matches` | Search and list matches |
| `/Matches/Details/{id}/{slug}` | Match details |
| `/Matches/Create` | Organise a match |
| `/Participation/Mine` | My matches |
| `/Players/Details/{id}` | Player profile |
| `/Notifications` | Notifications |
| `/Venues` | Venue slots with matches |
| `/Admin` | Administration dashboard |
| `/api/notifications` | Unread notification count (JSON) |

Public routes allow anonymous browsing only where explicitly shown. Match management, participation, profiles and notifications require authentication. The complete administration area requires the `Administrator` role.

---

## 🗄️ Database Setup

The project uses **Entity Framework Core** with a Code-First approach and SQL Server. Migrations are applied automatically on start-up (`Database.MigrateAsync()`).

Entities:

| Entity | Description |
|--------|-------------|
| `ApplicationUser` / `ApplicationRole` | Identity user and role (Guid keys); profile data, reliability score, active flag |
| `Sport` | A sport with an icon and default player limits |
| `Court` | A playing court with surface, capacity and hourly price |
| `CourtSport` | Which sports a court supports (many-to-many) |
| `Venue` | One bookable slot: place, date, start time and opening hours; soft-deletable |
| `Event` | Links a match to its sport, court and venue slot |
| `Match` | The match itself; status, limits, skill range, price, `RowVersion` |
| `MatchParticipant` | A user in a match: status, join time, late-cancel flag |
| `SportPreference` | A user's skill level per sport |
| `PlayerRating` | A rating from one player to another for a match |
| `Notification` | A message for a user, optionally linked to a match |

Install the Entity Framework CLI if it is not already available:

```bash
dotnet tool install --global dotnet-ef
```

To add a migration after changing the model:

```bash
dotnet ef migrations add <Name> --project PlayOn.Data --startup-project PlayOn.Web
dotnet ef database update --project PlayOn.Data --startup-project PlayOn.Web
```

The `AddComments` migration only adds database column comments; it does not add a comments feature.

Startup migration is the normal development flow, so `database update` is optional for running the application. To reset a damaged LocalDB development database, stop the application and use SQL Server Object Explorer or remove the `PlayOn` database before restarting; migrations and seed data will recreate it on the next startup.

---

## 🌱 Seeding

On start-up `PlayOnDataSeeder` seeds the database from `PlayOn.Web/SeedData/playon-seed.json`. The file is excluded from Git (`.gitignore`) because it contains demo passwords. On a fresh clone it does not exist, so it is created from built-in defaults on the first run (with newly generated passwords) and kept between runs. Seeding is repeatable: records that already exist are skipped.

The seed data is meant to be used with the Development fixed clock (1 October 2026, 07:00). The generated six-month schedule is dated from the day the database is first seeded, so the number of upcoming matches differs between installations.

Seeded data (totals shown by the admin dashboard in the verification run):

- Roles `Administrator` and `User`
- 23 users (3 administrators, 20 users) with random passwords stored in the seed file
- 10 sports with courts, and 100 venue slots in Sofia, Plovdiv, Varna, Burgas and Ruse
- 93 matches in all statuses (60 upcoming, 2 cancelled) with participants, notifications and 56 ratings

**Attendance and rating demo data.** With the fixed clock every account can try both features:

- each account organises an open match, `PlayOn Attendance <name>`, that ended in September 2026 and is waiting for its attendance to be marked (the organiser and up to three other accounts are joined), and
- one completed match, `PlayOn History Rating Round`, was attended by every account and has no ratings yet, so every account can rate the other attendees.

The 23 demo accounts, including three administrator accounts, are written to `PlayOn.Web/SeedData/playon-seed.json` on the first run. Each entry contains an email and password. Open the generated file and use an entry marked `Role: "Administrator"` for local admin testing.

> ⚠️ The generated seed file contains demo account passwords in plain text. It is not committed to the repository. Use it only for development and demonstrations, and replace or remove all demo administrators before any public deployment.

---

## 🔒 Validation and Security

- **Server-side validation:** data annotations and `IValidatableObject` on input models; the same rules are re-checked in the services; invalid input never reaches the database.
- **Client-side validation:** jQuery Validation, including a custom adapter for the duration step.
- **Database level:** required columns, maximum lengths, unique indexes (for example sport name, user e-mail), decimal precision and foreign keys with restricted deletes.
- **CSRF:** `AutoValidateAntiforgeryToken` is applied globally; the AJAX helper sends the token.
- **XSS:** Razor encodes all output; no raw HTML is rendered from user input.
- **SQL injection:** only EF Core and parameterised queries.
- **Parameter tampering:** identifiers are strict Guids, ownership and role checks are done in the services, and a tampered `returnUrl` is ignored.
- **Authorization:** `[Authorize]` on the base controller, `[AllowAnonymous]` only on public pages, and `[Authorize(Roles = "Administrator")]` on the whole Admin area.
- **Cookies:** `HttpOnly`, `Secure`, `SameSite=Strict`; HTTPS redirection and HSTS outside development.
- **Error handling:** custom 404 and 500 pages and an exception handler; concurrency conflicts are shown as friendly messages.

---

## ⚙️ Configuration

Configuration uses ASP.NET Core environment overrides. `PlayOn.Web/appsettings.json` contains the production/default settings, and `PlayOn.Web/appsettings.Development.json` overrides selected values when the application runs in the `Development` environment.

### `appsettings.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=aspnet-PlayOn-484d4bb3-f9da-430a-8a61-c84d154fcb57;Trusted_Connection=True;MultipleActiveResultSets=true",
    "PlayOnDbContext": "Server=(localdb)\\mssqllocaldb;Database=PlayOn;Trusted_Connection=True;MultipleActiveResultSets=true"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Identity": {
    "Password": {
      "RequiredLength": 8,
      "RequireDigit": true,
      "RequireLowercase": true,
      "RequireUppercase": true,
      "RequireNonAlphanumeric": false,
      "RequiredUniqueChars": 4
    },
    "Lockout": {
      "Enabled": true,
      "MaxFailedAccessAttempts": 5,
      "DefaultLockoutMinutes": 15
    }
  }
}
```

| Setting | Purpose |
|---------|---------|
| `ConnectionStrings:DefaultConnection` | Default/legacy Identity connection string retained in configuration; the application explicitly uses `PlayOnDbContext` |
| `ConnectionStrings:PlayOnDbContext` | PlayOn application database connection string used by EF Core |
| `Logging:LogLevel` | Default and ASP.NET Core logging levels |
| `AllowedHosts` | Host-header allowlist; `*` allows any host |
| `Identity:Password:*` | Strict production password requirements |
| `Identity:Lockout:*` | Account lockout policy after failed sign-in attempts |

### `appsettings.Development.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=PlayOn;Trusted_Connection=True;MultipleActiveResultSets=true",
    "PlayOnDbContext": "Server=(localdb)\\mssqllocaldb;Database=PlayOn;Trusted_Connection=True;MultipleActiveResultSets=true"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "Clock": {
    "Mode": "Fixed",
    "StartAt": "2026-10-01T07:00:00"
  },
  "Identity": {
    "Password": {
      "RequiredLength": 3,
      "RequireDigit": false,
      "RequireLowercase": false,
      "RequireUppercase": false,
      "RequireNonAlphanumeric": false,
      "RequiredUniqueChars": 1
    },
    "Lockout": {
      "Enabled": false
    }
  }
}
```

The Development overrides use the `PlayOn` LocalDB database for both the Identity and application contexts. They also relax password requirements and disable account lockout for local development.

> ⚠️ Never use the Development identity policy or lockout policy in production.

### Application clock

The seed data is dated around October 2026, so Development can use a deterministic clock:

| Mode | Behaviour |
|------|-----------|
| `System` | Uses the real system clock; always forced outside `Development` |
| `Fixed` | Stops at `StartAt`; used by `appsettings.Development.json` |
| `Offset` | Starts at `StartAt` and then continues at real-time intervals |

An optional `TimeZoneId` selects the venue-local time zone. Without it, the application uses the server's local time zone.

The application clock is used by business rules; Identity cookie timestamps use `TimeProvider.System` so simulated Development time cannot expire or activate authentication cookies incorrectly.

Production should override configuration rather than edit checked-in JSON files. Environment variable syntax uses double underscores:

```bash
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__PlayOnDbContext=<production SQL Server connection string>
Identity__Password__RequiredLength=12
Identity__Lockout__MaxFailedAccessAttempts=5
AllowedHosts=<your-hostname>
```

On Windows PowerShell, set environment variables for the current process with:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ConnectionStrings__PlayOnDbContext = "Server=...;Database=PlayOn;..."
```

> ⚠️ **Never commit sensitive data** (real passwords, production connection strings, API keys). Use user secrets or environment variables for production secrets. The generated seed file is demo data only and must not be reused publicly.

---

## 🧪 Testing

The solution uses **MSTest** for service, data-builder and integration tests; controllers are tested through HTTP integration tests rather than by instantiating them. The test suites use Moq for isolated repository and service substitutes, SQLite for relational integration tests, and Coverlet for coverage collection.

| Test project | Focus |
|--------------|-------|
| `PlayOn.Services.Tests` | Service unit tests, SQLite-backed service integration tests and service data-builder tests |
| `PlayOn.Web.Tests` | Web data-builder and display-formatter tests, MVC integration tests that call controllers over HTTP through `WebApplicationFactory`, and a further set of service unit tests (`Controllers/Unit`) |

Run the complete suite:

```bash
dotnet test PlayOn.slnx
```

To run a single test project:

```bash
dotnet test PlayOn.Services.Tests/PlayOn.Services.Tests.csproj
dotnet test PlayOn.Web.Tests/PlayOn.Web.Tests.csproj
```

The business logic is written against interfaces (`IRepository<T>`, `TimeProvider`), allowing it to be tested with fake repositories and a controllable clock.

As a verification snapshot, the complete suite has passed with 877 service tests and 678 web tests. Test counts may change as coverage expands.

### Coverage

The course requires at least 65% coverage of the business logic in the services. Coverage reports of the unit tests (Coverlet, Cobertura) show about **97% line coverage of `PlayOn.Services`** (6,052 of 6,248 lines). The same runs cover little of `PlayOn.Data` and `PlayOn.Web`, which are exercised mainly by the integration tests.

To produce a fresh report:

```bash
dotnet test PlayOn.slnx --collect:"XPlat Code Coverage"
```

---

## 🖼️ Screenshots

The images below are real screenshots of the running application. All of them are in [`docs/screenshots`](docs/screenshots/) and were taken on 7 December 2026 with the `PlayOn.Snapshots` tool (see below).

| | |
|---|---|
| ![Home page](docs/screenshots/home.png)<br>**Home page** with the hero search and upcoming matches | ![Matches](docs/screenshots/matches.png)<br>**Matches** with search, filters, sorting and paging |
| ![Match details](docs/screenshots/details-organiser.png)<br>**Match details** as organiser: Edit and Cancel match | ![Organise a match](docs/screenshots/create.png)<br>**Organise a match** |
| ![Attendance](docs/screenshots/attendance.png)<br>**Mark attendance** after the match has ended | ![Ratings](docs/screenshots/ratings.png)<br>**Rate players** after a completed match |
| ![My matches](docs/screenshots/mine-past.png)<br>**My matches**, Past tab | ![Notifications](docs/screenshots/notifications.png)<br>**Notifications** |
| ![Admin dashboard](docs/screenshots/admin-dashboard.png)<br>**Admin dashboard** | ![Admin users](docs/screenshots/admin-users.png)<br>**Admin: users** |

### Taking the screenshots again

`PlayOn.Snapshots` opens every public, member and Admin page in a headless Chromium browser and saves a full-page PNG of each, plus an `index.html` overview. It signs in with demo accounts from the seed file.

```bash
# first run only: download the browser used by Playwright
dotnet run --project PlayOn.Snapshots -- --install

# start PlayOn.Web, take the snapshots (about 48 pages) and stop the site again
dotnet run --project PlayOn.Snapshots -- --start-app
```

Stop any other running copy of PlayOn.Web first (the tool refuses to start when the address is already in use). Pass `--help` to list all options.

---

## 📚 Additional Documentation

More detailed documents are in the [`docs/`](docs/) folder:

| Document | Contents |
|----------|----------|
| [PlayOn-Documentation.pdf](docs/PlayOn-Documentation.pdf) | Project documentation: goals, architecture, domain model, user and administrator guides with screenshots, business rules, security, seeding, configuration, installation, testing, known issues |
| [PlayOn-Technical-Documentation.pdf](docs/PlayOn-Technical-Documentation.pdf) | Technical reference: database entities and properties, generic repository, services and interfaces, controllers and actions, views, areas and routing |

> The pictures in the project documentation are real screenshots of the running application, taken with `PlayOn.Snapshots` on 7 December 2026.

---

## 📄 License

This project is licensed under the **MIT License**. See the [LICENSE](LICENSE) file for details.

---

## 📬 Contact

Author: [@hubitvp](https://github.com/hubitvp)

Project: [https://github.com/hubitvp/PlayOn](https://github.com/hubitvp/PlayOn)

---

*Built as the individual project of the **ASP.NET Advanced** course at SoftUni, October 2026.*
