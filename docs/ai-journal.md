# AI working journal

How this proof of concept is built with Claude Code, as scenarios from the actual sessions. Quotes are my own prompts, shortened and with spelling corrected. The AI's side is summarised.

The AI writes most of the code. My part is to set the direction, approve or reject proposals, question the process and ask for checks. AI use is disclosed here, in full, and not in each commit.

## At a glance

| # | Scenario | Decision |
| --- | --- | --- |
| 1 | [Brainstorm before code](#1-brainstorm-before-code) | Accepted, with my own hosting choice |
| 2 | [Vercel cannot run .NET](#2-vercel-cannot-run-net) | Accepted the problem, chose Render |
| 3 | [3D on the login page](#3-3d-on-the-login-page) | Accepted SVG + GSAP, kept TresJS for one place |
| 4 | [How many menus](#4-how-many-menus) | Widened the scope |
| 5 | [AI attribution in Git](#5-ai-attribution-in-git) | Same as my previous project: journal only |
| 6 | [Newer library versions than the AI knew](#6-newer-library-versions-than-the-ai-knew) | Kept the new versions, adapted the code |
| 7 | [Checking every page in a real browser](#7-checking-every-page-in-a-real-browser) | Five bugs found that the type checker could not see |
| 8 | [Where the secrets go](#8-where-the-secrets-go) | Typed into Render and Vercel by me, never in chat |
| 9 | [An assistant, copied from my previous project](#9-an-assistant-copied-from-my-previous-project) | Same design, two chips and two buttons |
| 10 | [No card for the API](#10-no-card-for-the-api) | Moved from Render to Railway |
| 11 | [A review of my previous project, applied here](#11-a-review-of-my-previous-project-applied-here) | Adapted, not copied. One real bug found |
| 12 | [3D on every menu](#12-3d-on-every-menu) | Shipped. Replaces the flat sign-in scene of scenario 3 |

## 18 December 2026

### 1. Brainstorm before code

> **I asked:** "Before execute give me the brainstorming first. What do you think about my structure, do you have any opinion or best practice comment?"

I proposed Vue with Vuetify, TanStack Query, axios, Pinia and Three.js, a .NET backend (a client requirement), Neon, GitHub and Vercel.

**The AI proposed:**

| Proposal | Why I accepted it |
| --- | --- |
| Vuetify over shadcn-vue | It already has the data table, dialogs and form fields that operations screens need. shadcn-vue copies its source into the repository. |
| TanStack Query for server data, Pinia only for the session | Copying server data into Pinia is the usual mistake with this pair. |
| VeeValidate + Zod for forms, with Vuetify fields | Vuetify's `rules` get messy for work orders and permits. |
| ECharts and MapLibre, which my list did not have | An operations dashboard needs charts and a map of the wells. |
| Microsoft sign-in only proves who someone is. Their role lives in our database | Entra app roles only reach users in our own tenant. Any Microsoft account can sign in, gets the Viewer role, and an admin promotes them. |
| A decision per journal entry, not one per commit | Commit messages already say what changed. The journal says why. |

**Decision: accepted**, and the full list is in [decisions.md](decisions.md).

### 2. Vercel cannot run .NET

**The AI pointed out** that Vercel has no .NET runtime. The Vue app fits Vercel, the ASP.NET Core API does not. It recommended Azure App Service, because the client is a .NET shop and Microsoft sign-in is part of the demo.

> **I answered:** "Azure is using CC so I choose Render."

**Decision: Render**, with the API in a Docker container. The web app stays on Vercel and the database on Neon.

**The cost, written down so nobody is surprised:** Render's free plan sleeps after a period without traffic, and the first request then takes a while. The sign-in page wakes the API as soon as it opens, so the wait mostly falls while the visitor is still reading it.

### 3. 3D on the login page

I wanted Three.js for an animated login with a sucker rod pump, a kangaroo and a truck.

**The AI challenged it.** A 3D kangaroo needs a rigged model that is hard to find, and a 3D canvas makes the first page heavy. It proposed a flat outback scene in SVG, animated with GSAP.

> **I answered:** "Yes SVG + GSAP (recommended) TresJS."

**Decision: both, each where it fits.** The login scene is SVG + GSAP. TresJS (Three.js for Vue) draws a low-poly 3D pumpjack on the well page. It is loaded only when that page opens, and it moves at the well's live strokes per minute.

### 4. How many menus

**The AI proposed** four menus: Operations dashboard, Wells & pumpjacks, Work orders & permits, and Admin. Emissions and HSE were stretch ideas.

> **I answered:** "Include all this scope."

**Decision: seven menus.** Dashboard, Wells, Work orders, Permits to work, HSE, Emissions and Admin. Each menu shows what each role can do. See [solution.md](solution.md).

### 5. AI attribution in Git

> **I answered:** "Same as Chubb (journal only)."

**Decision:** commit messages do not mention the AI. This journal does, in full.

### Set up along the way

- The Mac had no .NET SDK and Docker was not running. The AI installed the .NET 10 SDK (the current long-term support release) with Homebrew, as the keg-only `dotnet@10`, so it does not touch anything else.
- The local database runs in Docker on port 5433, so it cannot clash with a PostgreSQL already on the machine.
- The first `dotnet add package` picked version 11 previews, which do not run on .NET 10. The AI pinned every package to a 10.0 release, and a known vulnerability warning (`Microsoft.Bcl.Cryptography`) was fixed by pinning the patched version. The build has no warnings.

### 6. Newer library versions than the AI knew

The scaffold installed the latest majors: Vuetify 4, Zod 4, MapLibre 6, MSAL 5, Pinia 4, Vue Router 5. Several were newer than what the AI expected, and each showed up as a compile error or a blank screen, not as a guess.

| Found | What the AI did |
| --- | --- |
| `@vee-validate/zod` only supports Zod 3 | Wrote a 20-line adapter for Zod 4 instead of downgrading, and tests for it |
| MapLibre 6 has no default export, and its web worker failed to load under Vite, so the map was black | Named imports, and the worker URL set explicitly with Vite's `?url` import |
| MSAL 5 renamed `createPublicClientApplication` | Used `createStandardPublicClientApplication` and the new redirect bridge page |
| Vuetify 4 renamed the typography classes, so headings silently fell back to body text | Mapped every `text-h4`-style class to the version 4 names |

**Decision: keep the new versions.** A proof of concept that starts on old majors starts with an upgrade to do.

**Lesson:** a type check catches renamed functions. Renamed CSS classes and a worker that fails at run time only show up in the browser.

### 7. Checking every page in a real browser

The type check and the 11 API tests passed. The AI then signed in as each demo person in the browser built into Claude Code and used every page. That found:

| Bug | Cause | Fix |
| --- | --- | --- |
| Open alarms listed "Medium" before "Critical" | Enums are stored as text, and the API sorted them alphabetically | Severity is ranked as a number in the query |
| Clicking a work order, permit or incident did not open it | A temporary Vuetify drawer closes itself on every route change, and opening one changes the URL | `disable-route-watcher` on the three drawers |
| The map was black | MapLibre's worker, as above | |
| The 3D pumpjack was too dark to read | Lighting | Brighter lights, a closer camera and a proper horsehead |
| Water cut showed 100% on gas wells | A ratio of water to no oil | A dash where a well makes no oil |

**Lesson:** for a demo meant to impress, "it compiles and the tests pass" is not done. Each fix was checked again in the browser.

### 8. Where the secrets go

The deployment needs a Neon connection string, a JWT signing key and, for Microsoft sign-in, an Entra client ID.

**The AI proposed** that none of them pass through the chat or the repository: `render.yaml` marks them `sync: false` so Render asks for them, Render generates the JWT key itself, and `.env.example` files show only the names. This follows the lesson from my previous project: put the database password straight into the configuration, never into a chat.

**Decision: accepted.** I set the values in the Render and Vercel dashboards myself.

**Also noted:** Render has no Australian region. Singapore is the nearest, so Neon goes there too, next to the API. A production system for an Australian operator would need to run in Australia. That is listed in [solution.md](solution.md#not-built).

### 9. An assistant, copied from my previous project

> please make AI chat bot you can copy behavior from here [my previous project's README] and adjust based on use case app, just need 2 chip two button and no more

**The AI proposed** porting the design rather than the code: the same loop (refuse requests to act, search guides filtered by role, read-only tools that run as the person asking, at most four model calls, a check that every figure was given), rewritten in C# with O&G guides and tools. The panel keeps two suggestion chips per role, a Send button and a Close button. On a well page the first chip offers to sum up that well.

The evaluation against `qwen2.5:7b` found the first two problems below, which the unit tests could not. The third came up in review:

| Problem | Fix |
| --- | --- |
| Asked what fluid pound means, the model called all eight tools and took 35 seconds | How-to questions get no tools on the first call, and at most three tools run per reply. Now 4 seconds |
| Asked about WO-9999, which does not exist, it said "I cannot say" instead of "there is none" | A record that is not found is answered from the lookup, without the model |
| "Give me today's production" matched the refusal pattern | "Give" is refused only with a role, admin, access or permission |

One held-out case still fails: the answer to "I raised a work order myself. Who approves it?" is right, but my expected words were too narrow. I left the case as it is, because changing a held-out case after reading the answer would defeat the point of holding it out. See [evals.md](evals.md).

**Decision: accepted.** The assistant works with no model at all, which is how the free Render API runs unless I add a hosted one.

**Lesson:** the same design behaves differently with different data. Here the model had more tools to call, and it called them all.

### 10. No card for the API

Deploying showed that Render was not free of a card after all. Its Blueprint, `render.yaml`, was refused with `need_payment_info`, and the dashboard took a $1 card check for a free web service.

> hmmm they still charge $1 try find look for a no-card host for the API instead

**The AI proposed** three hosts after checking current sources, since card policies change often: Railway's free plan, Back4app Containers (0.25 CPU and 256 MB, tight for .NET) and a Hugging Face Space (public code, and reports of a restricted free tier).

**Decision: Railway**, in Singapore next to Neon. `render.yaml` became `services/backend/railway.json`.

Two snags on the way:

| Snag | Fix |
| --- | --- |
| Neither Render's nor Railway's GitHub app could read the private repository | The API is uploaded from a checkout with `railway up` instead of built from GitHub |
| The first deploy failed: "Your plan can only deploy to a single region" | Adding Singapore had not removed the default region, Amsterdam. Removed it |

The rule from scenario 8 held throughout. The AI set every variable that is not secret and generated the JWT key inside a command, so nobody saw it. I pasted the database URL into Railway myself.

**Lesson:** "free" and "no card" are different promises. Check the second one before choosing a host.

## 23 December 2026

### 11. A review of my previous project, applied here

My previous project got a second review, and three commits came out of it: a tested YAML contract with new tests, a scaling decision, and a journal entry.

> **I asked:** "Can you learn the new commits from my previous project? I think we can implement that on this repo. What do you think?"

**The AI proposed** adapting them, and checked each point against this code first:

| Point | Result here |
| --- | --- |
| Contract as YAML, checked by a test | Done, after a correction. The old file listed only `200` for all 35 operations, with no sign-in and no errors, and the three create endpoints really answer `201`. Testing it as it was would have locked those mistakes in. |
| Test for an outdated photo version | No photos here. The same promise is the `409` when two people act at once, which had no test. |
| Test that reserves do not leak | No reserves here. The closest match is the user list and the audit log, now tested for each demo role. |
| Scaling decision | Written as [scaling.md](scaling.md), with a different answer. The previous project can add instances today. This one has three things to fix first, and telemetry is the first part to split. |
| Comment on the relay lock, and the note on a claim factory | Left out. Neither exists here. |

> **I answered:** "Yes, port it."

**What the tests found:** the README promised a `409` when two people act on the same record. For alarms that was not true. Both people were told they had acknowledged it, and the second name replaced the first. Alarms had no row version. They have one now, with a migration that changes no table, because PostgreSQL already keeps the value.

The first idea for that test was to send two requests at once and hope that they collide. Instead, the test locks the row, waits until both requests are queued behind it, and then lets go. It was run without the fix first, and failed as it should.

**Decision: accepted.**

**Lesson:** a promise in the README needs a test for each kind of record it covers, not only for the one I had in mind.

## 31 December 2026

### 12. 3D on every menu

> **I asked:** "Can you make 3D for each animation on here, and add a 3D visual for each menu? You can reference my other project."

**The AI built** on the 3D kit of that project instead of starting over:

| Part | Result |
| --- | --- |
| Sign-in | The flat SVG scene became a 3D one. The SVG stays for browsers without WebGL |
| Menus | One scene for each of the seven, drawn from the page's own data, and a 3D picture beside each menu name |
| Other animations | Pages, tabs, cards and the assistant panel turn in 3D with CSS, without a library |
| Models | All built in code, the kangaroo too. In scenario 3 the AI said that a 3D kangaroo needs a rigged model that is hard to find. Simple shapes that hop were enough |

**What the browser checks found:**

| Problem | Fix |
| --- | --- |
| On a phone, signs covered each other | A sign that would cover another one moves below it |
| On a phone, the work order steps ran off the page | Two columns instead of three. This one was older than the 3D |
| Menu names were black on the dark sidebar in the dark theme | The colour is set on the menu item itself. Also older |

**The cost:** Three.js adds about 190 kB, compressed, and now the sign-in page loads it too. It loads after the form, over a plain sunset, so signing in does not wait for it.

**Decision: shipped.** I had asked to push and deploy it once it was finished. This replaces the sign-in part of scenario 3. Every figure in a scene is also on the page as text, so nobody needs the 3D to do their work.
