# Backend Persistence Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Persist Identity accounts in PostgreSQL through a shared EF Core context and versioned migrations.

**Architecture:** Add `AgendaBarbearia.Infrastructure` as the host for `ApplicationDbContext`, Npgsql registration, and migrations. `AgendaBarbearia.Acesso` owns `BarberAccount`; the web host composes the context and Identity cookie services. Integration tests create an isolated PostgreSQL schema, apply migrations with `Database.Migrate()`, and verify Identity tables.

**Tech Stack:** .NET 10, EF Core 10.0.15, Npgsql EF provider 10.0.4, PostgreSQL 17, ASP.NET Core Identity, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-08-backend-design.md`

## Global Constraints

- Keep the target framework at `net10.0`; repo `global.json` pins SDK `10.0.404` with latest-patch roll-forward.
- PostgreSQL 17 is the only relational database for local development and integration tests.
- Test migrations with `Database.Migrate()`; never use `EnsureCreated()`.
- Keep database timestamps UTC.
- No public barber registration, customer UI, deployment configuration, or product AI.
- Run `docker compose up -d --wait`, `dotnet build`, `dotnet test`, and `dotnet format --verify-no-changes` before the PR.

## Review Focus

- A missing `ConnectionStrings:Default` must stop startup with a clear configuration error.
- Migration tests must use an isolated schema so they do not drop or reset the developer's local data.
- EF tooling must discover migrations in `AgendaBarbearia.Infrastructure` while using `AgendaBarbearia.Web` as the startup project.
- Cookie authentication must be registered before authorization middleware runs.

---

### Task 1: Identity persistence foundation

**Files:**
- Create: `src/Infrastructure/AgendaBarbearia.Infrastructure.csproj`
- Create: `src/Infrastructure/DependencyInjection.cs`
- Create: `src/Infrastructure/Persistence/ApplicationDbContext.cs`
- Create: `src/Infrastructure/Persistence/ApplicationDbContextFactory.cs`
- Create: `src/AgendaBarbearia.Web/Commands/ProvisionBarberCommand.cs`
- Create: `src/Modules/AgendaBarbearia.Acesso/BarberAccount.cs`
- Modify: `src/Modules/AgendaBarbearia.Acesso/AgendaBarbearia.Acesso.csproj`
- Modify: `src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj`
- Modify: `src/AgendaBarbearia.Web/Program.cs`
- Modify: `src/AgendaBarbearia.Web/appsettings.Development.json`
- Modify: `AgendaBarbearia.sln`
- Modify: `tests/AgendaBarbearia.Tests/AgendaBarbearia.Tests.csproj`
- Test: `tests/AgendaBarbearia.Tests/IdentityMigrationTests.cs`
- Create migration files under `src/Infrastructure/Persistence/Migrations/`
- Modify: `README.md`, `docs/arquitetura.md`, and add `docs/decisoes/003-persistencia-e-identity.md`

**Interfaces:**
- Produces `BarberAccount : IdentityUser<Guid>` with required `DisplayName` and `IsBookable` defaulting to `true`.
- Produces `ApplicationDbContext : IdentityDbContext<BarberAccount, IdentityRole<Guid>, Guid>`.
- Produces `IServiceCollection AddBarbeariaInfrastructure(this IServiceCollection, IConfiguration)` for Npgsql, migrations, Identity stores, and cookie authentication registration.

- [ ] **Step 1: Write the failing integration test**

Add `IdentityMigrations_CreateTablesAndPersistBarberProfileInPostgres`. It creates a unique schema, runs `context.Database.MigrateAsync()`, then asserts that `context.Users.CountAsync()` and `context.Roles.CountAsync()` both return zero. The connection uses `ConnectionStrings__Default`, falling back only to the local Compose connection string. The schema name is a random `test_<guid>` and cleanup drops only that quoted schema.

- [ ] **Step 2: Run the test and confirm the expected failure**

Run: `dotnet test tests/AgendaBarbearia.Tests --filter FullyQualifiedName~IdentityMigrations_CreateTablesAndPersistBarberProfileInPostgres`
Expected: FAIL to compile because `ApplicationDbContext` does not exist yet.

- [ ] **Step 3: Add Identity and infrastructure projects**

Create the Acesso account type and Infrastructure project. Add EF Core/Identity/Npgsql references at the versions in this plan; make Infrastructure reference Acesso; make Web reference Infrastructure. Keep Identity ownership in Acesso and migrations in Infrastructure.

- [ ] **Step 4: Implement context and service registration**

Implement `ApplicationDbContext` and `AddBarbeariaInfrastructure`. Configure `ApplicationDbContextFactory` for EF tooling, `Default` from environment or local Compose, ASP.NET Core Identity stores, and cookie authentication. Register authentication middleware before authorization in `Program.cs`. Add only a development-local connection string matching Compose; do not add production or deploy settings.

- [ ] **Step 5: Generate the initial Identity migration**

Run: `dotnet ef migrations add InitialIdentity --project src/Infrastructure/AgendaBarbearia.Infrastructure.csproj --startup-project src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj --output-dir Persistence/Migrations`
Expected: migration creates the standard Identity tables plus `DisplayName` and `IsBookable` on `AspNetUsers`.

- [ ] **Step 6: Apply and test migrations on real PostgreSQL**

Run: `docker compose up -d --wait`
Run: `dotnet test tests/AgendaBarbearia.Tests --filter FullyQualifiedName~IdentityMigrations_CreateTablesAndPersistBarberProfileInPostgres`
Expected: PASS against PostgreSQL 17; test cleans up only its unique schema and verifies the barber profile can be stored.

- [ ] **Step 7: Document the persistence boundary and local commands**

Implement `provision-barber` as an interactive command that reads the password without echo and creates the `Barber` role/account. Update the architecture doc and add ADR 003 for the shared context/migration assembly. Update README with the local migration and test commands. Keep this PR limited to the persistence and Identity foundation.

- [ ] **Step 8: Verify the full repository and commit**

Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`, and `docker compose up -d --wait`. Commit as `feat: add identity persistence foundation`.

## Self-review

- Spec coverage: this task implements the first delivery stage in the design; catalog and booking flows are intentionally deferred to later backend PRs.
- Failure coverage: missing config, isolated schema cleanup, migration discovery, and middleware ordering are called out in Review Focus; these will be checked in code and tests.
- Interface consistency: `ApplicationDbContext`, `BarberAccount`, and `AddBarbeariaInfrastructure` names are used consistently.
- Scope: one persistence/Identity deliverable; no booking entities or frontend behavior are added.



