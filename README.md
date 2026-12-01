# ChatRoom Legacy Code Exam

**Student:** Boyan Tsarski
**Class:** _(fill in your class)_

Solution of the Software Engineering exam on maintaining legacy code.
The starting point was the supplied SoftUni ChatRoom skeleton
(<https://github.com/Nik-Sun/ChatRoom-Legacy-Code-Exam>). The exam instructions
are in [docs/05.Working-with-Legacy-Code-Exam.docx](docs/05.Working-with-Legacy-Code-Exam.docx).

## Requirements

- **.NET 10 SDK** (LTS), version `__SDK_VERSION__` was used. Check with `dotnet --version`.
- An IDE that supports .NET 10 (Visual Studio 2026 or later, or JetBrains Rider), or just the .NET CLI.
- **SQL Server** for running the web application. The default connection string
  targets SQL Server Express **LocalDB**, which is installed with Visual Studio's
  "ASP.NET and web development" workload.
- No database is needed for the tests. They use the EF Core InMemory provider
  (`ChatRoom.Tests.Common/TestDb.cs`).

## Local database setup

The connection string is in `ChatRoom.WebApp/appsettings.json`:

```json
"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=ChatRoom;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
```

- With LocalDB, nothing has to be configured. On first start the application
  calls `Database.EnsureCreated()`, which creates the `ChatRoom` database and seeds the demo data.
- To use another SQL Server instance, change `Server=...` (for example
  `Server=.\SQLEXPRESS` or `Server=localhost,1433;User Id=...;Password=...`).
  Don't commit real credentials. Put them in user secrets instead:
  `dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<connection string>" --project ChatRoom.WebApp`.
- If a database created by the old .NET 6 version already exists, delete it
  (for example in SQL Server Object Explorer) so it is recreated with the current seed.

Demo accounts (password = username):

| Username | Password |
| --- | --- |
| guest | guest |
| guest2 | guest2 |
| maria | maria |

## Build, test and run

From the solution directory:

```text
dotnet restore ChatRoom.sln
dotnet build ChatRoom.sln
dotnet test ChatRoom.sln
dotnet run --project ChatRoom.WebApp
```

The launch profile uses `https://localhost:13369` and `http://localhost:13370`.
In Visual Studio, set `ChatRoom.WebApp` as the startup project and press F5.
Run the tests from Test Explorer.

## What was changed

### 1. Framework upgrade (.NET 6 → .NET 10 LTS)

- All five projects (`ChatRoom.Data`, `ChatRoom.Services`, `ChatRoom.WebApp`,
  `ChatRoom.Tests.Common`, `ChatRoom.Tests`) now target `net10.0`.
- All EF Core / ASP.NET Core packages are aligned to **10.0.15**. Previously
  they were mixed 6.0.11, 6.0.10 and 7.0.0 (InMemory):

| Package | Before | After |
| --- | --- | --- |
| Microsoft.EntityFrameworkCore | 6.0.11 | 10.0.15 |
| Microsoft.EntityFrameworkCore.SqlServer | 6.0.11 | 10.0.15 |
| Microsoft.EntityFrameworkCore.InMemory | 7.0.0 | 10.0.15 |
| Microsoft.EntityFrameworkCore.Tools | 6.0.11 | 10.0.15 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 6.0.11 | 10.0.15 |
| Microsoft.AspNetCore.Identity.UI | 6.0.11 | 10.0.15 |
| Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore | 6.0.11 | 10.0.15 |
| Microsoft.NET.Test.Sdk | 17.1.0 | 18.8.1 |
| NUnit | 3.13.3 | 4.6.1 |
| NUnit3TestAdapter | 4.2.1 | 6.2.0 |
| NUnit.Analyzers | 3.3.0 | 4.4.0 |
| coverlet.collector | 3.1.2 | 6.0.4 |
| Moq | 4.18.3 | 4.20.72 |

- Removed obsolete or unused packages:
  - `Microsoft.AspNetCore.Identity` 2.2.0. This is an old ASP.NET Core 2.x package; its types now come from the shared framework and `Identity.EntityFrameworkCore`.
  - `Microsoft.AspNetCore.Mvc.Razor.RuntimeCompilation`. It was never used in `Program.cs` and is deprecated in .NET 10.
  - `Microsoft.VisualStudio.Web.CodeGeneration.Design`. This is a scaffolding-only tool that isn't needed to build or run.
- Added `TrustServerCertificate=True` to the connection string. Newer
  Microsoft.Data.SqlClient versions encrypt connections by default, and local
  SQL Server instances use a self-signed certificate.
- Tests use the NUnit 4 constraint model (`Assert.That`), because the classic
  `Assert.AreEqual` style was moved out of the core NUnit 4 API.

### 2. Refactoring

- **Service layer**: `ChatService`, `HomeService`, `MessageService` and
  `UserService` (in `ChatRoom.Services`) contain all database access and
  business logic. They are used through `IChatService`, `IHomeService`,
  `IMessageService` and `IUserService` and registered as scoped services in `Program.cs`.
- **Models** were moved from `ChatRoom.WebApp/Models` to
  `ChatRoom.Services/Models` (`ChatRoom.Services.Models.ChatRoom`, `.Home`,
  `.Message`), and `ChatRoom.WebApp` now references `ChatRoom.Services`.
- **Controllers** no longer use `ApplicationDbContext`. They only handle
  requests, model validation, authorization checks and HTTP responses.
- **Async**: all database operations use EF Core async methods (`FindAsync`,
  `ToListAsync`, `FirstOrDefaultAsync`, `AnyAsync`, `SaveChangesAsync`, ...) and
  are awaited all the way through the services and controller actions. No
  `Task.Run`, `.Result` or `.Wait()` was added.
- Deleting a room also removes its memberships and messages.

### 3. Room membership management

- Only the room owner can open **Add** / **Remove**, and this is checked on the
  server (401 for non-owners, 404 for missing rooms or users).
- **Add User** lists users who are not yet members. The POST action adds the
  selected user and rejects duplicates.
- **Remove User** (new GET/POST actions and `RemoveUser.cshtml`) lists the
  room's members except the owner, who can't remove themselves. The POST
  action removes the selected membership.
- The membership logic is in `UserService` (`AddUserToRoomAsync`,
  `RemoveUserFromRoomAsync`). It validates room, owner and user and returns a
  `MembershipResult`. Invalid requests don't change any data and show an
  error message on the form.
- After a successful change, the user is redirected to the room page, which
  shows the up-to-date member list.

### 4. Tests

`ChatRoom.Tests` contains NUnit tests for every service operation. They inherit
`UnitTestsBase` and use `TestDb`, and each test gets its own InMemory database.
They cover:

- room details, create, edit, delete (including invalid rooms)
- a user's rooms
- message creation
- users available to add or remove
- adding and removing members, duplicate adds, invalid room or user, the owner
  can't be removed, and a non-owner can't manage another user's room

## Source

Original teaching material: SoftUni / Software University, Software Engineering
course, Working with Legacy Code exam skeleton. The original ChatRoom project
is at <https://github.com/SoftUni/ChatRoom>. Existing third-party license files
are retained in `ChatRoom.WebApp/wwwroot/lib`.
