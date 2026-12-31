<p><img src="apps/web/public/favicon.svg" alt="" height="44"></p>

# Outback Ops

**Every well, every permit, every tonne, in one place.**

[![Checks](https://github.com/wahyufaturrizky/outback-ops/actions/workflows/checks.yml/badge.svg)](https://github.com/wahyufaturrizky/outback-ops/actions/workflows/checks.yml)

Onshore operations for an Australian oil and gas producer. Field operators raise work and run permits on site, engineers diagnose pumps from their dynamometer cards, HSE checks the gas before anyone starts, supervisors approve, and everyone sees production, safety and emissions live.

The data is invented: four fictional fields in real basins (Cooper, Surat, Perth and Amadeus) and 30 wells. Do not enter real data.

![Sign-in page: an outback scene with a pumpjack, a tanker loading at the tanks and kangaroos](docs/images/login.jpg)

| ![Operations dashboard with production, uptime and open alarms](docs/images/operations.jpg) | ![Well page with a dynamometer card, the diagnosis and a 3D pumpjack](docs/images/well.jpg) |
| --- | --- |
| **Everyone:** production against the 7-day average, wells on a map, alarms by severity | **Engineer:** the pump card, what it means and a 3D pumpjack at the live stroke rate |
| ![Permit to work with its gas test and approval history](docs/images/permit.jpg) | ![Emissions by source against Safeguard baselines](docs/images/emissions.jpg) |
| **Supervisor:** a hot-work permit after HSE's gas test, ready to approve | **Management:** Scope 1 by source, intensity and Safeguard headroom |

.NET 10 · ASP.NET Core · EF Core · PostgreSQL 17 · SignalR · Vue 3 · Vuetify 4 · ECharts · MapLibre · Three.js · TresJS · GSAP

## One pump problem, end to end

What happens between a pump starting to pound and the crew fixing it:

```mermaid
sequenceDiagram
  autonumber
  participant S as Telemetry simulator
  participant A as API
  participant D as PostgreSQL
  participant W as Vue app
  actor P as Priya, engineer
  actor SO as Sarah, supervisor
  actor J as Jack, field operator

  S->>A: Readings every 2 seconds
  A-->>W: SignalR push (polling if the socket is blocked)
  W->>P: Motor load at 110%, alarm on GDG-02
  P->>W: Open the well
  W->>A: GET dynamometer card
  A-->>W: Fluid pound, 58% fillage, what to do
  P->>A: Raise a predictive work order
  A->>D: Work order + history + audit in ONE save
  Note over P,SO: Priya cannot approve it: nobody approves their own work
  P->>A: Review it
  SO->>A: Approve
  alt Still reviewed, nobody saving at the same moment
    A-->>W: 200, approved
  else Already approved, rejected, or saved a moment ago
    A-->>W: 409, reload and try again
  end
  J->>A: Start work, then complete with a note
```

## Architecture

```mermaid
flowchart LR
  subgraph Browser
    UI["Vue app<br/>seven menus, one per job"]
  end
  subgraph API["ASP.NET Core, one deployable"]
    auth["auth<br/>password, Microsoft, roles"]
    ops["wells<br/>production, alarms, pump cards"]
    work["work orders · permits<br/>workflow steps"]
    hse["hse · emissions<br/>rates, Safeguard"]
    admin["admin<br/>roles, audit"]
    tele["telemetry<br/>simulator + SignalR hub"]
  end
  UI -->|"REST + JWT"| auth & ops & work & hse & admin
  UI <-->|"SignalR"| tele
  auth & ops & work & hse & admin --> DB[("PostgreSQL<br/>Neon in the cloud")]
  auth -.->|"ID token keys"| MS["Microsoft Entra ID"]
```

The dotted line is optional. Without Microsoft sign-in set up, the button is hidden and everything else works. Why it is shaped like this, and what each choice costs, is in [docs/solution.md](docs/solution.md) and [docs/decisions.md](docs/decisions.md).

## Ask Outback

![The assistant summing up well GDG-02 from its live data, with what it looked up](docs/images/assistant.jpg)

An assistant on every page answers two kinds of question: how things work ("When does a permit need a gas test?") and what is happening ("Which pumps need attention?"). It has two suggestion chips for each role, a Send button and a Close button. On a well page the first chip offers to sum up that well.

- **It only reads.** A request to approve, reject, raise or change a role is refused before any model sees it.
- **It sees what you see.** Guide sections are filtered by role before they are searched, and every lookup runs as the person asking. Only an admin can have people looked up.
- **It shows its working.** Each answer says what it looked up, and the guide sections it was given open underneath.
- **It does not invent figures.** Every number in a written answer must appear in the guides or the data it looked up. If not, the model gets one more try, and then the answer is withheld.
- **It works without a model.** The chips and any well or record named in a question are answered straight from the data, and how-to questions are quoted from the guide.

The guides are Markdown files in [`Features/Assistant/Knowledge`](services/backend/src/Outback.Api/Features/Assistant/Knowledge). Search combines word matching (BM25) with meaning (embeddings) when an embedding model is available. Each question is logged with its outcome, model, tools, calls, tokens and time, but not its words. An admin sees the totals, the split by outcome and the latest 20 questions under **Users & roles → Assistant usage**. A person can ask 30 questions every 10 minutes. [`docs/evals.md`](docs/evals.md) has the latest evaluation against a real model.

## Who did what

I set the problem, the scope, the stack, the hosting and the rules, and reviewed every change. Claude Code wrote most of the code, the tests and the first drafts of the docs. The split, area by area, is in [docs/who-did-what.md](docs/who-did-what.md), and the decisions with my own prompts are in [docs/ai-journal.md](docs/ai-journal.md).

## What happens when things go wrong

| Situation | Result | Where |
| --- | --- | --- |
| Someone approves a work order or permit they raised | Refused: someone else has to | `Workflow.Resolve` |
| Two people act on the same work order, permit, incident or alarm | The second gets `409` and a message to reload | `xmin` row version, `ProblemHandler` |
| A step is taken out of order, such as approving before review | `409` that says the record's current status | `Workflow.Resolve` |
| A role tries an action it does not have | `403` that names the role and the action | `Permissions`, `Workflow.Resolve` |
| The gas test reads 10% LEL or more | The permit stays where it is: ventilate and test again | `PermitEndpoints` |
| A permit is activated early, or asked for longer than one shift | Refused, with the start time or the 12-hour limit | `PermitEndpoints` |
| An admin tries to approve field work, or change their own role | No button, and the API refuses it too | `Permissions`, `AdminEndpoints` |
| A Microsoft account uses the email of an existing account | Not linked: the person signs in with their password | `AuthEndpoints` |
| Someone is promoted or demoted | It applies on their next click, with no new sign-in | `RoleFromDatabase` |
| WebSockets are blocked | Telemetry falls back to polling, and the chip says so | `lib/telemetry.ts` |
| The session expires | Back to the sign-in page | `api/client.ts` |
| The free API is asleep | The sign-in page wakes it as soon as it opens | `LoginView.vue` |
| The assistant is asked to approve or change something | A fixed refusal, without asking a model | `Assistant.cs` |
| The model writes a figure it was not given | One retry, then the data it looked up is shown instead | `Figures.cs`, `Assistant.cs` |
| No model is reachable | Chips and named records are answered from data, how-to questions from the guide | `Assistant.cs` |
| Text in a record tries to instruct the assistant | It is information: tools return only what the person may already see | `AssistantTools.cs` |

## Run it locally

You need Docker, the .NET 10 SDK, Node.js 24 and pnpm 10. Ports 5173, 5080 and 5433 must be free.

```bash
docker compose up -d
```

```bash
cd services/backend/src/Outback.Api && dotnet run --launch-profile http
```

```bash
cd apps/web && pnpm install && pnpm dev
```

| Open | For |
| --- | --- |
| http://localhost:5173 | The app. Choose a demo account to sign in. |
| http://localhost:5080/openapi/v1.yaml | The API contract |

The API creates and fills the database on its first start. To reset the demo data, run `docker compose down -v` and start again.

<details>
<summary><strong>Demo accounts</strong></summary>

Every account uses the password `demo1234`. The sign-in page has a one-click button for each.

| Person | Role | Can |
| --- | --- | --- |
| Jack Murray | Field operator | Raise and carry out work orders, request permits, acknowledge alarms |
| Priya Sharma | Production engineer | Review work orders, read the pump cards |
| Kirra Thompson | HSE officer | Check permits with a gas test, investigate incidents |
| Sarah O'Connell | Operations supervisor | Approve work orders and permits, read the audit log |
| Tom Nguyen | Admin | Manage people and roles. Cannot approve field work |

Emails are `first.last@demo.outback.test`. A new account, or a first Microsoft sign-in, starts as a Viewer until an admin gives it a role.
</details>

<details>
<summary><strong>Optional: the AI model</strong></summary>

Without a model, the assistant answers from data and quotes the guides. For written answers, install [Ollama](https://ollama.com) and run:

```bash
ollama pull qwen2.5:7b
```

```bash
ollama pull nomic-embed-text
```

`appsettings.Development.json` already points at Ollama. Any hosted model with an OpenAI-compatible API works too: set `Assistant__Models__1__Url`, `Assistant__Models__1__ApiKey` and `Assistant__Models__1__Model`. Operations data that a question needs is then sent to that provider.
</details>

<details>
<summary><strong>Optional: Microsoft sign-in</strong></summary>

In Microsoft Entra ID, register a single-page application for "accounts in any organisational directory and personal Microsoft accounts". It is free. Add the redirect URI `http://localhost:5173/auth-redirect.html`, then start the API with its application (client) ID:

```bash
cd services/backend/src/Outback.Api && Microsoft__ClientId=<client-id> dotnet run --launch-profile http
```

The sign-in page then shows **Sign in with Microsoft**. Set `Microsoft__Tenant` to `organizations` for work and school accounts only, or to one tenant ID.
</details>

## Try this

[`docs/walkthrough.md`](docs/walkthrough.md) gives the expected result of each step.

1. As **Priya Sharma**, open well **GDG-02**. The pump card shows fluid pound. Raise a predictive work order.
2. As **Sarah O'Connell**, open it. There is no **Approve** until an engineer reviews it, and none on work orders Sarah raised herself.
3. As **Jack Murray**, request a hot-work permit. The gas test is required.
4. As **Kirra Thompson**, enter a 12% LEL reading. It is refused. Enter 2%.
5. As **Tom Nguyen**, give a new account a role. It applies on that person's next click.
6. Ask the assistant to approve a work order. It will not.

To see two people at once, use a normal and a private browser window.

## Tests

```bash
cd services/backend && dotnet test
```

```bash
cd apps/web && pnpm typecheck && pnpm test
```

The API tests run through HTTP against a real PostgreSQL, so `docker compose up -d` first. They cover sign-in, the work-order workflow and self-approval, the gas test limit, role changes with the audit log, what an admin cannot do, and the assistant without a model. Both suites, the production build and the API's Docker image run on every push. The assistant evaluation needs Ollama and runs on request:

```bash
cd services/backend && ASSISTANT_EVALS=1 dotnet test --filter AssistantEvals
```

## Deploy

| Part | Where | Set up |
| --- | --- | --- |
| Web | Vercel | Import the repository with the root directory `apps/web`. Set `VITE_API_URL` to the API's URL. |
| API | Railway, Docker, free plan, Singapore | One service, `outback-ops-api`, built from the Dockerfile. [`railway.json`](services/backend/railway.json) sets the builder and health check. Variables: `DATABASE_URL`, `Jwt__Key`, `Cors__Origins`, `Microsoft__Tenant`, and optionally the assistant's hosted model. |
| Database | Neon | Region Singapore, next to the API. Use the direct connection string, not `-pooler`. |

Secrets are typed into Railway and Vercel by hand. None are in this repository. Vercel deploys `main` on every push. The API is deployed from a checkout:

```bash
railway up services/backend --path-as-root --service outback-ops-api
```

The free API sleeps when idle, so the first visit after a quiet period takes a little longer.

### From a commit to production

```mermaid
flowchart LR
  dev["Change on a laptop<br/>schema change = new EF migration"] --> push["git push"]
  push --> ci["GitHub Actions<br/>API tests on PostgreSQL<br/>web typecheck, tests, build<br/>Docker image build"]
  push --> vercel["Vercel builds main<br/>web is live"]
  ci -->|"green"| up["railway up"]
  up --> image["Railway builds the image"]
  image --> start["New container starts<br/>1. migrations run on Neon<br/>2. demo data topped up"]
  start --> health{"/api/health<br/>within 300 s?"}
  health -->|"yes"| live["Traffic moves to the new API"]
  health -->|"no"| old["Old API keeps serving"]
```

| Step | What happens | Why in this order |
| --- | --- | --- |
| 1. Migration | `dotnet ef migrations add <Name>` writes a migration next to the code. It is reviewed in the same commit. | The schema and the code that needs it travel together. |
| 2. Checks | GitHub Actions runs the API tests against a real PostgreSQL, so every migration is applied from empty on every push. | A broken migration fails here, before Neon sees it. |
| 3. API | `railway up` builds the image. On start, `Program.cs` applies pending migrations, then the seed. Railway only switches traffic once `/api/health` answers. | The database must have the new shape before any code uses it. |
| 4. Web | Vercel deploys `main` on every push. | The web app only calls the API, so it goes last, or at the same time when the API is unchanged. |

Vercel does not wait for Railway. So a change is shipped in two steps when the web needs a new API: first the API and an additive migration (new columns and endpoints, nothing removed), then the web. Removing a column or an endpoint waits for a later release, once nothing uses it. Neon's point-in-time restore is the way back from a bad migration.

## Where things are

| Path | Contents |
| --- | --- |
| [`services/backend`](services/backend/src/Outback.Api) | ASP.NET Core API: `Features/Auth`, `Wells`, `WorkOrders`, `Permits`, `Hse`, `Emissions`, `Admin`, `Telemetry` |
| [`Common/Permissions.cs`](services/backend/src/Outback.Api/Common/Permissions.cs) | Every permission, and which role has it |
| [`Common/Workflow.cs`](services/backend/src/Outback.Api/Common/Workflow.cs) | The step tables that drive work orders, permits and incidents |
| [`Data/Seed.cs`](services/backend/src/Outback.Api/Data/Seed.cs) | The demo people, fields, wells and history |
| [`Features/Assistant`](services/backend/src/Outback.Api/Features/Assistant) | The assistant: its loop, read-only tools, guide search and guides |
| [`apps/web`](apps/web/src) | Vue app: `views`, `components`, the sign-in scene in `scenes` |
| [`docs/solution.md`](docs/solution.md) | Roles, workflows, pump diagnosis, Microsoft sign-in, and what is not built |
| [`docs/walkthrough.md`](docs/walkthrough.md) | The "Try this" steps with expected results |
| [`docs/decisions.md`](docs/decisions.md) | Each library and service, why, and its version |
| [`docs/scaling.md`](docs/scaling.md) | Limits of the single service, and when to split it |
| [`docs/api`](docs/api/README.md) | The API contract as an OpenAPI file, and its errors |
| [`docs/evals.md`](docs/evals.md) | The assistant's latest evaluation |
| [`services/backend/tests`](services/backend/tests/Outback.Api.Tests) | Workflow, permission, simultaneous save, gas test, role-change, contract and assistant tests, and the evaluation cases |
| [`docs/ai-journal.md`](docs/ai-journal.md) | How AI was used, and what was challenged |
| [`docs/who-did-what.md`](docs/who-did-what.md) | Which parts are mine and which are Claude's |

## Author

**Wahyu Fatur Rizky** · [LinkedIn](https://linkedin.com/in/wahyu-fatur-rizky/) · [GitHub](https://github.com/wahyufaturrizky)
