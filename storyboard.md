<!--
Presenter notes for the live demo. Agents: this file is NOT a task list. Implement only what the
user asks in the current prompt; never build features from later prompts in advance.
-->

# Storyboard: Solarplaner live demo

A coding agent turns a minimal starter into a planner for solar panels: choose a house, select a roof
surface in 3D, place panels in 2D, get the price. The point is agentic coding on a solid foundation,
not a real PV design tool. All products and prices are invented.

**Status:** starter tested, prompts not rehearsed.

| # | Prompt | New for the audience |
|---|---|---|
| 1 | Maintain solar panels | A full vertical slice, with files instead of a database |
| 2 | Maintain projects | Relations, rules across files, reading the house models |
| 3 | 3D and 2D editor | Geometry, a library the agent must look up, visual self-checks |
| 4 | Calculation | A business rule, a page a customer can read |

## What the starter gives the agent

Show this first (5 minutes). The business logic is adding two numbers, so everyone can follow one call through
all layers: signals → generated API client → proxy → endpoint → logic, and the tests at each level.

- **Rules are code, not prose:** compiler, analyzers, IDE code style and banned APIs fail the build; strict
  TypeScript and type-aware ESLint do the same for the frontend. Live proof: write `var now = DateTime.Now;`
  in `Calculator.cs` and build. The error message names the replacement.
- **Current C# is the default:** `AddResult.cs` is a union (C# 15) of all outcomes. Live proof: add a third case and build;
  the endpoint no longer compiles until it handles it. `CalculatorEndpoints.cs` uses an extension block (C# 14).
- **Signals, no RxJS:** the calculator has no button. Typing changes a signal, the generated `httpResource` client sends the
  request and cancels the previous one. Live proof: import something from `rxjs` and run `npm run lint`. The only
  bridge is `core/send.ts`, because Angular's `HttpClient` still returns observables for writing requests.
- **The API contract is generated:** build writes the OpenAPI file, the Angular client comes from it. Rename a
  property in C# and the frontend no longer compiles.
- **One command decides what "done" means:** `dotnet run qa.cs`.
- **`AGENTS.md` is a short map** that tells the agent to keep it up to date. Check its diff after each prompt.
- **Houses are prepared** in `data/houses`: flat, saddle and hip roof as corner points and named faces.

## Before the demo

```bash
git switch main && git status                # clean, at tag "starter"
(cd SolarWeb && npm ci && npx playwright install chromium)   # once per machine
dotnet run qa.cs                             # QA GREEN, also warms up all caches
dotnet run --project SolarApi                # terminal 1: API on :5200
cd SolarWeb && npm start                     # terminal 2: UI on :4200
```

Browser at 1920×1080 on http://localhost:4200. Start the agent in the repository root.

**In every diff, check:** outcomes are unions and no `switch` on them has a `_` arm; `extension(...)` blocks instead of `this`
parameters (no tool checks these two); no state in the frontend outside of signals.

**After every prompt:** restart the API and `npm start` (the API client is generated on start), show the result, look at the
diff, then commit (`git add -A && git commit -m "Prompt 1: solar panels"`). A commit per prompt is the safety net:
if a prompt goes wrong, `git stash -u` and try again.

---

## Prompt 1: Maintain solar panels

**Show:** the agent copies the pattern of the calculator through all layers and adds tests at each level.

```text
Add a page "Module" to maintain solar panel types in a table. Follow the structure of the
calculator through all layers, then delete the calculator and everything that belongs to it.

Panel type: id, name, width and height in mm, power in Wp, weight in kg, price in EUR (net).
The efficiency in % is calculated by the backend, never stored:
power / (area in m² × 1000 W/m²).

- Storage: one JSON file per panel type, data/panels/<id>.json. No database. The data folder
  is configurable; automated tests (including e2e) work on a temporary folder, never on data/.
- The id is derived from the name when a panel type is created and never changes. It is also
  the file name, so nothing a client sends may lead to a file outside of data/panels.
- List, create, edit and delete. Editing happens in a form below or beside the table, deleting
  asks for confirmation. Validation in the backend, with helpful messages in the form.
- Numbers formatted for German readers.

Create these panel types as files:

| Name           | Width | Height | Wp  | kg   | EUR    |
|----------------|-------|--------|-----|------|--------|
| Kompakt 300    | 1000  | 1400   | 300 | 16.0 | 79.00  |
| Standard 430   | 1100  | 1750   | 430 | 21.5 | 95.00  |
| Premium 460    | 1100  | 1800   | 460 | 22.0 | 139.00 |
| Glas-Glas 450  | 1150  | 1750   | 450 | 25.0 | 119.00 |
| XXL 600        | 1150  | 2300   | 600 | 32.5 | 149.00 |
```

**Expected:** table with five rows; Standard 430 has an efficiency of 22,3 %. Commit, change a price in the
UI and run `git diff data`: the storage is readable and has a history. Undo it with `git restore data`.

**Talk about:**
- The prompt describes behavior and limits, not classes. The structure comes from the starter.
- File names from user input are a classic security hole (`../../`). Ask: would the agent have thought of it without the
  sentence in the prompt? Look for the test.
- Saving can succeed, find nothing, or be rejected. Look for the union in the logic and its `switch` in the endpoint.
- The table reads with a resource, the form writes with `send()` and then reloads the resource.
- Two users save the same panel type at the same time. What does the code do? What would be good enough here?

## Prompt 2: Maintain projects

**Show:** plan mode. Let the agent plan first, discuss the plan with the group, then start.

```text
Add a page "Projekte" to maintain projects in a table. A project is a house with solar panels
on its roof surfaces.

Project: id, name, customer (optional), house, and a list of placed panels. A placed panel has
a panel type, a roof surface of the house, x and y in mm, and an orientation (portrait or
landscape). x and y are the lower left corner of the panel in the 2D coordinate system of the
roof surface, see data/houses/README.md.

- Houses are read-only and come from data/houses. Test that all house files follow the rules
  in data/houses/README.md.
- Storage like panel types: data/projects/<id>.json.
- The list shows name, customer, house, number of panels and total power in kWp. Create and
  delete projects here.
- A project opens on its own page (/projekte/<id>): edit name, customer and house, and the
  placed panels in a table (add, change, remove). One "Speichern" button saves everything.
- The backend rejects unknown houses, roof surfaces and panel types. A panel type that is used
  in a project cannot be deleted; the message says in which projects it is used.
- Changing the house of a project with panels removes the panels, after a confirmation.
- Do not check yet whether panels overlap or fit on the roof.

Create two projects as files:
- "Einfamilienhaus Huber", customer "Familie Huber", saddle-roof, 12 × Standard 430 in portrait
  on roof-south: 2 rows with 6 panels, x = 500 + n × 1150, y = 500 and y = 2300
- "Neubau Wagner", no customer, hip-roof, no panels
```

**Expected:** "Einfamilienhaus Huber" shows 12 panels and 5,16 kWp. Deleting "Standard 430" on the page "Module" is
refused and names the project.

**Talk about:**
- "In use" carries data: the union case holds the project names. With an exception or a `bool`, where would they go?
- Typing coordinates into a table is awkward. Good: it shows why the next step is worth it, and the data model is already tested.
- Reading the plan costs two minutes. A wrong data model costs the rest of the demo.

## Prompt 3: 3D and 2D editor

**Show:** the hardest prompt. The agent looks up three.js, writes the geometry as pure functions with tests first,
and checks its own result in the browser.

```text
Replace the table of placed panels on the project page with a graphical editor: the house in 3D
on the left, the selected roof surface in 2D on the right. Both always show the same, unsaved state.

3D view (three.js):
- The house with walls and roof surfaces in different colors. Rotate and zoom with the mouse.
- Clicking a roof surface selects and highlights it. The surfaces can also be selected in a
  list next to the view (for keyboard users and tests).
- Panels are shown as thin boxes on the roof, read-only. They follow every change in 2D immediately.

2D view (SVG):
- The outline of the selected roof surface, seen from outside, eave at the bottom, with its
  dimensions. It can be a rectangle, a trapezoid or a triangle.
- A list of the panel types with their size and power. Drag one onto the roof to place it.
- Drag placed panels to move them. Positions snap to a 50 mm grid.
- Click selects a panel, R rotates it by 90°, Delete removes it. Buttons do the same.
- Panels that overlap or are not completely on the roof are red. They can be placed, but not
  saved: the backend checks the same rules and rejects the project. Touching is allowed.

How to build it:
- Put the geometry (roof to 2D, 2D to 3D, overlap, inside) into pure functions with unit tests,
  before you build the views.
- Pointer events and SVG, no drag-and-drop library. Load three.js only on this page.
- One Playwright test: drag a panel onto the roof, save, reload, the panel is still there.
- Look at screenshots of all three houses before you say it is done. Panels must lie on the
  roof, on every side of the house.
```

**Expected:** open "Einfamilienhaus Huber": two rows of panels on the south roof. Drag one over another: red in both views,
saving is refused. Open "Neubau Wagner", select the triangle "Dach Ost" in 3D and place a panel; near the tip it turns red.

**Check by hand:** panels on the north side. If a coordinate system is mirrored, this is where you see it. On the saddle roof, every
surface is exactly 10 × 5 m; on the hip roof, all surfaces are 5 m deep.

**Talk about:**
- Two views, one signal with the placed panels. Why is there no code that synchronizes 2D and 3D?
- "Look at screenshots" closes the loop. Without it, the agent can only hope that 3D is right.
- The same rule exists in C# and TypeScript. Why accept this here? What are the alternatives?
- Good moment to interrupt the agent once and steer it.

## Prompt 4: Project calculation

**Show:** a small prompt with a precise business rule. The rest is already there.

```text
Add a page "Kalkulation" for a project (/projekte/<id>/kalkulation), with a link on the project
page. It is calculated by the backend from the saved project.

- One line per panel type: name, quantity, power, unit price, line total.
- Totals: number of panels, power in kWp, weight in kg.
- A matching inverter as another line: the smallest one whose maximum power is at least the
  power of all panels. If even the largest one is too small, there is no inverter in the total,
  and the page says clearly that the system needs individual planning.
- Total price net, VAT 20 %, total price gross. Round to cents only where money is shown.
- A project without panels has no calculation; say so instead of showing zeros.
- The planner shows this page to the customer: it must read like an offer, not like a data
  grid, and it must print well on A4 without navigation and buttons.

Inverters (read-only, data/inverters.json):

| Name    | max. kWp | EUR     |
|---------|----------|---------|
| Eco 3   | 4.5      | 690.00  |
| Eco 5   | 7.5      | 890.00  |
| Pro 8   | 12.0     | 1290.00 |
| Pro 10  | 15.0     | 1490.00 |
| Pro 15  | 22.5     | 1990.00 |
```

**Expected** for "Einfamilienhaus Huber":

| | |
|---|---|
| 12 × Standard 430 | 1.140,00 € |
| Eco 5 | 890,00 € |
| 5,16 kWp, 258 kg | |
| Total net | 2.030,00 € |
| VAT 20 % | 406,00 € |
| Total gross | **2.436,00 €** |

**Talk about:**
- "Matching inverter" or "needs individual planning", "calculation" or "no panels": rules with two outcomes are unions again.
- Numbers you know in advance are the best test. Look at the limits: exactly 4.5 kWp, and more than 22.5 kWp.
- "Reads like an offer" is taste, not a rule. This is where the human reviews.

---

## If time is short

- Skip prompt 4 first; prompt 3 is the better ending.
- In prompt 3, drop "R rotates" and the red marking, and add them as small follow-up prompts.
- Do not skip prompt 2: the editor needs its data model.

## Ad-hoc prompts

- "Add a button that fills the selected roof surface with as many panels of one type as possible."
- "Show power, price and inverter live next to the editor."
- "Add a house with a shed roof." (one JSON file, no code)
- "Let me duplicate a project to compare two variants."
- "Review the last commit critically. What would you reject in a pull request?"
