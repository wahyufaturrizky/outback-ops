# Web (Vue 3 + Vuetify 4)

- `pnpm dev` (port 5173, proxies `/api` and `/hubs` to the API on 5080). Checks: `pnpm typecheck && pnpm test && pnpm build`.
- Vuetify **4**: typography classes are `text-headline-large`, `text-title-medium`, `text-body-small`… not `text-h4`.
- Server data goes through TanStack Query hooks in `src/api/queries.ts`. Pinia holds only the session.
- Forms: VeeValidate with Zod 4 through `zodSchema` in `src/lib/forms.ts` (the official adapter is Zod 3 only).
- Detail drawers driven by the URL need `disable-route-watcher`, or Vuetify closes them on the query change.
- Enum names to words: `label()` in `src/lib/format.ts`. Status colours: `tone()`.
- Check visual changes in the browser, in both themes. Type checks miss CSS and run-time worker errors.
