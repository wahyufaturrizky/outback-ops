# Solution design

All seven menus are built and run locally against PostgreSQL. See [Not built](#not-built) for what a production
system would still need.

## The brief, answered

| Ask | Answer |
| --- | --- |
| Vue web app with an oil and gas look | Vuetify 4 with two custom themes: `outback` (sand and red earth) and `outbackNight` (deep teal). Barlow Condensed for figures, as on a control-room screen. |
| Animated sign-in: pumpjack, kangaroo, truck | A low-poly 3D outback at sunset, drawn with Three.js. The pumpjack nods, a tanker drives in and loads at the tanks, and a kangaroo and joey hop through. It stands still for people who ask for reduced motion. Without WebGL, a flat SVG scene takes its place. |
| 3D for each menu | Seven scenes drawn from the page's own data, and a small 3D picture beside each menu name. Every figure in a scene is also on the page as text, and **Hide 3D** turns the scenes off. See [3D scenes](#3d-scenes). |
| Demo users like the previous project | Five people, one per role, each a one-click button with a shared demo password. |
| .NET backend | .NET 10 (long-term support), ASP.NET Core minimal APIs, EF Core and PostgreSQL. |
| Auth with roles, login and register | Email and password with ASP.NET Core's `PasswordHasher`, JWT bearer tokens, six roles mapped to permissions. |
| RBAC with free Microsoft sign-in | Microsoft Entra ID proves who someone is. Their role lives in our database, so it works for any Microsoft account and costs nothing. See [Microsoft sign-in](#microsoft-sign-in). |
| Neon, GitHub, Vercel | Neon for PostgreSQL, GitHub Actions for CI, Vercel for the web app. The API is on Railway, because Vercel cannot run .NET and Render needs a card. See journal scenarios [2](ai-journal.md#2-vercel-cannot-run-net) and [10](ai-journal.md#10-no-card-for-the-api). |

## 3D scenes

| Menu | What the scene shows | Click |
| --- | --- | --- |
| Operations | The whole site: tanks fill with yesterday's oil against the 7-day average, crates are open work orders | A place opens its page |
| Wells | Every well on its field's plot, coloured by status. Rod pumps nod at their live strokes per minute | A well opens |
| Work orders | The five steps from raised to completed, one crate for each order | |
| Permits to work | One person for each open permit. Only active permits are past the gate | A person opens the permit |
| HSE | One plinth for each type of report, higher for more reports | |
| Emissions | One tube for each facility, with a ring at its Safeguard baseline | |
| Users & roles | One podium for each role, higher for more permissions | A podium opens the access model |

A well without a rod pump has a cutaway of its electric pump, gas lift or natural flow. The scenes are diagrams, not
to scale, and each one says so or says how to read it.

## Roles and permissions

Endpoints check a permission, never a role. A role is a row in one table.

| Permission | Viewer | Field operator | Production engineer | HSE officer | Ops supervisor | Admin |
| --- | :-: | :-: | :-: | :-: | :-: | :-: |
| `operations:view` | ● | ● | ● | ● | ● | ● |
| `alarms:acknowledge` | | ● | ● | | ● | |
| `workorders:raise` | | ● | ● | ● | ● | |
| `workorders:review` | | | ● | | | |
| `workorders:approve` | | | | | ● | |
| `workorders:execute` | | ● | | | | |
| `permits:request` | | ● | ● | | | |
| `permits:hse-check` | | | | ● | | |
| `permits:approve` | | | | | ● | |
| `incidents:report` | | ● | ● | ● | ● | |
| `incidents:investigate` | | | | ● | | |
| `audit:view` | | | | | ● | ● |
| `users:manage` | | | | | | ● |

Rules that a role table cannot express are checked in the workflow:

- **Nobody approves what they raised.** The API refuses it with a clear message, even for a supervisor.
- **An admin cannot approve field work**, and cannot change their own role.
- **A role change applies on the next request.** The API reads the role from the database each time, so no token has
  to expire first.

## Workflows

Each workflow is a table of steps: the action, the statuses it starts from, the status it leads to, the permissions
allowed to take it, and whether it needs a note. The API returns the actions the current person may take, and the
web app shows exactly those buttons. Every step is written to the history and the audit log.

```mermaid
stateDiagram-v2
  direction LR
  state "Work order" as wo {
    Raised --> Reviewed: engineer reviews
    Reviewed --> Approved: supervisor approves
    Raised --> Rejected
    Reviewed --> Rejected
    Approved --> InProgress: crew starts
    InProgress --> Completed: crew completes, with a note
  }
```

```mermaid
stateDiagram-v2
  direction LR
  state "Permit to work" as ptw {
    Requested --> HseChecked: HSE checks, gas test below 10% LEL
    HseChecked --> Approved: supervisor approves
    Requested --> Rejected
    HseChecked --> Rejected
    Approved --> Active: activated on site, inside its validity window
    Active --> Closed: closed with a note
  }
```

Incidents go Reported → Investigating → Closed, and closing needs a root cause and actions.

Concurrent edits are caught with PostgreSQL's `xmin` as a version column on work orders, permits, incidents and alarms:
the second person to save gets a 409 and a message to reload. Tests hold two requests at the same row to prove it for
work orders and alarms.

## Pump diagnosis

The API generates a surface and a downhole (pump) card for each rod-pumped well from its stroke length, depth and
condition, and classifies the pump card's shape:

| Shape | Diagnosis | What the engineer is told |
| --- | --- | --- |
| Full rectangle | Full pump | Nothing to do |
| Load drops late on the downstroke | Fluid pound | Slow the unit or shorten its run time, check the fluid level |
| Rounded corner on the downstroke | Gas interference | Check the gas anchor, consider a gas separator |
| Load leaks away on the upstroke | Travelling valve leak | Plan a pump pull |

Each diagnosis offers to raise a predictive work order with the well and description filled in.

## Microsoft sign-in

1. The web app signs the person in with MSAL in a popup and gets an ID token.
2. The API checks the token's signature against Microsoft's published keys, its audience (our client ID) and its
   issuer (any tenant, including personal accounts).
3. The person is found by their Microsoft object ID. A first sign-in creates a Viewer. An existing email and password
   account is never linked automatically by email, because an email in a token from another tenant proves nothing.
4. The API issues its own JWT, the same as for a password sign-in.

## Assistant

**Ask Outback** answers how-to questions from eight guides and live questions from ten read-only tools. Its loop: refuse a request to act, find guide sections the person's role may read, look up any well or record named in the question, then let the model call tools up to four times. The last call gets no tools, so it always ends with an answer. Every figure in that answer must appear in what it was given.

| Tool | Answers | Needs |
| --- | --- | --- |
| `look_up` | One well, work order, permit or incident by its code | Any role |
| `get_production` | The last measured day against the 7-day average | Any role |
| `list_open_alarms`, `list_pumps_needing_attention` | Alarms by severity, pump diagnoses by urgency | Any role |
| `list_open_work_orders`, `list_open_permits` | Open work, most urgent first | Any role |
| `list_waiting_for_me` | What the person can act on now, by the same rules as the workflow | Any role |
| `get_safety_summary`, `get_emissions_summary` | TRIFR, LTIFR, incidents, Scope 1 and Safeguard headroom | Any role |
| `list_people_without_role` | People who are still Viewers | Admin |

The supervisor and admin handbooks are searched only for those roles. Each question is logged in `AssistantRuns` without its words. Admins read it under Users & roles → Assistant usage (`GET /api/admin/assistant-runs?days=7`): questions, tokens, median and slowest time, the split by outcome, the tools called and the latest 20 runs.

## Data

| Entity | Notes |
| --- | --- |
| Field | Basin, state, Safeguard baseline, hours worked per month (for injury rates) |
| Well | Type (oil, gas, coal seam gas), lift (rod pump, ESP, gas lift, flowing), status, condition, depth, pump settings |
| Production day | Oil bbl, gas GJ, water kL and hours on, per well per day. 90 days, topped up to yesterday on start |
| Alarm | Severity, message, acknowledged by and when |
| Work order, permit, incident | Workflow status, people, notes, history |
| Emission month | Combustion, flaring, venting and fugitive t CO₂-e, leaks found and repaired, energy produced |
| Activity | One row per action, for each record's history and the audit log |

Units follow Australian practice: oil in barrels, gas in GJ and TJ, water in kL.

## Not built

| Gap | What production needs |
| --- | --- |
| Real telemetry | A SCADA or historian feed (OPC UA, MQTT) instead of the simulator |
| Real dynamometer cards | Cards from the rod pump controllers, and the wave equation to derive the pump card |
| Emissions method | NGER methods per source, and an auditor's sign-off |
| Refresh tokens | Tokens last 12 hours. Production would use short tokens with refresh, or a cookie session |
| Offline field use | A field app that works without coverage and syncs later |
| A hosted model in production | The hosted demo has none. Production would pick a provider with an Australian region and a no-training agreement |
| Data residency | Railway's nearest region to Australia is Singapore. A production system for an Australian operator would run in Australia |
