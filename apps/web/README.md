# Outback Ops: web

The Vue 3 app. How to run it, the demo accounts and the deploy steps are in the [main README](../../README.md).

```bash
pnpm install
pnpm dev        # http://localhost:5173, with /api and /hubs proxied to the API on port 5080
pnpm typecheck
pnpm test
pnpm build
```

`VITE_API_URL` points the built app at the API. Leave it empty locally. See [.env.example](.env.example).
