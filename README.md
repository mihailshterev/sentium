<div align="center">

<img src="docs/assets/sentium-mark.svg" width="120" alt="Sentium mark" />

# Sentium

**A private, self-hosted AI home for you and your household - assistants that know your notes, your things and your year, running entirely on local models.**

</div>

Sentium is a personal AI hub you run **on your own hardware**. It gathers a household's knowledge and everyday life in one place - documents and your Obsidian vault, a shared home inventory, each person's year timeline, a notification inbox, a desktop companion - and puts assistants on top that can search it, plan with you and act through tools, by text or by voice. Everything, from chat and embeddings (**llama.cpp**) to speech and file storage, runs locally: no data leaves your network.

Underneath is a full agent platform: custom agents, multi-agent workflows, scheduled jobs, MCP tools, sandboxed code execution and evaluations. Because those agents live next to your private data, every action they take is **mediated by a security control plane**: a Policy Decision Point (Sentinel) authorizes each tool call, risky tools wait for your approval, and all code runs in a hardened, network-disabled Docker sandbox.

It is built on **.NET 10** as a modular monolith orchestrated by **Aspire**, with a **React** portal and a **Tauri** desktop app (Satelles).

---

## Table of contents

- [Key features](#key-features)
- [Architecture](#architecture)
- [Technology stack](#technology-stack)
- [Getting started](#getting-started)
- [Running the tests](#running-the-tests)
- [Security model](#security-model)
- [Repository layout](#repository-layout)

---

## Key features

| Capability                               | Description                                                                                                                                                                                                                                                                                                          |
| ---------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Conversational assistant**             | A streaming (SSE) chat assistant with tool use, live "thinking" traces, and human-in-the-loop approval for high-risk tool calls.                                                                                                                                                                                     |
| **Custom agents**                        | Define your own agents (name, persona/instructions, model) and manage them through the portal.                                                                                                                                                                                                                       |
| **Multi-agent orchestration**            | An Orchestrator agent decomposes a goal, assembles a squad of specialist agents, runs them sequentially, then a Validator agent reviews and triggers self-correcting re-runs.                                                                                                                                        |
| **Visual workflow builder**              | Compose reusable, ordered multi-agent workflows; run them on demand and replay every run from a persisted log.                                                                                                                                                                                                       |
| **Retrieval-Augmented Generation (RAG)** | Document ingestion (chunk → embed → store in PostgreSQL/pgvector) across three vector collections: knowledge base, agent learnings, and user memories (the Codex module).                                                                                                                                            |
| **Self-improvement loop**                | Agents capture reusable learnings that are automatically, semantically recalled and injected into future runs.                                                                                                                                                                                                       |
| **Evaluations (Probatio)**               | Write versioned test suites for your agents, run them with stubbed tools, score the answers with checks and an LLM judge, and benchmark one agent across several models.                                                                                                                                             |
| **Isolated code execution**              | Agents can run Python / Node.js in a heavily hardened, network-disabled Docker sandbox; output artifacts are harvested to blob storage.                                                                                                                                                                              |
| **MCP servers**                          | Agents can use tools from Model Context Protocol servers on your local network - Streamable HTTP servers, or stdio servers the Sandbox runs in hardened containers. A Sovereign approves each tool (changed tools need re-approval), and tools are opt-in per agent. See [docs/mcp-servers.md](docs/mcp-servers.md). |
| **Skills**                               | Built-in skills plus user-defined and uploaded-Markdown skills, unlocked on demand via a `load_skill` mechanism.                                                                                                                                                                                                     |
| **Autonomous scheduling**                | Agents (or users) can schedule recurring background jobs (Quartz cron) that execute code through the sandbox.                                                                                                                                                                                                        |
| **Workspaces & files**                   | Upload files into workspaces; they are asynchronously vectorized and made available to agents as context.                                                                                                                                                                                                            |
| **Household inventory (Locus)**          | A shared location tree (Home → Garage → Shelf) and asset catalogue with search, tags and photo/manual/receipt attachments; items shared with assistants are synced to the knowledge base and answerable through read-only tools ("where is the drill?").                                                             |
| **Year timeline (Tempus)**               | A private year planner drawn as a glowing path through twelve month nodes: expand a month into a calendar, drag tasks between days or pin them to the month, and let agents read the workload, suggest tasks and moves (which you accept or reject) and leave progress notes.                                        |
| **Obsidian vault (Memoria)**             | Point the Satelles desktop app at your Obsidian vault and it syncs one way into Sentium: chat with your notes, browse backlinks and an interactive link graph, and let agents search, read and suggest links between notes.                                                                                          |
| **Offline library (Orbis)**              | Kiwix ZIM archives (Wikipedia, Stack Exchange, Gutenberg, …) and Protomaps world maps on your own disk: search by keyword and meaning, read in the portal, and let agents look things up and find places, all without internet. Books download from the Kiwix catalog with verified checksums; updates are checked and started by hand. |
| **Notifications (Nuntius)**              | A personal inbox behind a bell in the sidebar: incidents (for Sovereigns), timeline suggestions and finished workflow runs arrive live, and repeats of the same alert fold into one entry instead of flooding it.                                                                                                    |
| **Security control plane (Sentinel)**    | Every tool call passes a Policy Decision Point that performs rate-limiting and an LLM-based semantic-intent / prompt-injection check, with a fail-closed posture and full forensic audit.                                                                                                                            |
| **Health monitoring (Vigil)**            | Continuous probing of every module, the sandbox and the infrastructure, incident tracking, a live status stream, and inference metrics (per-model throughput and load, token usage per caller, model loads) kept for 30 days.                                                                                        |
| **Knowledge map**                        | An interactive, animated visualization of the vector store and semantic search traversal.                                                                                                                                                                                                                            |
| **Centralized configuration (Registry)** | Per-user and global runtime settings with a two-tier cache and in-process invalidation.                                                                                                                                                                                                                              |
| **Identity & access**                    | ASP.NET Core Identity with cookie-based session authentication, a two-tier role model (Member / Sovereign), and per-user data isolation.                                                                                                                                                                             |
| **Guided setup**                         | A one-file installer opens a local setup wizard that configures and starts the whole stack; the first visit claims the installation and walks each person through a resumable welcome (profile, household, AI readiness, devices).                                                                                   |

---

## Architecture

Sentium runs as two .NET processes. **Sentium.Web** is a modular monolith: it hosts every module in one process and serves the portal's API and login session. **Sentium.Sandbox** is a small, separate service that runs agent-written code in throwaway Docker containers. It stays out of the web process on purpose, because it owns the Docker socket. For local development, .NET Aspire starts both, the React portal, and the backing infrastructure.

```mermaid
flowchart TB
    Portal["sentium-portal<br/>(React + Vite)"]

    Portal -->|HttpOnly session cookie| Web

    subgraph Web["Sentium.Web (modular monolith)"]
        Identity["Identity<br/>(users · roles · session)"]
        Praxis["Praxis<br/>(agents · orchestration · workflows)"]
        Mcp["Mcp<br/>(MCP servers · approved tools)"]
        Scheduling["Scheduling<br/>(Quartz · recurring jobs)"]
        Codex["Codex<br/>(RAG · knowledge base)"]
        Locus["Locus<br/>(household inventory)"]
        Tempus["Tempus<br/>(year timeline)"]
        Memoria["Memoria<br/>(Obsidian vault)"]
        Orbis["Orbis<br/>(offline library · maps)"]
        Probatio["Probatio<br/>(evaluations · benchmarks)"]
        Nuntius["Nuntius<br/>(notifications · inbox)"]
        Sentinel["Sentinel<br/>(Policy Decision Point)"]
        Registry["Registry<br/>(settings)"]
        Vigil["Vigil<br/>(health)"]
    end

    Praxis -->|Contracts| Codex & Sentinel & Registry & Locus & Tempus & Nuntius & Memoria & Orbis
    Mcp -->|Contracts| Praxis & Registry
    Scheduling -->|Contracts| Praxis
    Locus -->|Contracts| Codex
    Tempus -->|Contracts| Nuntius
    Memoria -->|Contracts| Codex & Identity
    Orbis -->|Contracts| Codex & Registry & Nuntius & Aurora
    Probatio -->|Contracts| Praxis & Registry
    Nuntius -->|Contracts| Identity
    Sentinel -->|Contracts| Registry
    Vigil -->|Contracts| Registry & Nuntius & Orbis

    Praxis -->|X-Internal-Token| Sandbox["Sentium.Sandbox<br/>(hardened Docker exec)"]

    subgraph Infrastructure
        PG[("PostgreSQL + pgvector<br/>one schema per module")]
        LLM[("llama-server<br/>chat router + embeddings")]
        Blobs[("SeaweedFS<br/>object storage (S3)")]
    end

    Web --> PG & LLM & Blobs
    Sandbox --> Blobs
```

> **Detailed diagrams.** Per-feature sequence diagrams, component diagrams of the modules and their infrastructure, and the domain class and ER diagrams live in [docs/diagrams/](docs/diagrams/).

### Modules

| Module         | Responsibility                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| -------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Identity**   | ASP.NET Core Identity: users, roles, profile and registration, plus the cookie session endpoints the portal uses (`/api/identity/account/login`, `/session`, `/logout`). The browser only ever holds an HttpOnly cookie.                                                                                                                                                                                                                                   |
| **Praxis**     | The core engine: agents, the streaming assistant, conversations, multi-agent orchestration, workflows, learnings, skills, tools, workspaces, and the sandbox execution history. MCP and the scheduler plug into it through `Praxis.Contracts`.                                                                                                                                                                                                             |
| **Probatio**   | Evaluations (`probatio` schema): versioned Eval Suites of test cases, Evaluations that run an agent against a frozen copy of a suite with stubbed tools and grade each case (checks plus an LLM Judge), and Benchmarks that run one agent on several models over the same suite. It builds evaluation agents through `Praxis.Contracts`.                                                                                                                   |
| **Mcp**        | Model Context Protocol integration (`mcp` schema): the registry of MCP servers, the hash-pinned approved tool catalogue and the client for HTTP and Sandbox-hosted stdio servers. It offers its tools to Praxis through `IAgentToolSource`; agents only get tools their tool list names. See [docs/mcp-servers.md](docs/mcp-servers.md).                                                                                                                   |
| **Scheduling** | Agent-scheduled recurring jobs: a persistent Quartz scheduler (tables in the `praxis` schema), the approval-gated `schedule_recurring_task` tool and the scheduler endpoints. Jobs run code through the sandbox.                                                                                                                                                                                                                                           |
| **Codex**      | The knowledge base: embeddings, the pgvector store (`codex` schema), document ingestion and the knowledge map. Other modules push their content (learnings, memories, workspace files) through it.                                                                                                                                                                                                                                                         |
| **Locus**      | The household inventory (`locus` schema): a location tree, assets with tags and search, and attachments in blob storage. Shared by every household member; items marked as shared are synced to the knowledge base through a durable outbox and exposed to agents read-only (`find_assets`, `get_asset`, `list_location_contents`).                                                                                                                        |
| **Tempus**     | Each user's private year timeline (`tempus` schema): tasks on days or pinned to months (priority, due date, tags, assigned agent), notes, and the changes agents propose. Agents use it through `ITimelineAgentAccess` (`get_timeline_overview`, `list_timeline_tasks`, `get_timeline_task`, `propose_timeline_task`, `propose_task_reschedule`, `add_timeline_note`): they read and annotate, but every new task or move waits for the user to accept it. |
| **Memoria**    | Each user's Obsidian vault (`memoria` schema), synced one way from the Satelles desktop app (file watcher plus periodic manifest reconcile): notes, frontmatter and tags, and a wikilink graph resolved by Obsidian's rules. Notes are chunked by heading into a private Codex collection; agents read them through `IVaultAgentAccess` (`vault_*` tools), and Sentium never writes to the vault.                                                          |
| **Nuntius**    | Notifications and each user's private Inbox (`nuntius` schema). Other modules publish through `INotifier` to a user, every Sovereign or the whole household; each Notification lands in the recipient's Inbox and is pushed live to their open portal sessions over SSE. A repeated alert with the same dedupe key updates the unread entry; entries are swept after 90 days.                                                                              |
| **Sentinel**   | The Policy Decision Point (PDP). Every agent tool call and sandbox execution is authorized through a defence-in-depth policy stack, with forensic auditing and a fail-closed default.                                                                                                                                                                                                                                                                      |
| **Registry**   | Centralized, key-based runtime settings with per-user and global scopes, two-tier caching and in-process invalidation.                                                                                                                                                                                                                                                                                                                                     |
| **Vigil**      | Probes every module, the sandbox and each infrastructure dependency, raises and resolves incidents, and streams live health over SSE. It also samples llama-server's `/metrics` and the in-process GenAI metrics into per-minute inference history (`vigil` schema, 30-day retention) for the Sovereign-only Inference panel, and opens an incident when requests keep queueing or a model fails to load.                                                  |

**Sentium.Sandbox** is stateless: it has no database and no user-facing API. It accepts only `POST /execute` from Sentium.Web, asks Sentinel to authorize each run, executes the code in a hardened container and uploads any output artifacts to blob storage. Praxis records every run, including denied ones, and serves the history at `/api/sandbox/*`.

### Module layout

Every module is one class library under `src/modules/Sentium.<Module>`:

```
Contracts/                    → the only surface other modules may use (interfaces + DTOs)
Features/<Feature>/           → everything for one feature: controller, DTOs, validators, services, repositories, workers
Common/                       → helpers shared by several features of the module
Entities/                     → EF entities (one DbContext per module, so they stay module-level)
Data/                         → <Module>DbContext + migrations (the module's own schema)
<Module>ModuleExtensions.cs   → DI registration, migrations on startup, endpoint mapping
<Module>Routes.cs             → the module's route prefix (api/<module>)
```

Modules reference each other only through `Contracts`; a unit test (`ModuleBoundaryTests`) fails the build if one module uses another module's internals, and `ModuleLayeringTests` keeps the layers inside a module honest (entities do not depend on features, controllers do not touch a `DbContext`, nothing depends on a controller).

### Cross-cutting patterns

- **Authentication** - ASP.NET Core Identity issues an HttpOnly session cookie. There are no tokens in the browser and no token hops between modules.
- **Module boundaries** - modules call each other in-process through their `Contracts` interfaces. Facades over a module's database open their own DI scope per call, so concurrent callers never share a `DbContext`.
- **Internal service calls** - Sentium.Web calls two sidecars across a process boundary: the Sandbox and the Backup service. Calls go one way only and carry a pre-shared `X-Internal-Token` header (the `SystemCaller` policy); Sentium.Web itself accepts no internal-token calls. Sentinel authorizes every sandbox run inside Sentium.Web before the call.
- **Per-user data isolation** - user-scoped tables carry a `UserId` and EF Core global query filters scope every query automatically; the `Sovereign` role and background tasks bypass the filter through an explicit accessor.
- **In-process background work** - no message broker. Workflow runs and file ingestion go through in-memory queues (`Channel<T>`) drained by hosted services; agent token streams fan out through an in-memory relay with replay for SSE reconnects. Sentium.Web is designed to run as a single instance.
- **Caching** via an in-process HybridCache (one process, so no distributed cache). Modules read settings through Registry's cache instead of keeping their own copies, so a settings change only has to evict that one entry; per-user cached lists are invalidated for every user at once, so a change made by a Sovereign or a background worker never leaves a stale view behind.
- **Resilience** - a global Polly pipeline (retry + timeout + circuit-breaker) is applied to all HttpClients.

---

## Technology stack

**Backend**

- .NET 10 / C# · ASP.NET Core
- .NET Aspire (orchestration & service discovery)
- `Microsoft.Extensions.AI` + `Microsoft.Agents.AI` (agent framework) over the **OpenAI-compatible API** of llama.cpp's `llama-server`
- Entity Framework Core (PostgreSQL via Npgsql) · pgvector (vector store)
- ASP.NET Core Identity (cookie authentication)
- HybridCache (in-process) · Quartz.NET (scheduling)
- Docker.DotNet.Enhanced (sandbox; the maintained fork Testcontainers also uses)
- FluentValidation · Polly · `Microsoft.Extensions.Logging` → OpenTelemetry
- NuGet: every version in `Directory.Packages.props` (with transitive pinning), lock files restored in locked mode, nuget.org as the only mapped source (`nuget.config`), and NuGet audit failing the build on any advisory

**Models (default, all local via llama.cpp)**

- Chat / reasoning: **Gemma 4 E4B** (`gemma-4-e4b`, Q4_0 GGUF), served by `llama-server` in router mode. More models are declared in [`infra/llm/models.ini`](infra/llm/models.ini).
- Embeddings: **EmbeddingGemma 2** (`embeddinggemma-2`, Q8_0, 768-dimensional) on a dedicated `llama-server`.
- Model files are pinned by Hugging Face revision and SHA-256 in [`infra/llm/models.lock`](infra/llm/models.lock) and verified on download.

**Frontend**

- React 19 + TypeScript + Vite (`sentium-portal`)
- TanStack Query v5 (server state) · in-house stores on `useSyncExternalStore` (client/streaming state)
- CSS modules · pnpm workspace (one root lockfile and version catalog in `pnpm-workspace.yaml`)
- Few runtime dependencies by design: markdown rendering, motion, the semantic-map canvas renderer, pan/zoom, form validation glue and fonts are in-house or vendored

**Testing**

- xUnit v3 (built-in assertions, Microsoft Testing Platform) · NSubstitute · Testcontainers · `Aspire.Hosting.Testing` (backend)
- Vitest (frontend) · Playwright (E2E)

---

## Getting started

> **Full installation guide:** [docs/installation.md](docs/installation.md) covers every way to
> run Sentium - the **installer** (self-hosted, one file), **.NET Aspire** (recommended for
> development), **Docker Compose** by hand, and **front-end only** - with prerequisites,
> configuration reference, GPU acceleration, platform notes, and troubleshooting. The quick paths
> below get you started.

### Install on your own machine (one file)

All you need is **Docker** (Docker Desktop on Windows/macOS, Docker Engine 24+ with Compose v2 on Linux). Run the installer:

```bash
# Linux, macOS, Git Bash
curl -fsSL https://raw.githubusercontent.com/mihailshterev/sentium/main/install.sh | bash
```

```powershell
# Windows PowerShell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/mihailshterev/sentium/main/install.ps1)))
```

From a checkout, run `bash install.sh` or `.\install.ps1`. The installer downloads the source and opens a **setup wizard** on `http://127.0.0.1:8099` that:

1. checks the machine (Docker, memory, disk, an NVIDIA GPU, busy ports);
2. asks for the host name and ports, the chat model and GPU, voice, sandbox tool servers and backups;
3. writes `.env` with generated secrets (existing ones are always kept) and builds and starts the stack, showing each container, the model download and the log;
4. confirms the portal answers over HTTPS and hands you the installation's root certificate to trust on each device.

Then open the portal and **claim the installation**: the first account becomes the **Sovereign** and is guided through a short welcome (profile, household, AI readiness, devices). Members who join later get their own shorter welcome; anyone can replay it from their profile. Run the installer again at any time to change the configuration.

The wizard runs in its own short-lived container without access to Docker; the installer stops it when you finish. See [Quick install](docs/installation.md#quick-install) for details, and [LAN access](docs/installation.md#lan-access-https-on-every-device) for reaching it from other devices.

### Develop with Aspire

#### Prerequisites

- **.NET 10 SDK**
- **pnpm** (12.x) - one workspace at the repo root (`pnpm-workspace.yaml` holds every JS dependency version, the supply-chain settings and the single lockfile)
- **Docker** - required for the code-execution sandbox, Testcontainers, and the Aspire-managed infrastructure containers
- An NVIDIA GPU is recommended for usable local-LLM latency (the AppHost runs the CUDA build of llama-server by default; set `Llm:UseGpu=false` for CPU), but not strictly required

#### Run the whole system

The Aspire AppHost is the single entry point. It starts Sentium.Web, the Sandbox, the portal, and every infrastructure dependency (PostgreSQL with pgvector, the llama.cpp inference servers, SeaweedFS object storage), and downloads and checksum-verifies the default models on first run.

```bash
dotnet run --project src/aspire/Sentium.AppHost/Sentium.AppHost.csproj
```

Then open the **Aspire dashboard** (the URL is printed on startup) to see every resource, its logs, and its endpoints. The **portal** is at `http://localhost:5173`. On a fresh installation it opens **Claim this installation**: that first account becomes the **Sovereign** and goes through the welcome flow. After that, registration is closed until a Sovereign opens it under **Settings → Access**.

> First start takes a while: Docker images and about 5 GB of model files are downloaded. Subsequent starts reuse the persisted data volumes (the models volume `sentium-llm-models` is shared with Docker Compose).

### Run with Docker Compose by hand

The installer above does this for you. To do it by hand: a complete [`docker-compose.yml`](docker-compose.yml) builds the Sentium.Web, Sandbox and portal images and starts all infrastructure, with no .NET SDK on the host. It wires them together with the same connection strings and service-discovery keys that Aspire injects.

**Prerequisites:** Docker with the Compose plugin.

```bash
# 1. Configure secrets and the LAN hostname (SENTIUM_HOSTNAME, default sentium.home.arpa)
cp .env.example .env            # then edit the secrets in .env

# 2. Build and start everything
docker compose up --build

# 3. Export the installation's root certificate and trust it on each device
docker compose cp caddy:/data/caddy/pki/authorities/local/root.crt ./sentium-root-ca.crt
```

Point the hostname at the host (a DNS entry on your router, or a hosts-file line), trust `sentium-root-ca.crt` on each device, then open:

- **Portal and API** - `https://sentium.home.arpa`

The [installation guide](docs/installation.md#lan-access-https-on-every-device) walks through DNS and trusting the certificate on Windows, Android and Linux.

Sentium.Web applies every module's EF Core migrations automatically on first start, and a one-shot `models-init` container downloads the model files pinned in `infra/llm/models.lock` into the shared `sentium-llm-models` volume, verifying each SHA-256.

**Notes & caveats**

- **HTTPS on the LAN.** A `caddy` service terminates TLS with a certificate from a certificate authority created for this installation (its private key never leaves the `caddy-data` volume) and renews it automatically. Sentium.Web sits behind it on plain HTTP and publishes no port. HTTPS is what lets browsers install the portal as an app and use the microphone on a non-`localhost` address, and the session cookie stays `Secure`. The portal is served from the same origin as the API, so no CORS is involved.
- **No third-party requests.** The portal bundles its fonts and is served with a Content-Security-Policy that allows only its own origin, so it works with the host offline.
- **Away from home.** Sentium is not meant to face the internet. For remote access, use a VPN into your home network (WireGuard or Tailscale, for example).
- **Code sandbox.** The Sandbox mounts the host Docker socket and a job directory that must share an identical path on host and container (`SANDBOX_JOBS_DIR`). This works on Linux/macOS and the WSL2 backend; Windows users should point it at a path inside WSL2.
- **GPU.** Local inference is slow on CPU. Add the GPU override (requires the NVIDIA Container Toolkit): `docker compose -f docker-compose.yml -f docker-compose.gpu.yml up --build`. To keep overlays on for every later `docker compose` command, list them in `COMPOSE_FILE` in `.env` (see `.env.example`); the installer writes it for you. `docker-compose.no-speech.yml` leaves out the optional speech containers.
- **Windows firewall.** If other devices time out while the portal works on the host, Windows may have created inbound **block** rules for Docker Desktop's `com.docker.backend` when its "Allow access?" prompt was dismissed. A block rule overrides any allow rule; disable it and allow TCP 80/443 on Private networks.

> The Aspire AppHost remains the recommended path for day-to-day development (richer dashboard, hot reload, `localhost` with the .NET dev certificate). Docker Compose targets self-hosted deployment.

### Front-end only (against a running Sentium.Web)

```bash
pnpm install      # once, at the repo root (installs the portal and e2e)
cd src/clients/sentium-portal
pnpm dev          # Vite dev server on :5173 (proxies /api to Sentium.Web)
pnpm lint
pnpm build        # outputs into src/hosts/Sentium.Web/wwwroot
```

### Database migrations

All modules share one PostgreSQL database (`sentiumdb`); each module owns one schema with its own migrations history. To add a migration to a module:

```bash
dotnet ef migrations add <Name> \
  --project src/modules/Sentium.<Module> \
  --startup-project src/hosts/Sentium.Web \
  --context <Module>DbContext \
  --output-dir Data/Migrations
```

---

## Running the tests

**Backend (xUnit v3 on Microsoft Testing Platform, opted in by `global.json`)**

```bash
dotnet test                                                            # everything
dotnet test --project tests/Sentium.Tests.Unit                         # unit
dotnet test --project tests/Sentium.Tests.Integration                  # integration (needs Docker: PostgreSQL Testcontainer)
dotnet test --project tests/Sentium.Tests.Unit --explicit only         # real-Docker sandbox tests (needs Docker)
dotnet test --project tests/Sentium.Tests.Unit --filter-class "*.MigrationSnapshotTests"   # one test class
```

**Frontend (Vitest)**

```bash
cd src/clients/sentium-portal
pnpm test:run
pnpm test:coverage
```

**End-to-end (Playwright)** - independent of Aspire. Playwright starts PostgreSQL and SeaweedFS from `e2e/compose.e2e.yaml` (tmpfs, ports offset from the dev stack), builds the portal into `Sentium.Web/wwwroot`, and runs Sentium.Web in the `Testing` environment on `http://localhost:5180` - one origin, exactly like production. Each boot drops and re-seeds `sentiumdb_e2e`. The inference servers are replaced by a deterministic stub (`e2e/support/llm-stub.ts`) that declares no models. Needs Docker, .NET and pnpm:

```bash
pnpm install                                   # once, at the repo root
cd e2e
pnpm exec playwright install                   # once
pnpm test                 # all browsers, headless
pnpm test:chromium        # one browser
pnpm test:ui              # visual mode (reuses an already running app)
pnpm infra:down           # remove the e2e containers
```

Set `PLAYWRIGHT_BASE_URL` to run the suite against an already running Testing stack instead (nothing is started then).

**Load (k6)**: smoke, load, stress, spike, soak and breakpoint profiles against a resource-limited Sentium.Web container, with an LLM stub, SLO thresholds and baseline comparison. It needs Docker and bash. CI runs it on demand (the Sentium.Load workflow). See [load/README.md](load/README.md).

```bash
load/run.sh smoke         # 1 min sanity check
load/run.sh load          # expected peak, 27 min
```

---

## Deployment & trust model

Sentium is designed to be **self-hosted** - typically by a single operator on a single host (or a single private network), with all AI inference running locally via llama.cpp's `llama-server`. This deployment model is what justifies several of the security choices below, so it is worth making the trust boundary explicit:

- **Sentium.Web is the only public surface.** The browser talks exclusively to it over an `HttpOnly` session cookie. The Sandbox and the infrastructure run on the internal/orchestrated network and are not intended to be exposed to the public internet.
- **Inside that boundary, Sentium.Web authenticates to the Sandbox and the Backup service with a pre-shared internal token** (`X-Internal-Token`, the `SystemCaller` policy). For a single-operator, single-host deployment this is a right-sized, low-friction choice: it avoids forcing operators to provision certificates, a PKI, or a service mesh. Under Compose the token is **defense-in-depth on top of** network isolation, not the sole control: each sidecar sits on its own internal Docker network (`sentium-sandbox`, `sentium-backup`) that only Sentium.Web and the data stores it needs share, so no other container can reach it.
- **The internal token is generated per-installation as a secret** (managed as an Aspire secret parameter) - it is not a shipped default. Operators should treat it like any other deployment secret and rotate it if it is ever exposed.
- **Out of scope for the default posture:** multi-tenant hosting on a shared/hostile network, where transport-level mutual identity (mTLS) or per-service credentials between Sentium.Web and its sidecars would be the appropriate next step.

---

## Security model

Security is a first-class concern, enforced at several layers:

1. **Authentication** - ASP.NET Core Identity in the Identity module. The browser only receives a `Secure`, `HttpOnly` session cookie and never holds a token. Sign-in and registration are rate limited per client address. Self-registration is closed by default: the first account of an installation becomes the Sovereign, and later accounts can only register while a Sovereign keeps **Settings → Access** open.
2. **Authorization** - a two-tier role model (`Member`, `Sovereign`). Privileged operations (user/role management, loading/unloading models, global settings, audit log) require `Sovereign`.
3. **Data isolation** - every user-scoped entity, including the sandbox execution history and its artifacts, is filtered by `UserId` through EF Core global query filters; cache keys and vector searches are user-scoped, and workflow runs act as the user who started them. Deleting an account deletes its data in every module and unschedules its jobs.
4. **Policy Decision Point (Sentinel)** - every agent tool call is authorized before execution. The policy stack performs sliding-window rate limiting and an **LLM-based semantic-intent check** that compares the attempted action against the user's original prompt to catch prompt injection and agent hallucination. The engine is **fail-closed**: any error denies the action, and every decision is written to a forensic audit log that records the acting user and stores outbound payloads only as a length and hash. Rate limits apply per user and agent.
5. **Human-in-the-loop** - high-risk tools (e.g. code execution) pause the stream and require explicit user approval before running.
6. **Sandbox isolation** - code runs in Docker containers with networking disabled, a read-only root filesystem, all Linux capabilities dropped, `no-new-privileges`, a non-root user, a seccomp profile, `noexec` tmpfs, and hard CPU / memory / PID / file-descriptor limits, plus an execution timeout.
7. **Internal API hardening** - the cross-process endpoints (the Sandbox's `execute` and MCP host, and the Backup service) require a pre-shared internal token and are never exposed to the browser.
8. **Response hardening** - every response carries `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` and a `Permissions-Policy`; Caddy adds HSTS; the portal's files carry a strict own-origin Content-Security-Policy.

---

## Repository layout

```
src/
  aspire/Sentium.AppHost/          # Aspire orchestration - the single entry point
  hosts/
    Sentium.Web/                   # the modular monolith host (API, session, portal static files)
    Sentium.Sandbox/               # isolated, stateless code-execution service
    Sentium.Backup/                # nightly backups and restore (Compose sidecar)
    Sentium.Setup/                 # the installer's setup wizard (short-lived, install time only)
    Sentium.E2ESeed/               # baseline data for the Playwright suite (Testing environment only)
  modules/
    Sentium.Aurora/                # each user's Daily Brief on Home
    Sentium.Codex/                 # RAG and the knowledge base
    Sentium.Identity/              # users, roles, session cookie
    Sentium.Locus/                 # household inventory (locations, assets, attachments)
    Sentium.Mcp/                   # MCP server registry and approved tool catalogue
    Sentium.Memoria/               # Obsidian vault sync, notes and wikilink graph
    Sentium.Nuntius/               # notifications and each user's inbox
    Sentium.Orbis/                 # offline library (Kiwix archives) and maps
    Sentium.Praxis/                # core engine (agents, orchestration, workflows)
    Sentium.Probatio/              # eval suites, evaluations and benchmarks
    Sentium.Registry/              # centralized configuration
    Sentium.Scheduling/            # Quartz scheduler and agent-scheduled jobs
    Sentium.Sentinel/              # Policy Decision Point
    Sentium.Tempus/                # year timeline (tasks, notes, agent proposals)
    Sentium.Vigil/                 # health monitoring
  clients/
    sentium-portal/                # React app (login, welcome flow) and the setup wizard's UI (src/setup)
    sentium-satelles/              # Satelles desktop app (Tauri 2 + Rust)
  shared/                          # Sentium.Core (constants, results), infrastructure, service defaults
tests/
  Sentium.Tests.Unit/
  Sentium.Tests.Integration/
  Sentium.Tests.AppHost/
e2e/                               # Playwright end-to-end suite
docs/                              # installation guide, architecture docs & diagrams
infra/                             # Caddy, llama.cpp models, Postgres init, backup and setup-wizard Compose files
install.sh, install.ps1            # the one-file installers
docker-compose*.yml                # the Compose stack and its GPU / no-speech overlays
```

---

<sub>Sentium - All AI inference runs locally; no external AI provider is required.</sub>
