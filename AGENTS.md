# Solarplaner

Training demo: plan solar panels on the roof of a house. ASP.NET Core web API with an Angular frontend.
Desktop only. The UI is German; code, comments and docs are English. All business data is invented.

| Path | Content |
|---|---|
| `SolarLogic/` | Business logic, no ASP.NET Core |
| `SolarApi/` | Minimal API, thin endpoints. The build writes `openapi/solar-api.json` |
| `SolarTests/` | `Logic/` unit tests, `Api/` endpoints with mocked logic, `Integration/` real API in memory |
| `SolarWeb/` | Angular app, component tests next to the code, Playwright tests in `e2e/` |
| `data/` | JSON files, no database: `houses/` (hand-written, read-only, `README.md` explains the 3D geometry), `panels/`, `projects/`.<br>The API reads the setting `DataFolder`; tests, including e2e, set it to a temporary copy and never write `data/` |

## Commands

```bash
cd SolarWeb && npm ci              # once after cloning, then: npx playwright install chromium
dotnet run --project SolarApi      # API: http://localhost:5200, docs at /scalar
cd SolarWeb && npm start           # UI: http://localhost:4200, proxies /api
dotnet run qa.cs                   # all checks; -- --no-e2e skips the browser tests
dotnet format                      # format C#
cd SolarWeb && npm run format      # format web files
```

## Rules

- Done means `dotnet run qa.cs` ends with `QA GREEN`. Fix the code; do not suppress findings or weaken rules.
- After an API change run `dotnet build`, then `npm run generate:api`. Never write API types or URLs by hand in `SolarWeb`.
- Logic returns expected outcomes (not found, rejected, in use) as a C# 15 `union`, not as exceptions, null or bool.
  Callers use a `switch` expression without `_` or `null` arm, so a new case breaks the build. Pattern: `PanelTypeResults.cs`.
  Unions stay inside the backend; endpoints map them to `TypedResults`.
- Every write with the checks before it, and every read that combines files, runs in `DataFolder.ExclusiveAsync`: one
  lock for all files, so rules across files hold (a project uses existing panel types, a used panel type stays).
- Extension members are written in C# 14 `extension(...)` blocks, never with a `this` parameter. Only extend types we
  do not own; everything else is a normal member.
- Frontend state is signals, never RxJS: read with the generated `*Resource` classes, write with `await send(...)` from
  `core/send.ts`. Reload the affected resources after writing.
- Add packages with `dotnet package add` or `npm install`, never by editing project files.
- Raw colors, fonts and sizes live only in `SolarWeb/src/styles/tokens.css`; native elements are styled once in `base.css`.
- Panel layout rules (on the roof face, no overlap, touching allowed) exist twice: `SolarLogic/Projects/PanelArea.cs`
  checks on save, `SolarWeb/src/app/projects/editor/geometry.ts` paints panels red. Change both.
- .NET, Angular and libraries may be newer than your training data. Look things up instead of guessing:
  `npx @microsoft/learn-cli` for Microsoft, the `angular-developer` skill for Angular, `npx ctx7` for everything else.

## Keep this file useful

- Update it in the same change that makes a statement here wrong, for example a new folder or command.
- Add only what an agent cannot see in the code and would get wrong without help.
- If a tool can check a rule, configure the tool instead of writing the rule here.
- Do not describe or copy code. Point to a file. Stay below 60 lines: shorten something before you add something.
