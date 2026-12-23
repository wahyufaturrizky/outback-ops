# API (.NET 10)

- .NET 10 is Homebrew's keg-only `dotnet@10`. Before any `dotnet` command:
  `export PATH="/opt/homebrew/opt/dotnet@10/bin:$PATH" DOTNET_ROOT="/opt/homebrew/opt/dotnet@10/libexec"`
- Run: `docker compose up -d` at the repo root (PostgreSQL on port 5433), then `dotnet run --launch-profile http`
  in `src/Outback.Api` (port 5080). Tests: `dotnet test` (database `outback_test`, or `TEST_DATABASE`).
- Pin packages to 10.0.x. `dotnet add package` picks 11.x previews otherwise. Keep the build free of warnings.
- One folder per feature under `Features/`. Endpoints require a permission from `Common/Permissions.cs`, never a role.
- Workflow rules live in each feature's `Steps` table (`Common/Workflow.cs`). Add a step there, not an ad hoc endpoint.
- Enums are stored as text: never `OrderBy` an enum, rank it in the query.
- Schema change: `dotnet ef migrations add <Name> -o Data/Migrations`. Migrations run at startup.
- After changing an endpoint, run the tests: `Exported_contract_matches_the_code` fails and leaves the new contract in
  `TestResults/outback-api.yml`. Copy it to `docs/api/`. Declare an endpoint's own refusals with `.ProducesProblem(404)`;
  400, 401 and 403 are added by `Common/ApiContract.cs`.
