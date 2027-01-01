# Architecture

## Bird's-eye view

One ASP.NET Core app, `Sentinel`, serves a Blazor Server operator portal. It keeps a registry of configured
listeners, refreshes each one's A2A agent card and published feeds on a timer, and turns operator messages into A2A
turns run by a background worker. A Claude orchestrator agent can ask listeners on the operator's behalf through tools.
Anything a listener or the orchestrator wants to do that needs a human waits as a pending approval until the operator
decides. Machines that run agents upload their sessions, and the operator answers them from a page. Redis holds the
conversation state that must outlive a browser tab or a restart; PostgreSQL holds the agent sessions, with their file
claims, hand-offs and reports, and each machine's run queue, run results and investigations.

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
| `Sentinel/Sessions` | agent sessions: the upload contract, `SessionEndpoints` (the machines' API), `OperatorEndpoints` (the operator's forms, for a page that is not live yet), `CarriedSessions` (hands a rendered session to the live page that replaces it), `SessionActivity` (the stream that tells machines something changed), `SessionStateEndpoints` (takes what each session is doing), `MachineStatusEndpoints` (takes a machine's check-in), `CommandEndpoints` (gives a machine the operator's next command and takes its outcome), `CommandExpiryService` (ends commands no machine took in time), `OperatorSigner`, `PostgresSessionStore` with its SQL in `SessionSql`, `PermissionSql` and `CommandSql`, `PostgresBoardReader` (claims, hand-offs and reports across sessions) with its SQL in `BoardSql`, `ReportEndpoints` (takes a report's page from a machine); an agent session is not a conversation, which is the operator talking to a listener |
| `Sentinel/RunQueues` | the runs each machine has active and waiting: `RunQueueEndpoints` (the machines' API), `QueueOrder` (what a move does), `PostgresRunQueueStore` with its SQL in `RunQueueSql` |
| `Sentinel/RunResults` | the latest run of each checkout on each machine, and each repository's history: `RunResultEndpoints` (the machines' API), `PostgresRunResultStore` with its SQL in `RunResultSql` |
| `Sentinel/Investigations` | the problems each machine's agents look into, with their runs and drafted fixes: `InvestigationEndpoints` (the machines' API), `PostgresInvestigationStore` with its SQL in `InvestigationSql` |
| `Sentinel.Machine` | the service each machine runs: `SessionSync` (one pass: upload changed records, restore missing ones, mark pushed commits, fetch the operator's changes and hand-offs, send report pages), `ActivityListener` (the stream from Sentinel), `SessionFiles` (the records folder), `RecordWatcher` (starts a pass when an agent's tool writes a record), `SessionApi`, `GitCommitHistory`, `SessionSyncService` (when to make a pass), `StatusReporter` (the status file, and the check-in with Sentinel), `RunQueuePipe` (takes run queue actions from the machine's tools), `RunQueueCarrier` (sends them in order, and keeps those Sentinel has not received), `OutputReporter` (sends what a configured command prints: run results, session states, investigations), `CommandCarrier` (takes the operator's commands one at a time and reports their outcome), `CommandProgram` (the configured program that carries one out) |
| `Sentinel.Listeners.Caretaker` | the caretaker listener: `EventEndpoints` (events and alerts from configured sources), `OperatorMessages` (its A2A turns), `EventWorker` (claims events and runs them), `PostgresEventStore` with its SQL in `EventSql`, `ProgramRuns` (starts the configured program for a run, then its schedule's check), `CompanionService` (keeps the program that carries the runs' records running), `CredentialProxy` (the listed calls a run makes to other services), `StatusFeed` and `ReplyFeed` |
| `Sentinel.Migrations` | the numbered SQL migrations and `MigrationRunner`, which applies each once, in name order, under an advisory lock |
| `Sentinel/Health` | `RedisHealthCheck` (registered, not part of `/health`), `KeepaliveService` |
| `Sentinel/Components` | `App`, `Routes`, `MainLayout`, the pages and the shared components; `DisplayMapper` holds every display decision; `LiveComponentBase` loads a page again when `StoreChanges` says that what it shows changed; `LiveOnly` disables the controls that need a connection; `UnsentText` keeps what the operator typed and has not sent |
| `Sentinel/wwwroot/connection.js` | starts Blazor in the browser, reloads a page that cannot connect, holds buttons back while a connection is lost, and keeps text typed while the page is not live; its tests are in `Sentinel/ScriptTests` |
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
- **Only the operator answers a question.** The upload contract has no answer field and refuses unknown members; the pages and
  their forms write answers through `IOperatorSessionStore`, which the machines' API never uses.
- **A form is posted only from a page.** `OperatorEndpoints` takes the operator's cookie, never a machine token, and every
  endpoint binds a form, because that binding is what checks the antiforgery token. Approvals, permission decisions and
  commands have no form.
- **Sending twice saves once.** A page names an ask's id before it is sent, and the store ignores an id it already holds.
- **Only the operator decides a permission request.** The upload contract has no decision field, and the pages decide through
  `IOperatorSessionStore`. What a request asks for cannot be changed once uploaded, and the decision is signed with it, so an
  allowed call is the one the operator saw.
- **Only the operator commands a session.** Commands are created through `IOperatorSessionStore`, which the API never uses; a
  machine can only take its own next command and report how it ended. A command is one of three fixed actions on a session
  id, and its message is data for the program, never part of a command line. Each is stored with who sent it, when, to which
  machine, and its outcome.
- **A command runs at most once.** Taking it is recorded before it runs, so one that a machine takes a second time was cut
  off, and is reported as failed. A session has one unfinished command at a time. One that no machine takes in time expires,
  so a machine that was off never carries out an old command, and only one that no machine took can be canceled.
- **A machine reads only its own sessions.** To continue one from another machine it must first move the session to itself, so a
  read across machines always leaves a trace.
- **Only the operator orders a run queue.** A machine joins, leaves, expires the first run, starts one or hands over, each as
  one action on its own queue; it never sends an order, so it cannot undo a move. Moves go through
  `IOperatorRunQueueStore`, which the API never uses.
- **A run's first place expires only if nothing changed.** The machine names the time the run became first, and a move gives
  the new first run a new time.
- **Nobody edits a run result.** It comes only from a machine's report, and only the machine that holds the checkout can say
  whether it is still current. The pages show results and offer no action.
- **The app deletes no row.** Its database login needs only select, insert and update, so a run that leaves a queue is
  marked, not removed.
- **A machine token opens only the machines' API** (`/api/agent-sessions`, `/api/session-states`, `/api/machine-status`, `/api/session-commands`, `/api/run-queue`, `/api/run-results`, `/api/investigations`). The `Sessions` policy names the bearer scheme, the `sessions` scope and
  the configured `MachineClients`; pages accept only the cookie.
- **An upload never deletes.** A row missing from it is kept, and an answered question can no longer be changed or
  withdrawn.
- **A machine never misses an answer.** Every operator write takes the next number from the one row in
  `operator_changes`, so writes are ordered and a machine asks only for what came after its last number. A session that
  moves to another machine has its answers numbered again, so a machine it returns to gets those given meanwhile.
- **A session's end has two sources, kept apart.** A record can say `endedAt`; the machine reports `stoppedAt` from the process.
  A restored record therefore never carries an end that only the process had.
- **A hand-off is taken only by the session it names.** A receipt from any other session changes nothing, and a hand-off
  uploaded again is not delivered again.
- **A hand-off is not signed.** Another session wrote it, so nothing may treat it as the operator's word.
- **A report's page cannot reach the portal.** Agents write it, so it is shown only through `srcdoc` in a frame whose
  `sandbox` allows scripts and nothing else. Never add `allow-same-origin`: the page's scripts would then act as the
  operator. The page has no address of its own.
- **An open page is never stale.** Everything that writes to a store announces it on `StoreChanges` after the commit, and a page
  that shows stored data inherits `LiveComponentBase` and names the changes it shows. The announcements stay in the process, so
  the app runs as one instance.
- **An event carries no content.** It says only that something changed, so a lost or repeated one costs a request and never
  an answer. A stream starts with one, so a machine that reconnects asks at once.
- **What the operator wrote is signed.** Only Sentinel holds the key, so a file on a machine cannot pass as an answer.
  An answer is signed together with the question it was given to, when the operator clicks and never later, so a row
  written straight into the database stays unsigned. An answer to a question that changed since it was shown is not taken.
- **The machine service reads only a record's commit messages.** It sends the file as it is and stores what the API returns,
  so whatever writes the records and the API agree on the rest of the shape without it. It never overwrites a record: an agent's tools
  write those, and the service only creates one that is missing.
- **An id in a response never names a path.** The machine service writes a file only for a session it has uploaded, was asked
  to restore, or gets back after losing its folder, and refuses an id that is not a plain file name.
- **Listener and feed content is data.** It is rendered as encoded text, never as `MarkupString`, and feed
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
- **The caretaker keeps nothing in memory that it cannot lose.** An event is stored before its sender gets an answer, once
  per source and source id. One service works at a time, held by an advisory lock on an open connection; when it gets the
  lock it returns every event left running to the queue.
- **A question never blocks the caretaker.** An event that waits for an answer frees its lane, and becomes due again once the
  question it names is answered or withdrawn. Two events of one session never run at the same time.
- **A long run never holds up the operator.** `OperatorLanes` take only the operator's messages.
- **A run's word is not enough where its schedule names a check.** The service runs the check itself, and a refusal makes the
  run a failed one.
- **A run cannot change the caretaker's schedule.** It can ask for a follow-up, but not under the name of a configured schedule.
- **The caretaker knows no agent.** It hands an event to a configured program and reads back how the run ended.
- **A run never needs a service credential.** `CredentialProxy` adds it to a call that `Upstreams` lists by method and path, and
  refuses every other call. It is told apart by the port a request arrives on, not by the caller's address: behind a reverse
  proxy on the same machine, every request comes from loopback. Nothing else is served on that port, and the proxy on no other.
- **`/health` reports only this app.** It answers exactly `Healthy`, the contract the fleet's health dashboard checks,
  and does not include Redis or any listener. The caretaker's own `/health` also fails when its worker falls silent.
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
