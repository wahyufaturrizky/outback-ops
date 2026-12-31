# Who did what

This proof of concept was built with Claude Code. This page says plainly which part is mine and which part is the
AI's, so nobody has to guess. The story behind each decision is in the [AI journal](ai-journal.md).

**In one line:** I own the problem, the scope, the decisions and the checks. Claude writes most of the code and the
first draft of the docs, and proposes options that I accept, change or reject.

## Mine

| Area | What I did |
| --- | --- |
| The problem | Turned the interview brief (an Australian oil and gas operator) into what the app must show: wells, pump cards, work orders, permits, HSE, emissions, roles |
| Scope | Widened four proposed menus to seven ([journal 4](ai-journal.md#4-how-many-menus)) |
| Stack | Proposed Vue, Vuetify, TanStack Query, Pinia, .NET, Neon, GitHub and Vercel before any code was written ([journal 1](ai-journal.md#1-brainstorm-before-code)) |
| Hosting | Chose Render over Azure, then Railway when Render asked for a card ([journal 2](ai-journal.md#2-vercel-cannot-run-net), [10](ai-journal.md#10-no-card-for-the-api)) |
| The look | Asked for the animated outback sign-in, and chose SVG + GSAP there and TresJS on the well page ([journal 3](ai-journal.md#3-3d-on-the-login-page)). Later asked for 3D on every menu ([journal 12](ai-journal.md#12-3d-on-every-menu)) |
| Access | Asked for sign-in, registration and roles, with free Microsoft sign-in |
| The assistant | Asked for it to behave like my previous project's assistant, with two chips and two buttons ([journal 9](ai-journal.md#9-an-assistant-copied-from-my-previous-project)) |
| Secrets | Typed every secret into Railway, Neon and Vercel myself. None passed through the chat ([journal 8](ai-journal.md#8-where-the-secrets-go)) |
| Review | Read the proposals, asked for checks in a real browser, and accepted or rejected each change |
| Git and docs rules | No AI trailers in commits, AI use disclosed here and in the journal ([journal 5](ai-journal.md#5-ai-attribution-in-git)) |

## Claude's

| Area | What Claude did |
| --- | --- |
| Code | The API, the database schema and migrations, the Vue app, the sign-in scene, the 3D scenes and the assistant |
| Tests | The xUnit API tests, the Vitest tests and the assistant evaluation cases |
| Environment | Installed .NET 10, pinned package versions, wrote the Docker and CI files |
| Checks | Signed in as each demo person in the built-in browser and fixed the bugs found ([journal 7](ai-journal.md#7-checking-every-page-in-a-real-browser)) |
| Docs | First drafts of the README and these docs, which I edited |
| Options | Pointed out problems before they were built: Vercel cannot run .NET, a 3D kangaroo is heavy, Zod 4 has no official adapter |

## Shared

| Area | How |
| --- | --- |
| Database design | Claude drafted the tables from the scope I set, and I approved them. Names follow the domain: `Wells`, `WorkOrders`, `Permits`, `Activities` |
| Folder structure | Claude proposed one folder per feature on the API and per view on the web. I accepted it because each menu maps to one folder |
| Workflows | Claude proposed the steps from common oil and gas practice. I approved them. They live in the step tables in `Common/Workflow.cs` |
