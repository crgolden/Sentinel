# Sentinel

[![Build and deploy ASP.Net Core app to Azure Web App - crgolden-sentinel](https://github.com/crgolden/Sentinel/actions/workflows/main_crgolden-sentinel.yml/badge.svg)](https://github.com/crgolden/Sentinel/actions/workflows/main_crgolden-sentinel.yml)

[![Quality gate](https://sonarcloud.io/api/project_badges/quality_gate?project=crgolden_Sentinel)](https://sonarcloud.io/summary/new_code?id=crgolden_Sentinel)

An always-on operator portal, built as an ASP.NET Core 11 Blazor Server app on the Microsoft Agent Framework. It
watches and talks to any number of **listeners**: .NET apps that each run on their own server, specialize in one tool
(Grafana, SQL Server, Redis and so on) and expose an Agent Framework agent over the
[A2A protocol](https://a2a-protocol.org). One listener can be the **caretaker**, an unattended
agent that works queued events in short runs.

From one page the operator can:

- see every listener's status, skills and published health;
- chat with any listener directly;
- chat with **Sentinel**, a Claude orchestrator that decides which listeners to ask and combines their answers;
- approve or reject every risky action a listener or the orchestrator wants to take;
- follow every agent session: its goal, open work, log and commit messages, and answer its questions or ask it one;
- start a session on any connected machine, resume one with a message, or stop one;
- see which files each session has claimed and what sessions have handed to each other;
- follow the problems agents investigate, with the cause they found and the fix they drafted;
- read the reports sessions produce, every artifact the listeners publish, and the audit log of operator actions.

Where to read next:

- [ARCHITECTURE.md](ARCHITECTURE.md): how the parts fit together and the rules each one keeps.
- [LISTENERS.md](LISTENERS.md): the contract a listener implements to join Sentinel.
- [TESTING.md](TESTING.md): how to run each test tier.
- [DESIGN.md](DESIGN.md): the UI's visual rules.

## Architecture

```
Operator (browser, Blazor Server circuit)
  ├── Dashboard / listener pages ── IListenerDirectory ◄── ListenerRefreshService ── GET /.well-known/agent-card.json ──► listeners
  │                              └─ IFeedReader (Redis) ◄── FeedRefreshService ──────── GET /sentinel/v1/{status,artifacts} ──► listeners
  ├── Chat (listener or Sentinel) ── IDispatchQueue ──► DispatchWorker
  │                                                       ├── ListenerRunner ── A2A (HTTP+JSON, streaming) ──► listener
  │                                                       └── OrchestratorRunner ── Claude (Anthropic API) ── tools: list_listeners, ask_listener, relay_to_caretaker
  └── Approvals ── IApprovalService ──► audit log (Redis stream) + IDispatchQueue (the decision resumes the waiting task)
```

**Operator authentication:** cookie plus OpenID Connect against the fleet's identity provider (`OidcAuthority`), as the
confidential client `sentinel`. Every page requires a GUID `sub` and the `role` claim
`sentinel.operator`.

**Listener authentication:** every A2A and feed request carries a client-credentials access token for the scope
`listeners`, minted by the same identity provider and cached by `Duende.AccessTokenManagement`.

**Agent sessions:** each machine that runs agents uploads its sessions to `/api/agent-sessions` and fetches the operator's
answers and questions from it, with a client-credentials token for the scope `sessions`. Sentinel pushes a server-sent
event to every connected machine when something changes, and signs what the operator wrote. A machine cannot write an
answer, and its token opens no page.

**Long turns survive the browser:** runs execute in a background worker, not in the Blazor circuit. Every update is
written to Redis before it is pushed to the page, so a closed tab, a reconnect or a restart loses nothing but the
live stream.

## Technologies

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core 11, Blazor Server (interactive server render mode) |
| Agents | Microsoft Agent Framework 1.29 (`Microsoft.Agents.AI`, `Microsoft.Agents.AI.A2A`, `Microsoft.Agents.AI.Anthropic`) |
| Agent protocol | A2A 1.0 (HTTP+JSON binding, streaming, task lifecycle) |
| Orchestrator model | Claude through the Anthropic API (`OrchestratorOptions:Model`) |
| Persistence | Redis (conversations, transcripts, runs, approvals, cached feeds, audit stream), PostgreSQL (agent sessions and their reports, run queues, run results, investigations) |
| Auth | OpenID Connect (operators), OAuth 2.0 client credentials (listeners, machines) |
| UI | Tailwind CSS 4, compiled by the build ([DESIGN.md](DESIGN.md)) |
| Observability | OpenTelemetry to Grafana Alloy (OTLP), Serilog to Elasticsearch |
| Hosting | Azure App Service (Windows, .NET 11, F1 plan, `win-x86`) |

## Prerequisites

| Tool | Notes |
|---|---|
| [.NET 11 SDK](https://dotnet.microsoft.com/download) | `global.json` pins `11.0.100` and rolls forward to the latest feature band |
| [Node.js](https://nodejs.org) | Version 24 or later, with npm. The build installs the stylesheet's compiler with it |
| GitHub personal access token | `read:packages` scope, for the `Shared` package on the `crgolden` GitHub Packages feed (`NuGet.Config`). Store it as the `GitHub` source's credentials in your user NuGet configuration, never in this repo |
| Redis | Any Redis the app can reach, with a password |
| PostgreSQL | Version 17 or later, with a database for Sentinel |
| OpenID Connect provider | Registers the `sentinel` client, the `sentinel` identity resource carrying `role`, and the `listeners` API scope (see [Identity registration](#identity-registration)) |
| Anthropic API key | For the orchestrator. Not needed for the tests |

## Clone and build

```powershell
git clone https://github.com/crgolden/Sentinel.git
cd Sentinel
dotnet tool restore
dotnet build Sentinel.slnx
```

## Configuration

```powershell
dotnet user-secrets set "SentinelClientSecret" "<client secret>" --project Sentinel/Sentinel.csproj
dotnet user-secrets set "AnthropicApiKey" "<api key>" --project Sentinel/Sentinel.csproj
dotnet user-secrets set "RedisPassword" "<local redis requirepass>" --project Sentinel/Sentinel.csproj
dotnet user-secrets set "SentinelDatabaseConnection" "Host=localhost;Username=<login>;Password=<password>;Database=sentinel" --project Sentinel/Sentinel.csproj
dotnet user-secrets set "OperatorSigningKey" "<private key>" --project Sentinel/Sentinel.csproj
```

`OperatorSigningKey` is an RSA private key as unencrypted PKCS#8, in base64. This prints a new one:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RSA]::Create(3072).ExportPkcs8PrivateKey())
```

Create the database's tables, and run this again after pulling a new migration:

```powershell
$env:SENTINEL_MIGRATIONS_DATABASE = "Host=localhost;Username=<owner>;Password=<password>;Database=sentinel"
dotnet run --project Sentinel.Migrations/Sentinel.Migrations.csproj
```

These are the keys `Sentinel/appsettings.Development.json` leaves null. Listeners are configured as a list:

```json
"Listeners": [
  { "Id": "grafana", "DisplayName": "Grafana", "BaseAddress": "https://grafana-listener.example/", "Kind": "Tool", "Pinned": true },
  { "Id": "caretaker", "DisplayName": "Caretaker", "BaseAddress": "https://caretaker-listener.example/", "Kind": "Caretaker", "Pinned": true }
]
```

On App Service the same list is written as `Listeners__0__Id`, `Listeners__0__BaseAddress` and so on.

| Key | Where | Notes |
|---|---|---|
| `OidcAuthority` | Development file, App Service | the identity provider's issuer URL |
| `SentinelClientId`, `SentinelClientSecret` | `appsettings.json`; secret in User Secrets or a Key Vault reference | one confidential client serves both the operator sign-in and the listener tokens |
| `ListenerScope` | `appsettings.json` | `listeners` |
| `AnthropicApiKey` | User Secrets, Key Vault reference | the orchestrator's key |
| `RedisHost`, `RedisPort`, `RedisSsl`, `RedisPassword`, `RedisDatabase` | Development file, User Secrets, App Service | every key Sentinel writes lives under `sentinel:` |
| `SentinelDatabaseConnection` | User Secrets, Key Vault reference | the PostgreSQL connection string; its login needs to read and write rows, not to change tables |
| `OperatorSigningKey` | User Secrets, Key Vault reference | the key that signs the operator's answers and messages; agents' tools check them with its public half |
| `SessionActivityOptions` | `appsettings.json` | how often an idle activity stream sends a heartbeat |
| `CommandExpiryOptions` | `appsettings.json` | how long a session command waits for its machine, and how often Sentinel looks for one that waited too long |
| `MachineClients` | App Service | the client ids allowed to use the machines' API (`/api/agent-sessions`, `/api/session-states`, `/api/machine-status`, `/api/session-commands`, `/api/run-queue`, `/api/run-results`, `/api/investigations`), as a list |
| `Listeners` | App Service | see above; ids are lowercase, unique, and never `sentinel` |
| `OrchestratorOptions` | `appsettings.json` | model, output budget, instructions and tool descriptions; the prose sent to the model is configuration |
| `ListenerRefreshOptions`, `FeedRefreshOptions`, `DispatchOptions`, `ConversationOptions` | `appsettings.json` | polling intervals, size limits, concurrency, transcript length |
| `TranscriptTextOptions`, `TelemetryOptions` | `appsettings.json` | the text Sentinel writes into transcripts, and the metric descriptions |
| Production only: `AlloyEndpoint`, `ElasticsearchNode`, `ElasticsearchUsername`, `ElasticsearchPassword`, `BlobUri`, `DataProtectionKeyIdentifier`, `DefaultAzureCredentialOptions`, `KeepaliveIntervalMinutes` | App Service | telemetry, data protection and the Free-tier keepalive |

## Run locally

```bash
dotnet run --project Sentinel/Sentinel.csproj
```

The app starts at `https://localhost:7180`. `/health` (body exactly `Healthy`) and `/ping` are anonymous; every page
needs an operator sign-in.

## Machine service

`Sentinel.Machine` runs on each Windows machine whose agent sessions Sentinel shows, as the account that runs the agents.
It makes a pass over `SyncOptions:RecordsFolder` as soon as an agent's tool writes there, at once when Sentinel tells it
something changed, and every `SyncOptions:IntervalSeconds` in case it missed either. It asks for changes only when told, or
while it has no activity stream:

| File in the folder | Written by | Holds |
|---|---|---|
| `<session id>.json` | the agent's own tools | the session, in the shape `PUT /api/agent-sessions/{id}` takes |
| `operator/<session id>.json` | the service | `answered`, the questions the operator answered, `asked`, what the operator asked, `committed`, the commit messages whose commit reached origin, `marked`, the ones the operator marked committed, `handoffs`, the work this session was handed or handed over, and `decided`, the permission requests the operator decided |
| `reports/<session id>/<report id>.html` | the agent's own tools | the page of a report the session's record lists |
| `restore/<session id>.json` | the agent's own tools | nothing: it asks for that session's record from Sentinel, and the service deletes it when done |
| `sync/state.json`, `sync/status.json` | the service | what was sent and refused; when it last ran, `failure` if it could not sync at all, `problems` with single records, reports, the run queue, results, states or commands, and whether it is listening |
| `sync/run-queue.json` | the service | the run queue as Sentinel last gave it, and the actions Sentinel has not received |
| `sync/turn.json` | the service | the run whose turn came because the operator changed the queue while nothing was running |

A record that was uploaded and then deleted is restored from Sentinel, and a machine whose folder is gone gets all of its
sessions back. A machine can read only its own sessions. A `restore` request for a session of another machine moves the session
here first, which its page shows.

At least every `SyncOptions:CheckInSeconds`, and at once when its problems change, the service tells Sentinel that it is working
(`PUT /api/machine-status`, with `problems` or null). The portal shows when each machine last reported, and its problems.
Sentinel counts each one in `sentinel.machines.check_ins`, by `machine`, so an alert can tell when a machine falls silent.

A commit message that is ready and names its `checkout` in `detail` is marked landed once a commit with that message is on
a branch of `origin`, as that checkout knows it; the service never fetches. The operator can mark one committed on the
session's page first, which `marked` tells apart from a landing, and can take the mark back, which sends the row again with
`markedAt` null. A mark and a landing belong to one `writtenAt`: a message written again with a new time has neither. One that is not ready can say why in `detail`, as `notReadyReason`. `GitOptions:Path` names the Git to ask.

Each row in `answered`, `asked` and `decided` carries a `signature`: `signed` is the exact text Sentinel signed, a JSON object with
`kind`, `sessionId`, `id`, `text`, `at` and `about`, and `value` is its RSA-PSS signature over SHA-256 with a 32-byte salt, in base64.
Sentinel signs at the moment the operator clicks and stores the signature with the row, so a row written straight into the
database has none, and its `signature` is null. Any program on the machine can write these files, so a tool that acts on an answer checks the signature and reads the
answer from `signed`. For an answer, `about` holds the `question`, `context`, `recommendation` and `options` it was given to,
so an answer cannot be moved to another question; otherwise it is null. For a decision, `text` is `allow` or `deny`, and
`permission` holds the `tool` and `detail` it was given to.

### Claims, hand-offs, permissions and reports

A record can also hold these lists. Each may be left out:

| List | A row holds |
|---|---|
| `claims` | `id`, `repository`, `paths`, `claimedAt`, `releasedAt`: files the session is changing, held until released |
| `handoffs` | `id`, `toSessionId`, `summary`, `detail`, `handedAt`: work it hands to another session, on any machine |
| `taken` | `fromSessionId`, `id`, `outcome`, `takenAt`: its answer to a hand-off addressed to it |
| `permissions` | `id`, `tool`, `detail`, `requestedAt`, `closedAt`: a tool call that needs the operator's permission, open until decided or closed |
| `reports` | `id`, `kind`, `title`, `summary`, `producedAt`, `findings` (each a `key` and a `detail`) |

Sentinel gives a hand-off to the machines of both sessions, and again once it is taken. A row in `handoffs` of
`operator/<session id>.json` has no signature: another session wrote it, so it is never the operator's word.

The service sends a report's page after the record that lists it, and again when the file changes. The page is one HTML
file. Sentinel shows it in a sandboxed frame: its scripts run, but cannot reach Sentinel, submit a form or open a window.

### Run queue

A machine does one long run at a time, such as a build and test of a repository, and the operator orders the ones that wait.
A tool on the machine sends one action to the named pipe `RunQueueOptions:PipeName`, as one line of JSON, and reads one line
back. Only the account that runs the service can open the pipe.

| `kind` | Also needs | Does |
|---|---|---|
| `List` | nothing | asks for the queue |
| `Join`, `Leave` | `sessionId`; `repository` to join | takes a place at the back, or gives it up |
| `Expire` | `sessionId`, `headSince` | removes the first run if it has been first since exactly then |
| `Start` | `repository`; `sessionId` if it has one | makes the run active and takes it out of the queue |
| `HandOver` | nothing | ends the active run, so the first one waiting is next |

The answer holds `queue` (`active`, `waiting` in order) and `failure`. If Sentinel does not answer within
`RunQueueOptions:AnswerSeconds`, `failure` says why and `queue` is the last known one with the action applied. The service sends
the action later, before any newer one.

### Run results

Every `RunResultOptions:IntervalSeconds` the service runs `RunResultOptions:Command`, a program and its arguments in which
`%VAR%` is expanded, and sends what it printed to `PUT /api/run-results` if that changed. Left out, nothing is reported.
`RunResultOptions:Environment` names variables to set for it.
The command prints a JSON array with the latest run of every checkout on the machine:

| Field | Holds |
|---|---|
| `repository`, `checkout` | what was run, and in which folder |
| `sessionId` | the agent session that started it, or null |
| `startedAt`, `completedAt` | when; `completedAt` is null while it runs |
| `verdict` | `running`, `passed`, `failed`, `stopped`, `drifted` (the checkout changed under it), `superseded` or `landed` |
| `current` | whether the checkout still holds what the run proved |
| `outdatedBy` | what changed since, as a list |
| `steps` | per step `name`, `verdict` (`passed`, `failed`, `carried`, `not-run`, `not-reached`), `detail` and `seconds` |

A checkout missing from the array leaves the list of latest runs, and its runs stay in the repository's history.

### Session states

`SessionStateOptions` takes the same `Command`, `Environment` and `IntervalSeconds`, and its output goes to
`PUT /api/session-states`: a JSON array with what each session on the machine is doing.

| Field | Holds |
|---|---|
| `sessionId` | a session this machine has uploaded; any other is ignored |
| `stoppedAt` | when its process ended, or null while it runs |
| `timeline` | its latest steps, newest first: `at`, `kind` (`operator`, `agent`, `tool`, `failure`) and `text` |

Each report replaces the last one. The command must remove secrets from `text` before it prints them.

### Investigations

`InvestigationOptions` takes the same `Command`, `Environment` and `IntervalSeconds`, and its output goes to
`PUT /api/investigations`: a JSON array with the problems the machine's agents look into, such as alerts.

| Field | Holds |
|---|---|
| `id`, `summary`, `application` | the problem, and the application it is in, or null |
| `status` | `open`, `diagnosed`, `fix-drafted`, `fix-landed`, `fix-deployed`, `validated` or `closed` |
| `cause`, `closedReason` | what was found, and why it was closed without a fix; null until known |
| `openedAt`, `changedAt` | when |
| `runs` | per run `id`, `queuedAt`, `startedAt`, `completedAt`, `outcome`, `sessionId` and `report` |
| `draft` | null, or the drafted fix: `repository`, `branch`, `status` (`ready`, `red`, `ungated`, `changed`, `outdated`, `released`, `stray`, `clean`), `detail`, `files` and `patch` |

One missing from the array keeps its last state. The command must remove secrets from what it prints.

### Session commands

The operator can start a session on a machine, resume one that has ended, or stop one that is running. For each command the
service starts `SessionCommandOptions:Command`, a program and its arguments in which `%VAR%` is expanded, with the variables in
`SessionCommandOptions:Environment`. It writes one JSON object to the program's standard input:

| Field | Holds |
|---|---|
| `id` | the command |
| `sessionId` | the session; for `start`, the id the new session must take |
| `action` | `start`, `resume` or `stop` |
| `message` | what the operator wrote, or null for `stop` |

The program prints one JSON object and exits with 0: `outcome` (`done` or `refused`) and `detail`, the reason or anything
worth telling the operator. Any other exit code is a failure, with standard error as the reason. The program answers as soon as
the session is started or stopped, within `SessionCommandOptions:AnswerSeconds`; it does not wait for the session's work. It must
refuse to resume a session that is still open, because two processes would then write one session.

Commands are carried out one at a time, in order. One that was cut off, because the service stopped, is reported as failed and
never tried again: it may already have happened. A command that no machine takes within
`CommandExpiryOptions:ExpireAfterMinutes` expires and is never carried out, and until a machine takes it the operator can cancel
it. With no `Command` configured, every command is refused.

### Setup

To set a machine up, publish the project to a
folder, write `settings.json` beside the program, store the client's secret, and start the program at logon:

```json
{
  "MachineOptions": { "OidcAuthority": "https://identity.example", "SentinelAddress": "https://sentinel.example", "ClientId": "<machine client id>" },
  "SyncOptions": { "RecordsFolder": "<the folder the agents' tools write to>" }
}
```

```powershell
Read-Host -MaskInput | .\Sentinel.Machine.exe set-secret
```

The program keeps the secret in its own folder and writes nowhere but there and the records folder. Windows encrypts the
secret for the account that stored it, so no other account can use it. The machine's client id must
be listed in Sentinel's `MachineClients`.

## Caretaker

`Sentinel.Listeners.Caretaker` is a listener that works queued events in short unattended runs. It runs on its own server, as
a Windows service or a console app, and shares Sentinel's PostgreSQL database.

| Event from | How |
|---|---|
| the operator | an A2A message from Sentinel; messages in one conversation share one agent session |
| another program | `POST /events` with `id` and `body` |
| an alerting tool | `POST /events/alerts` with a Grafana webhook body; each firing alert is one event |
| a schedule | an entry in `Schedules`: `Name`, `Body`, `Every` (a time span) and `At` (the UTC time of the first one) |
| an earlier run | a follow-up the run asked for, from source `follow-up` |

An event is stored once per source and id, so sending it again changes nothing. A schedule missed while the service was down
fires once. To move a schedule, change its `At` or `Every`; to end it, remove it.

For each event the service starts `RunOptions:Command`, a program and its arguments in which `%VAR%` is expanded, with
the variables in `RunOptions:Environment`. It writes one JSON object to the program's standard input:

| Field | Holds |
|---|---|
| `eventId`, `source`, `body` | the event; a `body` from any source but `operator` and `timer` is untrusted text |
| `sessionId` | the agent session to start, or to resume if it exists |
| `attempt`, `failure` | which attempt this is, and why the last one ended |
| `schedule`, `receivedAt` | the schedule that sent the event, or null, and when the event arrived |
| `answeredQuestion` | the question the session was waiting on, now answered or withdrawn, or null |

The program prints one JSON object and exits with 0. Any other exit code is a failed run, with standard error as the reason:

| Field | Holds |
|---|---|
| `kind` | `completed`, `waiting`, `failed` or `postponed` |
| `reply` | what the run has to say, when completed |
| `question` | the id of the session's question it waits on, when waiting |
| `failure` | why it failed or was postponed |
| `retryAt` | when to try a postponed run again; left out, after `CaretakerOptions:RetryDelay` |
| `followUps` | events to queue later: `name`, `body`, `dueAt`; a name used again replaces the earlier follow-up |

A run that takes longer than `RunOptions:Limit` is stopped with every process it started, and counts as failed. When the service
ends, its runs are stopped too, but only postponed. The operator can cancel an event until the service restarts; after that
it runs to its end, and its reply is in the reply feed. A failed run is tried again until `CaretakerOptions:MaxAttempts`.
The status feed shows it from the first failure, and a postponed one too. Waiting and postponed runs do
not count as attempts, so a program postpones only what passes by itself, such as a usage limit; a run it cannot start has
failed. The program must refuse to resume a session that is still running, by postponing: a run can outlive a
service that was killed.

A schedule can name a `Check`, a program and its arguments. When a run says it completed that schedule's event, the service
starts the check with the same JSON object as input. Exit code 0 accepts the run. Any other makes it a failed run, with the
check's standard error as the reason, so the next attempt is told what is missing.

`RunOptions:Companion` is a program the service keeps running beside its runs, as the same account, and starts again when it
ends. Name the [machine service](#machine-service) there to carry the runs' records, questions and answers: the account never
signs in, so nothing else would start it. It needs a machine client of its own, since the computer's other account has one too.

| Key | Notes |
|---|---|
| `OidcAuthority`, `PublicAddress` | the identity provider, and the https address Sentinel reaches this listener at |
| `SentinelDatabaseConnection` | the same database as Sentinel's |
| `EventSources` | per source, its name and the SHA-256 hash of its key in hexadecimal; the source sends the key as a bearer token |
| `CaretakerOptions` | runs at a time (`Lanes`), further runs kept for the operator's messages (`OperatorLanes`), how often to look for work, attempts and delays |
| `CardOptions`, `TextOptions` | the agent card and the texts the service writes |
| `RunOptions:Account` | the account a run works as, on Windows: `Domain`, `UserName`, `Password`, and `Folder`, where it starts. The run gets that account's own environment, so it cannot read this service's settings or variables; `RunOptions:Environment` must then be empty. The service needs an account of its own that may start programs as another user, which `LocalSystem` cannot |
| `Kestrel:Endpoints:Listener:Url` | the address the listener is served at behind its reverse proxy |
| `Kestrel:Endpoints:Upstreams:Url` | the loopback address of the credential proxy |
| `Upstreams` | the services a run reaches through the credential proxy |
| Production only: `AlloyEndpoint` | where traces and metrics go |

`caretaker.json` holds the defaults. `settings.json` beside the program overrides them, and environment variables override both.
Traces name each run's event, session and outcome; the counter `caretaker.runs` counts runs by outcome, and
`caretaker.companion.ends` how often the companion ended. The gauge
`caretaker.worker.silence` is how many seconds ago the worker last looked for events. It is always reported, so an alert
on its value and on its absence covers a stuck worker and a stopped service.

### Credential proxy

A run calls a service without holding its credential. The caretaker listens on a second address, for this machine only, and
adds the credential on the way out: `http://127.0.0.1:5281/<name>/<path>` goes to `<Address>/<path>`.

```json
"Upstreams": {
  "metrics": {
    "Address": "https://metrics.example.com",
    "Header": "Authorization",
    "Credential": "Bearer <token>",
    "Allow": [
      { "Method": "GET", "Path": "/api/search" },
      { "Method": "GET", "Path": "/api/dashboards/*" }
    ]
  }
}
```

`Path` matches exactly, case included; `/*` at its end matches everything below it. Any other call gets 403 and is never sent. A
path holding an encoded `%` or a backslash is refused too, since the service could read it as another path. Only the `Accept`,
`User-Agent` and `Content-Type` headers are passed on, and redirects are returned, not followed. A service that does not
answer gives 502.

Every program on the machine can use the proxy, so list only what any of them may read. It keeps a credential from a run
only if the run cannot read `settings.json` or the service's environment: start runs under another account.
Each call, a refused one included, is a trace named `caretaker.upstream` and counts in `caretaker.upstream.calls`.

## Project Structure

```
Sentinel/                     # the portal: listeners, feeds, dispatch, approvals, orchestrator, Blazor UI
Sentinel.Listeners.Caretaker/ # the listener that works queued events in short unattended runs
Sentinel.Machine/             # the service that syncs a machine's agent sessions with the portal
Sentinel.Migrations/          # the PostgreSQL migrations and the console app that applies them
Sentinel.Tests.Unit/          # xUnit v3 + Moq + bUnit, Category=Unit, no external dependencies
Sentinel.Tests.Integration/   # xUnit v3, Category=Integration: real Redis and PostgreSQL, in-process Agent Framework A2A listeners
```

## Tests

```powershell
dotnet build Sentinel.Tests.Unit --configuration Debug
.\Sentinel.Tests.Unit\bin\Debug\net11.0\Sentinel.Tests.Unit.exe -trait "Category=Unit"

$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:RedisDatabase = "1"
dotnet build Sentinel.Tests.Integration --configuration Debug
pwsh -File scripts/gate/Use-IntegrationPostgres.ps1 .\Sentinel.Tests.Integration\bin\Debug\net11.0\Sentinel.Tests.Integration.exe -trait "Category=Integration"
```

See [TESTING.md](TESTING.md) for the full guide.

## Gate

`gate.ps1` is the maintainers' gate. The steps it runs are data: `gate.steps.psd1` lists each one by its workflow
step name, with its command, the files it reads and how its result is judged, and
`scripts/gate/Use-IntegrationRedis.ps1` and `Use-IntegrationPostgres.ps1` hold a Redis and a PostgreSQL open around the
integration tier. `gate.ps1` hands that list to
the `Invoke-RepoGate.ps1` script beside the gate library that the `GATE_LIBRARY` environment variable names; unset, as
in a plain clone, it stops at once with `GATE: FAILED` and records nothing. To gate with a library of your own, set
`GATE_LIBRARY` to a script in a folder that holds an `Invoke-RepoGate.ps1` taking `-RepoPath` and `-Only` and reading
`gate.steps.psd1`. To gate a change without that library, run the checks CI runs, in this order:

```powershell
dotnet tool restore
dotnet build --no-incremental --configuration Release -warnaserror
dotnet jb inspectcode Sentinel.slnx --no-build -e=WARNING --output=inspectcode.sarif
node --test "Sentinel/ScriptTests/*.test.js"
dotnet test --project Sentinel.Tests.Unit --no-build --configuration Release -- --filter-trait "Category=Unit"
dotnet test --project Sentinel.Tests.Integration --no-build --configuration Release -- --filter-trait "Category=Integration"
```

`jb inspectcode` passes only when `inspectcode.sarif` holds no results; the integration tier needs Redis on database 1 and
`SentinelDatabaseConnection` naming a PostgreSQL database that ends in `_test`.

## Identity registration

The identity provider needs, before the first deployment:

- a confidential client `sentinel` with the `authorization_code` grant (PKCE required), redirect `https://<site>/signin-oidc`,
  post-logout redirect `https://<site>/signout-callback-oidc`, scopes `openid`, `profile` and `sentinel`, and the
  `client_credentials` grant for the scope `listeners`;
- an identity resource `sentinel` whose user claim is `role`, and the operator's account holding `role` =
  `sentinel.operator`;
- an API scope `listeners`, which every listener requires on the tokens it accepts;
- an API scope `sessions`, and one client per machine with only the `client_credentials` grant and that scope.

## Deployment

The GitHub Actions workflow runs on pushes to `main`, pull requests and manual dispatch.

1. Builds the solution under a SonarCloud analysis, then runs `jb inspectcode`.
2. Runs the script tests and the unit tests with coverage.
3. Runs the integration tests against the Redis named by `REDIS_HOST` and a PostgreSQL service
   container (on push to `main` and `workflow_dispatch`).
4. Publishes the app for `win-x86` (the Free tier runs 32-bit) and uploads the artifact.
5. Ends the SonarCloud analysis and fails on any open Sonar issue.
6. On anything but a pull request, applies the database migrations, then signs in to Azure with OpenID Connect and deploys to the `crgolden-sentinel` App
   Service.

The App Service must have **Web sockets** turned on: Blazor Server falls back to long polling without them, which costs
far more of the Free tier's CPU quota. The Free tier has no Always On, so `KeepaliveService` pings `/ping` every
`KeepaliveIntervalMinutes`.

Repository secrets: `SONAR_TOKEN`, `PACKAGES_READ_TOKEN`, `REDIS_PASSWORD`, `SENTINEL_MIGRATIONS_DATABASE`
(the connection string of the database's owner), `AZUREAPPSERVICE_CLIENTID`,
`AZUREAPPSERVICE_TENANTID`, `AZUREAPPSERVICE_SUBSCRIPTIONID`. Repository variables: `SONAR_PROJECT_KEY`,
`SONAR_ORGANIZATION`, `REDIS_HOST`, `REDIS_PORT`, `REDIS_DATABASE_TEST`.
