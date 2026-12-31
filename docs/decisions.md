# Decisions

The stack and the reason for each choice. The story behind them is in the [AI journal](ai-journal.md).

## Web (`apps/web`)

| Need | Choice | Why |
| --- | --- | --- |
| Framework | Vue 3, Vite, TypeScript | The client brief. |
| Components | Vuetify 4 | Data table, dialogs, navigation and form fields come built in. The look comes from two custom themes, light and dark. Typography uses the version 4 names (`text-headline-large`, not `text-h4`). |
| Server data | TanStack Query | Caching, refetching and polling, with no copies of server data in a store. |
| HTTP | axios | Interceptors attach the token and handle an expired session in one place. |
| Session and UI state | Pinia | Only the signed-in user, the token and preferences. |
| Forms | VeeValidate + Zod 4 | Typed rules written once. The official adapter only supports Zod 3, so a 20-line adapter in `src/lib/forms.ts` connects them, with its own tests. |
| 3D scenes | Three.js, with a small kit in `src/scenes` | One scene on the sign-in page and one for each menu, drawn from the page's own data. Every model is built in code, so there are no model files to download. Three.js loads after the page, and a scene that is off screen or has nothing to move draws nothing. |
| 3D pumpjack on the well page | TresJS | Built first, and it works. New scenes use the kit. |
| Without WebGL | SVG + GSAP | The first sign-in scene is kept for browsers that cannot draw 3D. |
| Page and panel transitions | CSS 3D transforms | No library, and one rule in `styles.css` turns them off for people who ask for reduced motion. |
| Charts | ECharts (`vue-echarts`) | Trends, dynamometer cards and stacked emissions. |
| Map | MapLibre GL 6 with free CARTO tiles | Wells across Australian basins with no API key. Its worker URL is set explicitly, because Vite moves the file. |
| Live data | `@microsoft/signalr` | Matches the backend hub. |
| Microsoft sign-in | `@azure/msal-browser` | Gets the ID token that the API checks. |

## API (`services/backend`)

| Need | Choice | Why |
| --- | --- | --- |
| Runtime | .NET 10 (LTS), ASP.NET Core minimal APIs | A client requirement. Long-term support runs to November 2028. |
| Shape | One service, one folder per feature | Nothing here needs to scale apart yet. [The scaling decision](scaling.md) covers the limits and when to split. |
| Data | EF Core with Npgsql, migrations applied at start | Neon is plain PostgreSQL. |
| Passwords | `PasswordHasher` from ASP.NET Core Identity | A proven hash, without Identity's tables. |
| Sessions | JWT bearer tokens | The web and the API are on different hosts. |
| Roles | One role per user, mapped to permissions in code | Endpoints check a permission, never a role name, so a new role is one line. |
| Microsoft sign-in | Entra ID token checked by the API, role kept in our database | Works for any Microsoft account. New users are Viewers until an admin promotes them. |
| Live telemetry | SignalR | Built into ASP.NET Core and works on Railway. |
| Errors | Problem details (RFC 9457) | One error format for every endpoint. |
| Contract | [OpenAPI as YAML](api/README.md), generated from the code | A test compares the committed file with the code, so it cannot fall behind. YAML is easier to review than JSON. |
| Concurrency | PostgreSQL `xmin` as a row version | The second person to act on a stale record gets a 409, not a silent overwrite. |
| Tests | xUnit with `WebApplicationFactory` against a real PostgreSQL | The workflows and permission rules are where mistakes cost most, so they are tested through HTTP. |

## Assistant

| Need | Choice | Why |
| --- | --- | --- |
| Model | Any OpenAI-compatible API: Ollama with `qwen2.5:7b` locally, a hosted one optional | No vendor lock-in, and the demo runs free on a laptop. |
| Search | BM25 plus `nomic-embed-text` embeddings, merged by reciprocal rank fusion | Words find exact terms such as "LEL", meaning finds "weld" for hot work. Words alone still work. |
| Guides | Markdown files embedded in the API, with an audience line per guide | Reviewed like code, shipped in the Docker image, filtered by role before search. |
| Data | Read-only tools that run as the person asking | The model cannot see more than the person could open. |
| Checks | Requests to act refused by pattern, figures checked against the evidence | Small models sometimes agree to act, or make up a number. Code catches both. |
| Without a model | Answers from the same tools, and quotes from the guides | The free hosted API has no model unless one is configured. |
| Evaluation | 16 cases with held-out ones, written to `docs/evals.md` | A smoke test that shows when a change makes answers worse. |

## Hosting

| Part | Where | Note |
| --- | --- | --- |
| Web | Vercel | Deploys from GitHub. |
| API | Railway, Docker, free plan, Singapore | No card needed. Sleeps when idle, and the sign-in page wakes it. Singapore is the nearest region to Australia. |
| Database | Neon, Singapore | Next to the API. The direct connection string, not the pooled one. |
| CI | GitHub Actions | Builds and tests both apps, and builds the Docker image, on every push. Vercel deploys `main` itself. The API is deployed with `railway up`. |

## Versions

Pinned when the project started, 18 December 2026.

| Package | Version |
| --- | --- |
| .NET SDK, ASP.NET Core, EF Core | 10.0 (EF Core and ASP.NET packages 10.0.16) |
| Npgsql EF Core provider | 10.0.4 |
| Vue, Vite, TypeScript | 3.5, 7, 5.9 |
| Vuetify | 4.4 |
| Vue Router, Pinia, TanStack Vue Query | 5, 4, 5 |
| VeeValidate, Zod | 4.15, 4 |
| GSAP | 3.15 |
| TresJS, three | 5.13, 0.187 |
| ECharts, vue-echarts | 6, 8 |
| MapLibre GL | 6.22 |
| `@microsoft/signalr`, `@azure/msal-browser` | 11, 5 |
