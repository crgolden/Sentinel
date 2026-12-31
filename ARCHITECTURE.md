# Architecture

## Bird's-eye view

One ASP.NET Core app, `Sentinel`, serves a Blazor Server operator portal. It keeps a registry of configured
listeners, refreshes each one's A2A agent card and published feeds on a timer, and turns operator messages into A2A
turns run by a background worker. A Claude orchestrator agent can ask listeners on the operator's behalf through tools.
Anything a listener or the orchestrator wants to do that needs a human waits as a pending approval until the operator
decides. Machines that run agents upload their sessions, and the operator answers them from a page. Redis holds the
conversation state that must outlive a browser tab or a restart; PostgreSQL holds the agent sessions.

## Codemap

| Part | What it does |
|---|---|
| `Sentinel/Program.cs` | configuration, Redis, the named HTTP clients and the listener token handler, the Anthropic chat client, OIDC sign-in and the `Operator` policy, health checks, Blazor, and the production-only telemetry, data protection and keepalive |
| `Sentinel/Listeners` | `ListenerCatalog` (configuration rules), `ListenerRegistry` (the live snapshot per listener), `ListenerRefreshService` (agent cards on a timer), `ListenerCardValidator` (origin pinning, feed support), `ListenerAgentCache` (one `A2AAgent` per card) |
| `Sentinel/Feeds` | the listener feed contract records, `FeedClient` (size-capped GETs against the configured address), `RedisFeedCache`, `FeedRefreshService` |
| `Sentinel/Conversations` | `ConversationKey` (operator + target), transcript and run records, `RedisConversationStore`, `SessionPolicy`, `ConversationLocks` |
| `Sentinel/Dispatch` | `DispatchQueue` and `DispatchWorker` (runs outside the circuit), `ListenerRunner` (one A2A turn), `ListenerUpdateClassifier` (task state and approval requests from raw A2A events), `ConversationJournal` and `ConversationEventHub` (write to Redis, then publish) |
| `Sentinel/Approvals` | the approval contract, `ApprovalService` (the only place a decision is made), `ApprovalLedger`, `RedisApprovalStore`, `RedisAuditLog` |
| `Sentinel/Orchestrator` | `OrchestratorAgentFactory` (a `ChatClientAgent` over Claude), `ListenerToolset` (`list_listeners`, `ask_listener`, the approval-gated `relay_to_caretaker`), `OrchestratorRunner` |
| `Sentinel/Sessions` | agent sessions: the upload contract, `SessionEndpoints` (the machines' API), `SessionActivity` (the stream that tells machines something changed), `OperatorSigner`, `PostgresSessionStore` with its SQL in `SessionSql`; an agent session is not a conversation, which is the operator talking to a listener |
| `Sentinel.Machine` | the service each machine runs: `SessionSync` (one pass: upload changed records, restore missing ones, mark pushed commits, fetch the operator's changes), `ActivityListener` (the stream from Sentinel), `SessionFiles` (the records folder), `SessionApi`, `GitCommitHistory`, `SessionSyncService` (when to make a pass, and the status file) |
| `Sentinel.Migrations` | the numbered SQL migrations and `MigrationRunner`, which applies each once, in name order, under an advisory lock |
| `Sentinel/Health` | `RedisHealthCheck` (registered, not part of `/health`), `KeepaliveService` |
| `Sentinel/Components` | `App`, `Routes`, `MainLayout`, the pages and the shared components; `DisplayMapper` holds every display decision |
| `Sentinel.Tests.Unit`, `Sentinel.Tests.Integration` | the two test tiers ([TESTING.md](TESTING.md)) |
| `.github/workflows/main_crgolden-sentinel.yml` | build, inspect, test, analyze and deploy |
| `NuGet.Config`, `.config/dotnet-tools.json`, `global.json`, `coverage.settings.xml` | package sources (`Shared` from GitHub Packages), pinned tools, the SDK, integration coverage settings |
| `gate.ps1`, `gate.steps.psd1`, `scripts/gate/` | the maintainers' local gate: its entry point, its step list and the scripts that hold Redis and PostgreSQL open around the integration tier (README.md, "Gate") |

## Data flow of one turn

1. The chat panel enqueues a `DispatchCommand` and returns at once.
2. `DispatchWorker` takes it, links a per-conversation cancellation source, and calls `ListenerRunner` (or
   `OrchestratorRunner` for the `sentinel` target).
3. `ListenerRunner` takes the conversation's lock, restores the serialized `A2AAgentSession` from Redis, starts a fresh
   session in the same A2A context when the last task finished, and streams `RunStreamingAsync` with the operator's id
   in the request metadata.
4. Every text delta is published to the circuit; every transcript entry and run state is written to Redis first and
   published second.
5. A task that ends in `input-required` with an approval data part becomes a `PendingApproval`. The operator's
   decision is sent back as a data part on the same task, which the listener resumes.

## Invariants

- **Only the UI decides an approval.** `ApprovalService.DecideAsync` is called from the approvals page and nowhere
  else; no tool the orchestrator sees can approve anything, and a unit test asserts the toolset's names.
- **Only the operator answers a question.** The upload contract has no answer field and refuses unknown members; the pages
  write answers through `IOperatorSessionStore`, which the API never uses.
- **A machine token opens only the sessions API.** The `Sessions` policy names the bearer scheme, the `sessions` scope and
  the configured `MachineClients`; pages accept only the cookie.
- **An upload never deletes.** A row missing from it is kept, and an answered question can no longer be changed or
  withdrawn.
- **A machine never misses an answer.** Every operator write takes the next number from the one row in
  `operator_changes`, so writes are ordered and a machine asks only for what came after its last number. A session that
  moves to another machine has its answers numbered again, so a machine it returns to gets those given meanwhile.
- **An event carries no content.** It says only that something changed, so a lost or repeated one costs a request and never
  an answer. A stream starts with one, so a machine that reconnects asks at once.
- **What the operator wrote is signed.** Only Sentinel holds the key, so a file on a machine cannot pass as an answer.
  An answer is signed together with the question it was given to.
- **The machine service reads only a record's commit messages.** It sends the file as it is and stores what the API returns,
  so whatever writes the records and the API agree on the rest of the shape without it. It never overwrites a record: an agent's tools
  write those, and the service only creates one that is missing.
- **An id in a response never names a path.** The machine service writes a file only for a session it has uploaded, was asked
  to restore, or gets back after losing its folder, and refuses an id that is not a plain file name.
- **Listener and feed content is data.** It is rendered as encoded text, never as `MarkupString`, and board or feed
  content is never put into the orchestrator's context.
- **Listener addresses come from configuration, never from a card.** A card whose interface URLs leave the configured
  origin, or are not https, marks the listener `Misconfigured` and is not used; feed URLs are always built from the
  configured base address; redirects are never followed.
- **A finished task never receives a follow-up.** After a terminal task state the next message starts a new session in
  the same context, because the Agent Framework A2A host rejects `ReferenceTaskIds`.
- **Runs belong to the worker, not the circuit.** A turn keeps going when the tab closes; on startup the worker resumes
  a run that holds a continuation token and marks the rest `Interrupted`.
- **The caretaker is reached only through `relay_to_caretaker`**, which needs the operator's approval;
  `ask_listener` refuses the caretaker.
- **`/health` reports only this app.** It answers exactly `Healthy`, the contract the fleet's health dashboard checks,
  and does not include Redis or any listener.
- **Prose is configuration.** The orchestrator's instructions, tool descriptions and the text Sentinel writes into
  transcripts come from `appsettings.json`.

## Boundaries

- Sentinel calls the listeners (A2A, agent cards, feeds), the identity provider (sign-in and listener tokens), the
  Anthropic API (orchestrator only), Redis and PostgreSQL. Only the operator's browser, the configured machines and the
  keepalive call Sentinel.
- Listeners trust a token for the `listeners` scope; Sentinel adds the operator's id as `sentinel.operator` request
  metadata so a listener can audit who asked.

## Cross-cutting concerns

- **Telemetry** is production-only: OpenTelemetry traces (with the `Sentinel` activity source and the Agent Framework
  spans) and metrics over OTLP, and Serilog to an Elasticsearch data stream. Background polls suppress their own
  instrumentation. `CallerTrace` names the user on each request's span before authorization, so a refused request
  names its user too.
- **Free tier**: 32-bit `win-x86`, no Always On (the keepalive), a daily CPU quota (modest refresh intervals) and a small
  WebSocket allowance (one or two operator tabs).
- **Warnings are errors**, and CI also fails on any `jb inspectcode` result and any open SonarCloud issue.
