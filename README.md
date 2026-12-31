# Sentinel

[![Build and deploy ASP.Net Core app to Azure Web App - crgolden-sentinel](https://github.com/crgolden/Sentinel/actions/workflows/main_crgolden-sentinel.yml/badge.svg)](https://github.com/crgolden/Sentinel/actions/workflows/main_crgolden-sentinel.yml)

[![Quality gate](https://sonarcloud.io/api/project_badges/quality_gate?project=crgolden_Sentinel)](https://sonarcloud.io/summary/new_code?id=crgolden_Sentinel)

An always-on operator portal, built as an ASP.NET Core 11 Blazor Server app on the Microsoft Agent Framework. It
watches and talks to any number of **listeners**: .NET apps that each run on their own server, specialize in one tool
(Grafana, SQL Server, Redis and so on) and expose an Agent Framework agent over the
[A2A protocol](https://a2a-protocol.org). One listener can be the **caretaker**, an unattended
agent that works queued events in short runs and publishes the coordination board and audit reports.

From one page the operator can:

- see every listener's status, skills and published health;
- chat with any listener directly;
- chat with **Sentinel**, a Claude orchestrator that decides which listeners to ask and combines their answers;
- approve or reject every risky action a listener or the orchestrator wants to take;
- follow every agent session: its goal, open work, log and commit messages, and answer its questions or ask it one;
- browse the coordination board, the audit runs and reports, every artifact the listeners publish, and the audit log
  of operator actions.

Where to read next:

- [ARCHITECTURE.md](ARCHITECTURE.md): how the parts fit together and the rules each one keeps.
- [LISTENERS.md](LISTENERS.md): the contract a listener implements to join Sentinel.
- [TESTING.md](TESTING.md): how to run each test tier.
- [DESIGN.md](DESIGN.md): the UI's visual rules.

## Architecture

```
Operator (browser, Blazor Server circuit)
  ├── Dashboard / listener pages ── IListenerDirectory ◄── ListenerRefreshService ── GET /.well-known/agent-card.json ──► listeners
  │                              └─ IFeedReader (Redis) ◄── FeedRefreshService ──────── GET /sentinel/v1/{status,artifacts,board} ──► listeners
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
| Persistence | Redis (conversations, transcripts, runs, approvals, cached feeds, audit stream), PostgreSQL (agent sessions) |
| Auth | OpenID Connect (operators), OAuth 2.0 client credentials (listeners, machines) |
| UI | Stock Bootstrap 5.3.8, no authored CSS |
| Observability | OpenTelemetry to Grafana Alloy (OTLP), Serilog to Elasticsearch |
| Hosting | Azure App Service (Windows, .NET 11, F1 plan, `win-x86`) |

## Prerequisites

| Tool | Notes |
|---|---|
| [.NET 11 SDK](https://dotnet.microsoft.com/download) | `global.json` pins `11.0.100` and rolls forward to the latest feature band |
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
| `MachineClients` | App Service | the client ids allowed to use `/api/agent-sessions`, as a list |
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
It makes a pass over `SyncOptions:RecordsFolder` every `SyncOptions:IntervalSeconds`, and at once when Sentinel tells it
something changed. It asks for changes only then, or while it has no activity stream:

| File in the folder | Written by | Holds |
|---|---|---|
| `<session id>.json` | the agent's own tools | the session, in the shape `PUT /api/agent-sessions/{id}` takes |
| `operator/<session id>.json` | the service | `answered`, the questions the operator answered, `asked`, what the operator asked, and `committed`, the commit messages whose commit reached origin |
| `restore/<session id>.json` | the agent's own tools | nothing: it asks for that session's record from Sentinel, and the service deletes it when done |
| `sync/state.json`, `sync/status.json` | the service | what was sent and refused; when it last ran, why it failed, if it did, and whether it is listening |

A record that was uploaded and then deleted is restored from Sentinel, and a machine whose folder is gone gets all of its
sessions back.

A commit message that is ready and names its `checkout` in `detail` is marked landed once a commit with that message is on
a branch of `origin`, as that checkout knows it; the service never fetches. `GitOptions:Path` names the Git to ask.

Each row in `answered` and `asked` carries a `signature`: `signed` is the exact text Sentinel signed, a JSON object with
`kind`, `sessionId`, `id`, `text`, `at` and `about`, and `value` is its RSA-PSS signature over SHA-256 with a 32-byte salt, in base64.
Any program on the machine can write these files, so a tool that acts on an answer checks the signature and reads the
answer from `signed`. For an answer, `about` holds the `question`, `context`, `recommendation` and `options` it was given to,
so an answer cannot be moved to another question; for a message it is null.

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

## Project Structure

```
Sentinel/                     # the portal: listeners, feeds, dispatch, approvals, orchestrator, Blazor UI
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
2. Runs the unit tests with coverage.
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
