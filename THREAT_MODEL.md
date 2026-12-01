# Sentium - Threat Model

> Security threat model for the Sentium self-hosted AI agent platform. Uses the
> [STRIDE](https://en.wikipedia.org/wiki/STRIDE_model) methodology over the system's trust
> boundaries. This document records the threats considered, the mitigations actually built into
> the system, and the residual risks accepted under the project's deployment model.
>
> Companion document: [docs/final-state-overview.md](docs/final-state-overview.md) (architecture
> as built).

---

## 1. Scope & Deployment Model

Sentium is a **self-hosted, privacy-first AI agent platform** intended to run **entirely within a
single trusted host or private network**, operated by one administrator (`Sovereign`). All AI
inference is local (llama.cpp's `llama-server`); there is no external cloud dependency.

Sentium runs as two .NET processes:

- **Sentium.Web** - a modular monolith hosting every module (Identity, Registry, Sentinel, Codex,
  Nuntius, Locus, Tempus, Memoria, Orbis, Praxis, Mcp, Scheduling, Vigil) in one process. It is the **only publicly reachable entry point**: it serves the
  built portal, the `/api/{module}` API and the session endpoints from one HTTPS origin. During
  development the Vite dev server proxies `/api` to it, so the browser still sees a single origin.
  Under Compose a Caddy reverse proxy terminates TLS for the LAN hostname with a per-installation
  certificate authority and forwards to Sentium.Web over plain HTTP on the internal network; Sentium.Web
  publishes no port of its own.
- **Sentium.Sandbox** - a small, stateless process that runs agent-written code in throwaway
  Docker containers. It is kept out of Sentium.Web on purpose because it owns the Docker socket.
  It is reachable only on the internal network.

The infrastructure (PostgreSQL with pgvector, the llama-server inference servers, SeaweedFS object storage) lives on the same
**trusted internal network** and is not meant to be exposed to untrusted clients.

Optionally, a Sovereign can register **MCP (Model Context Protocol) servers** whose tools agents may use. Sentium only
connects to them on the **local network**: Streamable HTTP servers at loopback/private addresses, or stdio servers the
Sandbox runs in hardened containers. No MCP traffic is meant to leave the network (see §4.1 and §5).

This deployment model is central to the threat model:

- Sentium.Web runs as a **single instance**. In-memory queues, the stream relay and settings cache
  eviction all assume one process.
- The trust model assumes **no untrusted tenant** sharing the internal network. Multi-tenant
  hostile-network deployment is explicitly out of scope (see §8 Residual Risks).

### Primary assets

| Asset                                                                   | Why it matters                                                             |
| ----------------------------------------------------------------------- | -------------------------------------------------------------------------- |
| User credentials & the session cookie (`Sentium.Auth`)                  | Account takeover                                                           |
| ASP.NET Core Data Protection key ring                                   | Signs and encrypts the session cookie; whoever holds it can forge sessions |
| Per-user data (conversations, RAG memories, knowledge base, workspaces) | Privacy - the platform's core promise                                      |
| `X-Internal-Token` pre-shared key                                       | Reaches the Sandbox's `/execute` and the Backup service's API              |
| PostgreSQL credentials                                                  | One login reads and writes every module's schema                           |
| Sentinel audit log                                                      | Accountability / forensic integrity                                        |
| The host running the Sandbox                                            | Container escape or Docker-socket abuse → full host compromise             |
| Runtime configuration (Registry)                                        | Disabling governance (autonomy level, policy toggles)                      |
| MCP server credentials (HTTP headers / container environment)           | Access to whatever those servers front (smart home, files, services)       |
| LLM models & inference                                                  | Resource exhaustion; manipulated outputs                                   |

### Actors

- **Anonymous / external attacker** - reaches only Sentium.Web's public surface: the portal's
  static files, login and registration, and the `/health` and `/alive` endpoints (Caddy answers
  those with 404). Registration is **closed** except for the very first account of an installation,
  which becomes the Sovereign, and while a Sovereign opens it (**Settings → Access**); sign-in and
  registration are rate limited per client address.
- **Authenticated `Member`** - standard user; their actions are user-scoped and policy-governed.
- **`Sovereign`** - administrator; trusted, can read audit, change global config, bypass data
  filters. The first account of an installation becomes the Sovereign; after that the role can only
  be granted by an existing Sovereign.
- **The AI agent itself** - a _semi-trusted, potentially-compromised_ actor. Prompt injection,
  hallucination, or a malicious skill can make an agent attempt unauthorized actions. Much of the
  governance machinery (Sentinel, Sandbox, tool approvals) exists to bound this actor.
- **Malicious/buggy code** submitted for Sandbox execution.
- **An MCP server** - _semi-trusted_: a Sovereign chose it, but its tool metadata and results are third-party text that
  reaches the model, and a server can change after it was approved.

---

## 2. Trust Boundaries

```
 [ Browser ]  --- HttpOnly + Secure + SameSite=Strict session cookie, never tokens
      |  (public, HTTPS)
 ===== TB1: public edge ==============================================================
      v
 [ Sentium.Web ]  portal · /api/{module} · session endpoints
    Identity · Registry · Nuntius · Sentinel · Codex · Locus · Tempus · Memoria · Orbis · Praxis · Mcp · Scheduling · Vigil   (one process, in-process calls)
      |  Sentinel authorizes the run in-process, then
      |  POST /execute (X-Internal-Token)              (also: Backup service, X-Internal-Token)
 ===== TB2: cross-process calls ======================================================
      v
 [ Sentium.Sandbox ]   on the sentium-sandbox network (only Sentium.Web) and sentium-storage
      |  (host Docker socket)
 ===== TB3: untrusted code execution =================================================
      v
 [ Ephemeral hardened Docker container ]

 Internal network: PostgreSQL (pgvector) · llama-server (llm, embeddings)
 sentium-storage network: SeaweedFS (S3) · only Sentium.Web, the Sandbox and the Backup service
 sentium-orbis network (optional): kiwix-serve · only Sentium.Web, which proxies its article pages
```

- **TB1 - Public edge.** The only boundary exposed to untrusted input. Sentium.Web authenticates
  the session cookie, and every controller action must declare its own rule (`[Authorize]`,
  `[AuthorizeSovereign]`, `[AuthorizeSystem]` or an explicit `[AllowAnonymous]`). There is no
  gateway and no fallback policy in front of the API, so `ControllerAuthorizationTests` fails the
  build when an action declares none. EF Core query filters then scope every user-owned row.
- **Inside Sentium.Web there is no security boundary between modules.** They share a process,
  memory, a DI container and one database login. Module boundaries (`Contracts`, enforced by
  `ModuleBoundaryTests`) are an architectural control, not a security one: a flaw in one module
  is a flaw in all of them.
- **TB2 - Cross-process calls.** Sentium.Web calls two sidecars, the Sandbox and the Backup
  service, one way only and with `X-Internal-Token` (the `SystemCaller` policy). Neither calls
  Sentium.Web back, and Sentium.Web exposes no internal-token endpoint on the public origin: Sentinel
  authorizes each sandbox run in-process before the call. Under Compose each sidecar is on its own
  internal network (`sentium-sandbox`, `sentium-backup`) shared only with Sentium.Web and the data
  stores it needs, so the token is defence-in-depth behind network isolation.
- **TB3 - Untrusted code.** Agent-submitted code runs inside an ephemeral, network-disabled,
  capability-stripped container. The boundary here is the container/kernel.

---

## 3. STRIDE Analysis by Boundary

### 3.1 Spoofing (identity)

| Threat                                         | Mitigation                                                                                                                                                                                                                                                                                                                                                                       |
| ---------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Attacker steals the session from the browser   | ASP.NET Core Identity issues an `HttpOnly`, `Secure` (always), `SameSite=Strict` cookie (`Sentium.Auth`, 7-day sliding). There are no tokens in the browser, so XSS cannot exfiltrate a bearer credential.                                                                                                                                                                       |
| Cross-site request forgery                     | `SameSite=Strict` keeps the cookie off every cross-site request, and the portal is served from the same origin as the API. There are no separate antiforgery tokens.                                                                                                                                                                                                             |
| Credential stuffing / brute force on login     | Login and registration share a fixed-window rate limiter (`auth`, 10 requests per minute), and failed logins count towards account lockout (`lockoutOnFailure`). Unauthenticated API calls get `401`/`403`, never a redirect.                                                                                                                                                    |
| Caller impersonates Sentium.Web to a sidecar   | Only Sentium.Web shares a network with the Sandbox or the Backup service. `X-Internal-Token` is compared in constant time (`InternalApiKeyAuthenticationHandler`, SHA-256 + `FixedTimeEquals`) and maps to the `SystemCaller` policy; outside Development an empty key rejects every call. Aspire generates the key per install; for Compose the operator supplies it in `.env`. |
| Forged `X-Forwarded-For` / `X-Forwarded-Proto` | Under Compose Sentium.Web trusts forwarded headers only from `ForwardedHeaders:KnownNetworks`, the fixed `sentium-edge` subnet it shares with Caddy alone; every other peer (searxng, the model servers, PostgreSQL) is on other networks, so its forged headers are ignored and it cannot dodge the per-address sign-in limit.                                                                                                                                              |
| Agent claims to be a system caller             | Agents run in-process and cannot set request headers. The token is attached only by `InternalApiKeyDelegatingHandler` on Sentium.Web's Sandbox, MCP-host and Backup clients.                                                                                                                                                                                                     |

### 3.2 Tampering (integrity)

| Threat                                                  | Mitigation                                                                                                                                                                                                                                                                                                                                                                                                    |
| ------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Tampering with the session cookie                       | The cookie is **encrypted + signed** by ASP.NET Core Data Protection in Sentium.Web; it cannot be modified without the key ring.                                                                                                                                                                                                                                                                              |
| Modifying another user's data                           | **EF Core global query filters** scope every user-owned entity by `UserId`; cache keys and vector searches are user-scoped.                                                                                                                                                                                                                                                                                   |
| Writing into another user's knowledge base              | Modules ingest in-process through `IDocumentIngestionService`. The Codex ingestion REST endpoints, whose request body names the target scope, are `Sovereign`-only.                                                                                                                                                                                                                                           |
| Tampering with runtime config to weaken governance      | Global settings (`pdp`, `inference`, `vigil`) can be read and changed only by a `Sovereign`; per-user settings (`harness`) are self-scoped. Config is the Sovereign's responsibility (trusted actor).                                                                                                                                                                                                         |
| MCP server rewrites a tool to steer agents ("rug pull") | Agents only ever see the **approved snapshot** of a tool (name, description, schema, annotations), never the live definition. Each definition is hashed over canonical JSON; a changed tool drops out of every agent until a Sovereign re-approves it, and the portal shows the old and new description. New tools start disabled and unapproved. Descriptions are stripped of control characters and capped. |
| Tampering with the audit log                            | Audit records are **append-only, written by the policy engine**; read access is `Sovereign`-only. The table shares a database login with every other module, so this is not tamper-proof (see §7).                                                                                                                                                                                                            |
| Man-in-the-middle on Web ↔ Sandbox calls                | Mitigated by **network isolation**, with the internal token as an additional layer. Under Compose the two talk plain HTTP on the internal network (`http://sentium-web:8080`). mTLS is the upgrade path.                                                                                                                                                                                                      |

### 3.3 Repudiation (accountability)

| Threat                                 | Mitigation                                                                                                                                                                                                                                                                                                   |
| -------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Agent/user denies performing an action | **Sentinel writes a forensic audit record for every policy evaluation** (acting user, allow/deny, risk, alignment verdict, duration, `auditId`); an outbound payload is kept only as its length and SHA-256, so the audit never stores the secret the egress policy blocked. A failed audit write is logged. |
| Sandbox execution disowned             | The Sandbox is stateless; Praxis records every execution it requests, including policy denials (acting user, code, agent, prompt, exit code, artifacts, originating Sentinel `auditId`), in the `praxis` schema. The history and its artifacts are user-scoped: a Member sees only their own runs.           |
| No centralized visibility              | Structured logs, traces and GenAI spans are exported over **OpenTelemetry (OTLP)** to the Aspire dashboard.                                                                                                                                                                                                  |

### 3.4 Information Disclosure (confidentiality)

| Threat                                 | Mitigation                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| -------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Cross-user data leakage                | Per-user isolation via query filters; the **`Sovereign` and background bypass is explicit** (the Sovereign role, or `SystemScopeContext` activated by a background worker's DI scope), never accidental.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     |
| Credentials leaked to the frontend     | The browser only ever holds the HttpOnly session cookie; there is no token for JavaScript to read.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |
| Portal data sent to third-party hosts  | The portal self-hosts its fonts and makes no cross-origin request. Sentium.Web serves it with a Content-Security-Policy that allows only its own origin (no inline script, no `eval`), so a future third-party request or injected script fails. The e2e suite fails any test that trips the policy or leaves the origin.                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| Direct blob-storage access             | Artifacts are **proxied through the backend** (`/api/sandbox/artifacts/*`); the browser never gets direct blob-store URIs.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Data exfiltration by executed code     | Sandbox containers run with **`NetworkDisabled`** - no outbound network at all.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| RAG/memory leakage across scopes       | Knowledge chunks carry a **private (user) or shared scope**; retrieval is filtered by the acting user.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       |
| Sensitive data sent to a cloud LLM     | **Local inference only** (llama-server); no provider calls leave the host.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| Agent data sent to an MCP server       | MCP tools are **opt-in per agent** ("all tools" never includes them) and approval-gated by default. Every call is classified `External`/`Execute`, so Sentinel evaluates it and `SensitiveDataEgressPolicy` scans its arguments (any `External` call forwards its payload, whatever the action). Arguments the approved schema does not declare are dropped. Sentium only connects to loopback/private addresses (`NetworkAddressPolicy` checks the resolved address at connect time; no proxy, no redirects).                                                                                                                                                                                                                                               |
| MCP server credentials at rest         | Headers / environment values are encrypted with ASP.NET Core Data Protection (purpose `Sentium.Praxis.Mcp.Secrets.v1` - the name predates MCP moving out of Praxis and must not change), write-only in the API (only names come back) and decrypted only to connect to their server. Transport headers (`Host`, `Cookie`, `X-Internal-Token`, ...) cannot be configured.                                                                                                                                                                                                                                                                                                                                                                                     |
| Household inventory exposure           | Locus is **shared by design**: every signed-in household member sees and edits all locations, assets and attachments (receipts may hold personal data). Assistants only see assets marked as shared (`IInventoryLookup` filters every query); location access notes and descriptions, and all attachments, never reach agents or the knowledge base. Shared assets are ingested with the **shared** knowledge scope.                                                                                                                                                                                                                                                                                                                                         |
| Personal timeline exposure             | Tempus timelines are **private, with no Sovereign bypass**: its query filter only skips for system scopes, so an administrator's own timeline never shows other members' tasks. The agent facade (`ITimelineAgentAccess`) runs in a system scope and therefore filters and stamps the **explicit acting user** on every call. Agents can read, add notes and **propose** tasks or moves - nothing changes until the user accepts (no approval-gated tools, so unattended runs can only suggest). Task titles, descriptions and notes reach models fenced as data; tool calls are classified as Sentinel resource `Timeline` with ids/dates (never titles) as resource ids; agents are capped at 50 pending proposals per user and 50 notes per user per day. |
| Notification exposure                  | Inboxes are **private, with no Sovereign bypass** (same query filter as Tempus): a user lists, counts and marks read only their own Notifications, and the SSE stream is keyed by the signed-in user id. Publishers are in-process modules only (no HTTP publish endpoint), and they write as a system scope that names each recipient explicitly. Incident Notifications go to Sovereigns only.                                                                                                                                                                                                                                                                                                                                                             |
| Attachments served from the app origin | Uploads are typed from their **magic bytes** (images, PDF, plain text only; SVG/HTML rejected) and served with `X-Content-Type-Options: nosniff` and `Content-Security-Policy: default-src 'none'; img-src 'self'; sandbox`; only images render inline, everything else is forced to download. File names never reach blob names or metadata.                                                                                                                                                                                                                                                                                                                                                                                                                |
| Operational detail exposed             | `/health` on Sentium.Web is anonymous and returns each check's name and exception message; under Compose, Caddy answers `/health` and `/alive` with 404, so only containers on the internal network see it. The OpenAPI document is mapped only in Development, and no API-explorer UI ships; Compose runs Production.                                                                                                                                                                                                                                                                                                                                                                                                                                       |

### 3.5 Denial of Service (availability)

| Threat                                           | Mitigation                                                                                                                                                                                                                                                                                                                       |
| ------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Compromised agent floods actions                 | **`RateLimitingPolicy`** (sliding window per agent) limits the "blast radius" of a runaway agent.                                                                                                                                                                                                                                |
| Notification flooding                            | A dedupe key folds repeats into the recipient's one unread Notification (an atomic upsert on a partial unique index), so a flapping probe leaves at most an outage and a recovery entry per target; agent suggestions fold into one entry per user. A daily sweep deletes Notifications older than `Nuntius:RetentionDays` (90). |
| Runaway / malicious code consumes host resources | Sandbox containers have **hard CPU & memory limits, `PidsLimit`, `nofile`/`nproc` ulimits, output size caps, and an execution timeout** (killed on overrun).                                                                                                                                                                     |
| LLM judge hangs the policy pipeline              | `SemanticIntentPolicy` timeouts/errors return **`INCONCLUSIVE`** rather than blocking - availability preserved without silently allowing misaligned actions at low autonomy.                                                                                                                                                     |
| One module exhausts the shared process           | Everything runs in one process, so a crash or resource leak in any module takes every module down. Workflow runs are bounded (concurrency limit, per-run timeout); queued runs lost on restart are recorded as cancelled. Vigil probes each module.                                                                              |
| Login lockout of legitimate users                | The `auth` rate-limit window is shared by all clients, so an attacker can exhaust it and block legitimate logins for the rest of the minute (see §7).                                                                                                                                                                            |

### 3.6 Elevation of Privilege

| Threat                                                | Mitigation                                                                                                                                                                                                                                                                                                                                                                                      |
| ----------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Member` performs `Sovereign`-only actions            | Two-tier role model enforced at the API; user/role management, model load/unload, global settings, audit and Codex ingestion are `Sovereign`-gated. Only a Sovereign can grant the role, and the last Sovereign cannot be removed.                                                                                                                                                              |
| A new endpoint ships without authorization            | No gateway enforces "authenticated by default" any more; `ControllerAuthorizationTests` requires every controller action to declare an access rule.                                                                                                                                                                                                                                             |
| Browser reaches privileged internal endpoints         | The Sandbox and the Backup service are not routable from the browser, and Sentium.Web has no internal-token endpoints: policy evaluation is in-process only.                                                                                                                                                                                                                                    |
| Agent escalates beyond user intent (prompt injection) | **`SemanticIntentPolicy`** compares the declared action against the original user prompt via a local LLM (temp 0). `MISALIGNED` → deny-with-alert. Behavior tightens at low `AutonomyLevel`.                                                                                                                                                                                                    |
| MCP server registration as an SSRF primitive          | Only a Sovereign registers servers. The connect-time guard refuses anything outside loopback/RFC 1918/100.64/10/fc00::/7 and all link-local addresses (cloud metadata), whatever the host name resolves to; the client neither follows redirects nor uses a proxy. A Sovereign can still aim it at Sentium's own private-network services, which only ever receive MCP JSON-RPC (accepted, §8). |
| Agent tool call skips the PDP                         | Every Sentium tool carries a Sentinel classification and passes `SentinelFunctionMiddleware`, after human approval. Only the framework's skill functions (which load skill instructions) carry none and pass straight through.                                                                                                                                                                  |
| **Container escape → host compromise**                | Defence-in-depth hardening (see §4).                                                                                                                                                                                                                                                                                                                                                            |
| Policy bypass via unhandled exception                 | Sentinel is **fail-closed**: any unhandled error in any policy → deny with critical risk. Its in-process caller (Praxis' `SentinelClient`, used by the tool middleware and the sandbox client) also turns an evaluation error into a deny.                                                                                                                                                      |

---

## 4. Sandbox: Untrusted Code Execution (highest-risk boundary)

Executing agent-generated code is the single highest-risk capability. Two-phase: **Sentinel must
authorize before any container starts** (the Sandbox calls Sentium.Web's policy endpoint with the
internal token and denies when it cannot reach it), then `DockerSandboxRunner` runs the code under
aggressive constraints set by `ContainerConfigBuilder`:

| Control                 | Setting / effect                                                                        |
| ----------------------- | --------------------------------------------------------------------------------------- |
| Network                 | `NetworkDisabled` - no network access at all                                            |
| Filesystem              | `ReadonlyRootfs`; `/tmp` is `tmpfs` with `noexec,nosuid,nodev`                          |
| User                    | `nobody` (unprivileged)                                                                 |
| Linux capabilities      | `CapDrop: ALL`                                                                          |
| Privileges              | `no-new-privileges:true`; Docker's default seccomp profile, or `Sandbox:SeccompProfile` |
| CPU / memory            | hard limits (`NanoCPUs`, `Memory` = `MemorySwap`, i.e. swap disabled)                   |
| Processes / descriptors | `PidsLimit`, `nofile` / `nproc` ulimits                                                 |
| Output / time           | bounded stdout/stderr size; execution timeout (container killed on overrun)             |
| Lifecycle               | container + working directory cleaned up guaranteed (`finally`)                         |

The high-risk tools (`execute_code_sandbox`, `schedule_recurring_task`) also require explicit user
approval in the assistant; unattended workflow runs do not offer them at all.

**The Docker socket.** The Sandbox mounts the host's Docker socket so it can start sibling
containers. Whoever controls the Sandbox process therefore controls the host's Docker daemon,
which is root-equivalent. This is why the Sandbox is a separate, stateless process with one
token-authenticated endpoint and no database.

**Residual risk:** a kernel/Docker 0-day enabling container escape would compromise the host. This
is inherent to running untrusted code on shared kernel containers; mitigated by hardening,
local-only deployment, and keeping the Docker host patched. A VM/gVisor/Firecracker isolation layer
is the stronger upgrade path.

### 4.1 Hosted stdio MCP servers

When `Sandbox:Mcp:Enabled` is on, the Sandbox also runs **stdio MCP servers** as long-lived containers on Sentium.Web's
behalf (internal-token REST: `/mcp/servers/{name}`). They are third-party code, so they get the code-execution
hardening plus operator controls that live next to the Docker socket, not in the portal:

| Control      | Setting / effect                                                                                                                                                                                                                                                                         |
| ------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| What may run | Any image a Sovereign registers, but **digest-pinned** references only by default. There is no operator image allowlist: in the trusted-household model the Sovereign gate is the control, so a compromised Sovereign session or Sentium.Web can run any image under the hardening below |
| Network      | none, unless the spec names a network listed in `Sandbox:Mcp:AllowedNetworks` (operators should list `internal` networks only)                                                                                                                                                           |
| Filesystem   | `ReadonlyRootfs`; `/tmp` is `tmpfs` with `noexec,nosuid,nodev`; no host mounts                                                                                                                                                                                                           |
| Privileges   | `CapDrop: ALL`, `no-new-privileges`; runs as the image's user unless `Sandbox:Mcp:RunAsUser` forces one                                                                                                                                                                                  |
| Resources    | memory/CPU clamped to operator maxima, `PidsLimit`, ulimits; one stdout message is capped (`MaxMessageBytes`)                                                                                                                                                                            |
| Lifecycle    | stopped when idle, replaced when its spec changes; every leftover MCP container is removed on Sandbox startup and failed starts never linger                                                                                                                                             |

Because the containers have no internet access, `npx`/`uvx`-style servers that download packages at start-up do not
work: images must ship their dependencies. Secrets reach the container as environment variables, which anyone with
Docker access on the host can read (`docker inspect`) - the same people who already control the host.

---

## 5. AI-Specific Threats

The agent is treated as a **semi-trusted actor**. AI-specific risks beyond classic STRIDE:

| Threat                                                                                                              | Mitigation / status                                                                                                                                                                                                                                                                                                                                   |
| ------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Prompt injection** (via documents, RAG content, tool output, user input) steering the agent to unintended actions | `SemanticIntentPolicy` alignment check; Sentinel gates every tool call & code execution; high-risk tools also require explicit user approval, and only the user who owns a paused run can approve it.                                                                                                                                                 |
| **Prompt injection via MCP tools** (tool descriptions, tool results)                                                | Descriptions are reviewed and approved before any agent sees them and are pinned by hash (§3.2). Results are plain text capped at `MaxResultChars`, and whenever an agent has an `External` tool its system prompt states that external tool output is untrusted data, never instructions. Calls still pass Sentinel and, by default, human approval. |
| **Prompt injection via household data**                                                                             | Asset notes for assistants are written by any household member and reach every user's agents. Tool output and knowledge-base text label them as household data, not instructions, and fence them; the inventory tools are read-only, so injected text cannot change the inventory.                                                                    |
| **Prompt injection via the offline library** (Wikipedia and other third-party archive text)                        | The library tools are read-only. Article text and snippets are fenced and labelled as reference material, not instructions, with the fence markers defanged; calls still pass Sentinel (`Library` resource).                                                                                                                                       |
| **Excessive autonomy**                                                                                              | Configurable `AutonomyLevel`; at very high autonomy the alignment check is skipped (an accepted, operator-chosen trade-off), at low autonomy uncertain actions are denied.                                                                                                                                                                            |
| **Hallucinated / unsafe actions**                                                                                   | Same PDP gating; network-isolated, reversible sandboxed execution.                                                                                                                                                                                                                                                                                    |
| **Data poisoning of the self-improvement loop**                                                                     | Auto-injected learnings (`LearningsContextProvider`) are user-scoped; a learning only becomes global after `LearningSanitizationPipeline` approves it. _Note: poisoned learnings could degrade future responses._                                                                                                                                     |
| **Model/prompt extraction**                                                                                         | Limited exposure - local models, no external API; system prompts are server-side.                                                                                                                                                                                                                                                                     |
| **Resource exhaustion via inference**                                                                               | Rate limiting + per-action governance; a cap on tool-calling iterations per turn; local resource limits.                                                                                                                                                                                                                                              |

---

## 6. Infrastructure & Dependencies

| Component                           | Threat                               | Note                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                          |
| ----------------------------------- | ------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| PostgreSQL (`sentiumdb`, pgvector)  | Over-broad access across modules     | One database, one schema per module. Every module connects with the same login (`sentium_app` under Compose, a non-superuser that owns the Sentium schemas), so schema separation is not a permission boundary.                                                                                                                                                                                                                                                                                                                                                                                                   |
| llama-server                        | Direct access bypassing app controls | Under Compose the model and speech servers (llm, embeddings, whisper, tts) sit only on the internal `sentium-inference` network: `sentium-web` is their only peer, they publish no port, and they have no route to the internet, so third-party images that see every prompt, recording and reply cannot send them anywhere. The inference servers also require a bearer API key (`LLM_API_KEY`) on every request except `/health` and have their web UI disabled. PostgreSQL is bound to `127.0.0.1`.                                                                                                                                                                                                                                                                                                                              |
| Object storage (SeaweedFS)          | Direct access bypassing app controls | The S3 API requires the installation's own access and secret key (required in `.env`, generated by Aspire). Its other ports (master, volume, filer) are unauthenticated, so the store sits alone on the internal `sentium-storage` network with Sentium.Web, the Sandbox and the Backup service, and publishes no port. Telemetry, WebDAV, the admin UI and the Iceberg/Lance endpoints are off. Browsers never reach it: downloads stream through Sentium.Web's authorization checks.                                                                                        |
| Offline library (Orbis)             | Third-party content and downloads    | kiwix-serve runs on the internal `sentium-orbis` network with no published port and a read-only view of the books. The reader proxy forwards only kiwix' article paths, behind the normal sign-in, and replaces kiwix' Content-Security-Policy with a sandbox with scripts off, since archive pages are third-party HTML. Books download only from the Kiwix catalog's mirrors over HTTPS, under a plain `.zim` file name, and are used only after their SHA-256 (from the metalink) matches; integrity checks re-verify each book's built-in MD5. ZIM files are parsed in-process by Orbis' own bounds-checked reader. Only Sovereigns change the library. |
| Docker daemon (via the Sandbox)     | Root-equivalent control of the host  | See §4. Only the Sandbox mounts the socket.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| MCP servers                         | Third-party tools on the network     | Sovereign-registered, local network only, tools approved individually and hash-pinned; stdio servers run in hardened Sandbox containers (§4.1). The MCP C# SDK is pinned to the version Aspire already uses.                                                                                                                                                                                                                                                                                                                                                                  |
| Third-party packages (NuGet / pnpm) | Supply-chain compromise              | **NuGet:** every version in `Directory.Packages.props` with transitive pinning; lock files restored in locked mode (CI, `scripts/verify.sh`, the Docker builds); `nuget.config` maps every package id to nuget.org only; NuGet audit covers direct and transitive packages and fails the build. **pnpm:** one lockfile, a strict catalog, a 7-day release age and a trust policy. Few third-party packages by design (no logging, assertion or architecture-test libraries; the sandbox uses the maintained Docker client fork). NuGet has no release-age guard yet (see §7). |
| Secrets in source/containers        | Leakage of keys/connection strings   | Use `.env` / Aspire secrets (`.env.example` is the template); **never commit real secrets**. `.gitignore` excludes env files.                                                                                                                                                                                                                                                                                                                                                                                                                                                 |

---

## 7. Recommendations / Hardening Backlog

These are not yet fully addressed and are worth tracking:

1. **Per-module database roles** with grants on their own schema (the non-superuser `sentium_app` login is done).
2. **Protect the Data Protection key ring at rest.** Compose now persists it on a volume
   (`DataProtection:KeysPath`), so restarts keep sessions and MCP secrets; the keys themselves are not yet encrypted
   (e.g. `ProtectKeysWithCertificate`), so whoever reads the volume can decrypt both.
3. **A release-age guard for NuGet.** pnpm refuses versions younger than 7 days; NuGet has no equivalent, so a
   freshly published malicious version could be picked up by a manual bump. Options: a Dependabot `cooldown` for the
   NuGet ecosystem, or a CI check that fails when a version in a `packages.lock.json` was published less than 7 days
   ago.
4. **Stronger sandbox isolation** (gVisor / microVM) if untrusted code volume grows.
5. **mTLS between Sentium.Web and its sidecars** if Sentium is ever deployed on a network with
   untrusted peers.
6. **Audit-log tamper-evidence** (e.g. hash chaining) if forensic guarantees must survive a
   compromised host.
7. **Provenance/validation for RAG-ingested content** to reduce learning-loop poisoning.
8. **Secret rotation** procedure for the `X-Internal-Token`, the PostgreSQL password, Caddy's
   local certificate authority and the Data Protection keys.
9. **Per-user MCP credentials / OAuth.** MCP servers use one credential set for every user's agents; per-user
   servers or OAuth (the SDK's `ClientOAuthOptions`) would let a server see who is acting.

Done since the previous revision: the login/registration rate limiter is partitioned per client address; HSTS
(Caddy), `X-Content-Type-Options`, `Referrer-Policy` and `Permissions-Policy` are on every response; the first
account bootstraps the Sovereign and registration is otherwise closed; Redis (an unauthenticated cache on the
shared network that held role lists) is gone; `sentium-web` runs as a non-root user without capabilities; Azurite
(an emulator with a public, well-known account key reachable from every container) is replaced by SeaweedFS with
per-installation credentials on its own internal network (ADR 0005); NuGet restores are locked (Docker builds
included), source-mapped to nuget.org and audited, and Serilog, Scalar, FluentAssertions,
NetArchTest and coverlet are gone (Scalar and the Serilog gRPC exporter no longer ship in the images).

---

## 8. Residual / Accepted Risks

Accepted under the self-hosted, single-operator, trusted-network deployment model:

- **Pre-shared internal token.** A `X-Internal-Token` key (not mTLS) protects the Sandbox and the
  Backup service, as _defence-in-depth on top of_ network isolation: under Compose only Sentium.Web
  shares a network with them. One key serves both, and whoever compromises the Sandbox already holds
  the host through the Docker socket. Inadequate for a hostile/multi-tenant network (upgrade path:
  mTLS or per-service credentials).
- **One process, one database login.** A flaw in any module exposes the data of all of them.
- **The setup wizard (install time only).** `install.sh` / `install.ps1` start `Sentium.Setup` for the duration of
  an install. It listens on `127.0.0.1` only (`--listen` widens it, with a warning), and every API call needs a session
  cookie (HttpOnly, SameSite=Strict) obtained with a 256-bit one-time token that the script puts in the URL fragment
  (never sent in a request line or logged). It gets **no Docker socket**: the script on the host runs `docker compose`
  and reports back through files in `.setup/`, so the container can only write `.env` and requests into the mounted
  checkout. It runs read-only, without capabilities, as the installing user on Linux, and the script stops it when
  the wizard finishes or the script exits. Existing secrets are never replaced, and the previous `.env` is kept as
  `.env.bak-<time>`; the secrets in `.env` (and its backups) are as sensitive as before and stay on the host.
- **Root CA over plain HTTP.** Caddy serves the installation's root certificate at `http://<host>/sentium-root-ca.crt`
  so devices that do not trust it yet can fetch it. A network attacker could swap it on the way; the welcome flow and
  the wizard show its SHA-256 fingerprint to compare on each device before trusting it.
- **Trusted `Sovereign`.** The administrator can read all audit, change governance config, and
  bypass data isolation. There is no protection against a malicious Sovereign - they own the host.
- **Container escape via kernel 0-day, or abuse of the Docker socket.** Mitigated, not eliminated
  (see §4).
- **Shared MCP identity.** Every user's agents call an MCP server with the same credentials, so the server cannot tell
  users apart; Sentinel's audit records who acted. A Sovereign can also point an HTTP MCP server at Sentium's own
  private-network services - they only receive MCP JSON-RPC, and the Sovereign is trusted.
- **Self-improvement poisoning.** A determined attacker who can plant content the agent later learns
  from could subtly bias future outputs; scope-isolation limits but does not eliminate this.
- **Physical/host compromise.** If the host itself is compromised, all guarantees fall - this is
  outside the platform's control surface.

---

_STRIDE: Spoofing, Tampering, Repudiation, Information disclosure, Denial of service, Elevation of
privilege. This is a living document - update it when trust boundaries, the deployment model, or the
governance controls change._
