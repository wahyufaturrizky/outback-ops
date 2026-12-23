# Scaling decision

**Decision: stay with one service, on one instance.** Fix the three items under
[Before a second instance](#before-a-second-instance) before adding another. Split only when a signal below appears.
`Telemetry` is the first part to extract.

The figures come from the code, one measurement and simple arithmetic. Nothing has been load tested yet, and that is
the first step before acting on any of them.

## Why one service

A work order step, its history and its audit line are saved in one transaction. Splitting them would replace that
guarantee with network calls and repair jobs. There is also one team and one release, so separate deployments would
solve a problem nobody has.

## Before a second instance

Sessions are tokens, roles are read from the database and row versions are checked by PostgreSQL, so any instance can
serve any request. Three things still assume that there is only one:

| What | With two instances | Fix |
| --- | --- | --- |
| **Telemetry simulator** | Each instance runs its own and sends only to its own browsers, so two people see different readings for the same well | Run the feed in one place, and share it through a SignalR backplane such as Redis |
| **Assistant limit** | 30 questions per 10 minutes are counted in memory, so the real limit is 30 per instance | Count in PostgreSQL. `AssistantRuns` already has a row per question. |
| **Demo data at startup** | Two instances starting together could both add the same day. The unique index stops the second one, and it fails to start. | Take a PostgreSQL advisory lock around the seed, or run it as a separate step |

## Where one service stops

The demo has 30 wells. The example load is 1,000 wells and 100 people watching.

| Limit | Today | At the example load | First answer, without a split |
| --- | --- | --- | --- |
| **Live telemetry** | Every reading goes to every browser: about 7.4 KB every 2 seconds | About 250 KB every 2 seconds each, or 12 MB a second in all. **This is reached first.** | Send only the wells on a person's screen, with SignalR groups |
| **Lists** | Work orders, permits and incidents are returned whole | Grows with every record ever raised | Pages, and open records by default |
| **Dashboard** | Adds up 30 days of every well on each request | About 30,000 rows per request | Add up in SQL, then a daily summary table |
| **Database connections** | Npgsql opens up to 100 per instance | PostgreSQL allows 100 in all by default, so two busy instances can run out | A lower limit per instance, then Neon's pooled connection |
| **Production history** | One row per well per day | About 365,000 rows a year | Not a limit |

Real telemetry would change this table. The simulator keeps only the latest reading, but a SCADA feed has to be stored:
1,000 wells every 2 seconds is about 43 million readings a day. That needs a time-series store, not this database.

## When to split

Split a part when at least one of these is true and the answers above no longer help:

- **Its load differs:** it needs many more instances than the rest.
- **Its failures spread:** its problems slow down or stop permits and work orders.
- **Its team differs:** another team owns it and waits for our releases.
- **Its data rules differ:** it needs separate storage or access for legal reasons.

## What to split, in order

1. **`Telemetry`**: a constant stream, when everything else is a person pressing a button. Readings may be lost without
   harm, and a real feed needs its own storage.
2. **`Assistant`**: it only reads, and it waits seconds for a model while other requests take milliseconds.

`WorkOrders`, `Permits`, `Hse` and the audit log stay together. They are the transaction that the design protects.

## What extracting `Telemetry` takes

| Tie | Change |
| --- | --- |
| The simulator reads `Wells` and `Production` from the database | A real feed brings its own readings. It needs only a copy of the well codes. |
| `/hubs/telemetry` checks tokens with the API's shared secret | Sign tokens with a private key, so the new service needs only the public one |
| `GET /api/telemetry` reads the latest readings from memory, for browsers without WebSockets | Move it with the hub |
| The web app uses one address for the API and the hub | A second address for the hub, or a route in front of both |
