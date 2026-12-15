# RestaurantOS

[![CI](https://github.com/sh3ngelia/RestaurantOS/actions/workflows/ci.yml/badge.svg)](https://github.com/sh3ngelia/RestaurantOS/actions/workflows/ci.yml)

A restaurant management system for a full evening of service: from the reservation book to the closed bill, with live kitchen and bar displays and a separate view for every role in the restaurant.

**Backend:** C# · ASP.NET Core (.NET 10) · EF Core · PostgreSQL · SignalR

**Frontend:** React · TypeScript · Vite · Tailwind CSS

> Learning project, in development since September 2026. Current version: **v1.1**.

<!-- Screenshots: save images in docs/screenshots/ and link them here, for example:
![Kitchen display](docs/screenshots/kitchen-display.png)
-->

---

## Features

### One app, six roles

Every role has its own dashboard and only the modules it needs. Permissions are enforced by the API; the UI only hides what the API would refuse anyway.

| Role | What they do in the app |
|---|---|
| **Host** | Floor plan, seating guests, holding tables, the reservation book |
| **Waiter** | Taking orders, sending rounds, firing courses, serving, closing bills, clearing tables |
| **Kitchen** | Kitchen display for their station, the kitchen pass, marking dishes as sold out ("86") |
| **Bar** | Bar display, marking drinks as sold out |
| **Manager** | Everything above, plus menu, stations, tables and staff management |
| **Accountant** | Role is in place; payments and reports are on the roadmap |

### The service flow

- **Reservations:** day view, double-booking protection (a booking blocks its table for two hours), capacity checks, confirm / seat / reschedule / cancel, and no-show (only once the booking time has passed).
- **Tables:** live floor plan. A table turns *Reserved* automatically 45 minutes before a booking and is held for up to 20 minutes for late guests. Hosts can also hold a table manually.
- **Orders:** an order is an open tab sent in rounds. Items belong to courses (starter, main, dessert); later courses wait until they are fired ("Fire mains"), while drinks go to the bar straight away. Waiters can seat walk-ins simply by starting an order.
- **Kitchen and bar displays:** each station sees only its own tickets, with timers, allergens, upcoming held courses and an *All day* count per dish. The kitchen pass sees every kitchen item and can fire the next course. When food is ready, the waiter gets a notification instantly.
- **Menu:** categories, dishes, prices, the 14 EU allergens (LMIV) and configurable stations (Grill, Cold, Pastry, Bar, ...). Kitchen and bar can mark items on their own side as sold out.
- **Staff:** create accounts, change roles, deactivate, reset passwords.
- **Dashboard:** live numbers per role: covers tonight, tables seated, open tickets, items sold out, average ticket time.

### Business rules enforced on the server

- An item that was 86'd after the waiter added it can't be sent to the kitchen.
- A table with an open order can't be cleared; a table with upcoming bookings can't be deleted.
- Once items have been sent, an order can't be cancelled. A manager can void it, with a reason.
- A waiter with open orders can't be deactivated; the last active manager can't be removed; nobody can change their own role or lock themselves out.
- Kitchen staff can't see bar tickets and vice versa, and each side can only 86 its own items.
- Order numbers (`261207-001`) restart every day at local midnight (Europe/Berlin).

---

## Tech stack

| Area | Technologies |
|---|---|
| Backend | C#, ASP.NET Core (.NET 10), Entity Framework Core 10, Npgsql |
| Database | PostgreSQL 16 (Docker), EF Core migrations |
| Auth | JWT bearer tokens, BCrypt password hashing, role-based authorization |
| Validation | FluentValidation |
| Real time | SignalR |
| API docs | OpenAPI + Swagger UI |
| Frontend | React 19, TypeScript (strict), Vite, Tailwind CSS 4, shadcn/ui, TanStack Query, React Router |
| Tooling | Docker Compose (PostgreSQL + pgAdmin), Git with a feature-branch workflow, User Secrets |

---

## Architecture

Clean Architecture with four projects. Dependencies point inwards: the domain knows nothing about the database or the web.

```mermaid
flowchart LR
    API["RestaurantOS.API<br/>controllers, SignalR hub, error handling"] --> APP["RestaurantOS.Application<br/>services, DTOs, validators, interfaces"]
    API --> INFRA["RestaurantOS.Infrastructure<br/>EF Core, repositories, JWT, seeders"]
    INFRA --> APP
    APP --> DOMAIN["RestaurantOS.Domain<br/>entities and business rules"]
```

**Design decisions**

- **Rich domain model.** Entities protect their own rules: private setters, and state changes only through methods that check them. `Order` is an aggregate root; order items are only changed through it.
- **Repository and Unit of Work.** One `SaveChangesAsync` per use case, so changes that belong together commit together (for example, a guest arrives: the reservation and the table change in one transaction).
- **DTOs everywhere.** Entities never leave the API, so password hashes and internal fields are never exposed.
- **Snapshot pattern.** Order lines store the price, name, station and allergens at the moment of ordering, so editing the menu never changes past bills.
- **Derived state.** *Reserved* on the floor plan is calculated from upcoming bookings instead of being stored, so it can't get out of sync.
- **Real-time updates as signals.** SignalR only says that something changed (`OrderChanged`, `FloorChanged`, `MenuChanged`, `ItemReady`), and screens reload the data over REST. A missed message can't leave a screen showing wrong data. Connections are grouped per station, kitchen pass and floor.
- **Authorization on the server.** Role checks on every endpoint, plus per-station rules in the services. Hiding a button in the UI is never the only protection.
- **Consistent errors.** One global handler returns ProblemDetails: 400 with per-field validation errors, 400 for broken business rules, 403, 404 and 409.
- **Soft delete** with global query filters and filtered unique indexes, client-generated GUID keys, and EF Core migrations for every schema change.

---

## Getting started

**Prerequisites:** .NET 10 SDK, Node.js 20.19+ or 22.12+, Docker Desktop and the EF Core CLI (`dotnet tool install --global dotnet-ef`).

**1. Start the database**

```bash
docker compose up -d
```

PostgreSQL runs on `localhost:5432`, pgAdmin on http://localhost:5050.

**2. Configure secrets** (stored with User Secrets, never committed)

```bash
cd backend/src/RestaurantOS.API
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=restaurantos;Username=postgres;Password=postgres"
dotnet user-secrets set "JwtSettings:Secret" "<a long random string, at least 64 characters>"
dotnet user-secrets set "Seed:ManagerEmail" "manager@restaurantos.local"
dotnet user-secrets set "Seed:ManagerPassword" "<choose a password>"
dotnet user-secrets set "Seed:StaffPassword" "<choose a password>"
cd ../../..
```

**3. Create the database schema**

```bash
dotnet ef database update --project backend/src/RestaurantOS.Infrastructure --startup-project backend/src/RestaurantOS.API
```

**4. Run the API**

```bash
dotnet run --project backend/src/RestaurantOS.API --launch-profile https
```

The API runs on https://localhost:7219, with Swagger UI at https://localhost:7219/swagger. In Development, the first start fills the empty database with a demo restaurant: 6 stations, 5 menu categories, 16 dishes with allergens, 8 tables and the staff accounts below.

**5. Run the frontend**

```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:5173.

**Demo accounts** (passwords are the values you set in step 2)

| Email | Role | Password |
|---|---|---|
| `manager@restaurantos.local` | Manager | `Seed:ManagerPassword` |
| `sara@restaurantos.local` | Host | `Seed:StaffPassword` |
| `lukas@restaurantos.local` | Waiter | `Seed:StaffPassword` |
| `mia@restaurantos.local` | Kitchen | `Seed:StaffPassword` |
| `tom@restaurantos.local` | Bar | `Seed:StaffPassword` |
| `clara@restaurantos.local` | Accountant | `Seed:StaffPassword` |

To see the live updates, sign in with different roles side by side, for example a normal window, a private window and a second browser.

---

## Running the tests

Docker must be running: the integration tests start their own PostgreSQL container with Testcontainers. They don't use your database or your User Secrets.

```bash
cd backend
dotnet test
```

---

## API overview

| Endpoint | Purpose |
|---|---|
| `/api/auth` | Sign in, current user |
| `/api/menu/categories`, `/api/menu/items` | Menu, prices, allergens, availability |
| `/api/stations` | Kitchen and bar stations |
| `/api/tables` | Floor plan and table status |
| `/api/reservations` | Reservation book |
| `/api/orders` | Orders, rounds, courses, serving, closing, voiding |
| `/api/kitchen` | Station and pass tickets, ticket-time stats |
| `/api/staff` | Staff accounts and roles |
| `/hubs/kitchen` | SignalR hub for live updates |

Full, interactive documentation is available in Swagger UI while the API is running.

---

## Project structure

```
RestaurantOS/
├── backend/
│   ├── RestaurantOS.slnx
│   ├── src/
│   │   ├── RestaurantOS.Domain/            entities, enums, business rules
│   │   ├── RestaurantOS.Application/       services, DTOs, validators, interfaces
│   │   ├── RestaurantOS.Infrastructure/    EF Core, migrations, repositories, JWT, seeders
│   │   └── RestaurantOS.API/               controllers, SignalR hub, error handling
│   └── tests/
│       ├── RestaurantOS.Domain.Tests/      unit tests for the domain rules
│       └── RestaurantOS.IntegrationTests/  API tests against PostgreSQL (Testcontainers)
├── frontend/                               React client (details in frontend/README.md)
└── docker-compose.yml                      PostgreSQL and pgAdmin
```

---

## Roadmap

**v1.0 (done):** the complete service flow, from reservation to closed bill, with live kitchen and bar displays.

**v1.1 (done):** domain unit tests and PostgreSQL integration tests (37 tests), CI with GitHub Actions, and the backend moved to `backend/src` and `backend/tests`.

Next:

- [x] Automated tests: xUnit for the domain rules, integration tests with Testcontainers
- [x] Continuous integration with GitHub Actions
- [ ] Deployment (Docker, EU hosting)
- [ ] Refresh tokens and rate limiting on sign-in
- [ ] Payments: cash and card, split bills, tips, end-of-day close (a real POS in Germany also needs a certified TSE under KassenSichV)
- [ ] Staff chat and table assignment per waiter
- [ ] QR menu (German and English) and online booking
- [ ] Recipes and stock, food cost, HACCP log
- [ ] Reports and exports

---

## About

Built by Davit as a learning project. Many of the workflows (courses, the pass, "86", allergens) come from real restaurant kitchen experience. The backend was developed step by step while learning C# and .NET; the frontend was built with AI assistance from specifications I wrote, and every feature was tested by hand.

https://www.linkedin.com/in/davit-shengelia/
