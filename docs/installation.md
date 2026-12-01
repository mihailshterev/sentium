# Installation guide

This guide covers every supported way to install and run **Sentium** - the whole platform
(Sentium.Web, the separate Sandbox service, the portal, and all backing infrastructure):

- **[Method A - .NET Aspire](#method-a--net-aspire-recommended-for-development)** - the recommended
  path for **day-to-day development**. One command, a rich dashboard, hot reload, and no
  certificate/issuer setup.
- **[Method B - Docker Compose](#method-b--docker-compose-self-hosted-deployment)** - **self-hosted
  deployment** with plain Docker, without installing the .NET SDK or pnpm on the host.
- **[Method C - Front-end only](#method-c--front-end-only)** - run just the portal against an
  already-running backend.

Both full-stack methods run the **same** processes, wired with the same connection strings,
service-discovery keys, security model, and AI models. Their intentional differences are summarised
in [Aspire vs. Compose parity](#aspire-vs-compose-parity).

---

## Quick install

For a production install on one machine you only need **Docker** (Docker Desktop on Windows/macOS, Docker Engine
24+ with Compose v2 on Linux). Run the installer: it is a single file.

```bash
# Linux, macOS, Git Bash
curl -fsSL https://raw.githubusercontent.com/mihailshterev/sentium/main/install.sh | bash
```

```powershell
# Windows PowerShell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/mihailshterev/sentium/main/install.ps1)))
```

From a checkout, run `bash install.sh` or `.\install.ps1` instead. The installer checks Docker, downloads the source
(to `~/sentium`, or `--dir` / `-Dir`; pick a version with `--ref` / `-Ref`), and opens the **setup wizard** on
http://127.0.0.1:8099. The wizard:

1. checks the machine (Docker version, memory, disk, an NVIDIA GPU, busy ports);
2. asks for the host name and ports, the chat model and GPU, voice, the offline library and sandbox tool servers, and where backups go;
3. writes `.env` with freshly generated secrets (existing secrets are always kept, and the previous file is saved
   as `.env.bak-<time>`), including `COMPOSE_FILE`, so a plain `docker compose up -d` later keeps the same overlays;
4. has the installer run `docker compose up -d --build` and shows each container, the model download and the log;
5. checks the portal answers over HTTPS with the installation's own certificate, then offers that root certificate
   (with its fingerprint) and a link to claim the installation.

Opening the portal the first time leads to **Claim this installation**: the first account becomes the Sovereign and
walks through a short welcome (profile, household, AI readiness, devices). Other members get a shorter one when they
join; anyone can replay it from their profile.

The wizard runs in its own short-lived container with no Docker access; the installer stops it when you press
Finish. Run the installer again at any time to change the configuration. On a headless server, tunnel the wizard:
`ssh -L 8099:127.0.0.1:8099 you@server`. Everything below describes the same stack in detail.

---

## Table of contents

- [Quick install](#quick-install)
- [Choosing a method](#choosing-a-method)
- [Method A - .NET Aspire](#method-a--net-aspire-recommended-for-development)
- [Method B - Docker Compose](#method-b--docker-compose-self-hosted-deployment)
- [LAN access: HTTPS on every device](#lan-access-https-on-every-device)
- [Sentium Satelles: household PCs](#sentium-satelles-household-pcs)
- [Method C - Front-end only](#method-c--front-end-only)
- [GPU acceleration](#gpu-acceleration)
- [Managing models](#managing-models)
- [Day-two operations (Compose)](#day-two-operations-compose)
- [Accounts and data retention](#accounts-and-data-retention)
- [Offline library (Orbis)](#offline-library-orbis)
- [Backups](#backups)
- [Troubleshooting](#troubleshooting)
- [Aspire vs. Compose parity](#aspire-vs-compose-parity)

---

## Choosing a method

|                    | **Method A - .NET Aspire**                 | **Method B - Docker Compose**                        |
| ------------------ | ------------------------------------------ | ---------------------------------------------------- |
| **Best for**       | Local development                          | Self-hosted deployment                               |
| **Host needs**     | .NET 10 SDK, pnpm, Docker                  | Docker only                                          |
| **Apps run**       | As host processes (hot reload)             | As built container images                            |
| **Front-end**      | Vite dev server (`:5173`, proxies the API) | Built into and served by Sentium.Web, behind Caddy   |
| **TLS / cookie**   | Handled by the Aspire HTTPS pipeline       | Caddy, with a per-installation CA, on a LAN hostname |
| **Observability**  | Aspire dashboard                           | `docker compose logs`                                |
| **Model download** | Startup **blocks** until models are ready  | Same: `sentium-web` waits for the inference servers  |
| **GPU**            | CUDA by default (`Llm:UseGpu=false` = CPU) | Opt-in (`docker-compose.gpu.yml`)                    |

Both methods require **Docker** to be running: Aspire launches the infrastructure (and the code
sandbox) as containers, and Compose builds and runs everything in containers.

---

## Method A - .NET Aspire (recommended for development)

The [.NET Aspire AppHost](../src/aspire/Sentium.AppHost/Program.cs) is the single entry point for
local development. One command starts Sentium.Web, the Sandbox, the portal, and every backing
dependency (PostgreSQL with pgvector, the llama.cpp inference servers, SeaweedFS object storage) as managed containers - with a
live dashboard, hot reload, and automatic service discovery.

### Prerequisites

| Requirement                           | Notes                                                                                                                                                                                 |
| ------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **.NET 10 SDK**                       | Pinned to `10.0.102`+ by [`global.json`](../global.json). No separate "Aspire workload" is needed - the AppHost references the Aspire SDK via NuGet, so the .NET SDK alone is enough. |
| **pnpm 11**                           | The AppHost runs `pnpm install` + Vite for the portal.                                                                                                                                |
| **Docker Desktop / Engine** (running) | Aspire starts the infrastructure containers, and the sandbox executes code via the host Docker daemon.                                                                                |
| **An NVIDIA GPU (optional)**          | The AppHost runs the CUDA build of llama-server by default. Without a GPU, set `Llm:UseGpu=false`; CPU-only works but is slow. See [GPU acceleration](#gpu-acceleration).             |

### 1. Trust the local HTTPS dev certificate (one-time)

Aspire serves its dashboard and the HTTPS service endpoints with the ASP.NET Core developer
certificate:

```bash
dotnet dev-certs https --trust
```

### 2. Provide the secret parameter (first run)

The AppHost declares one **secret parameter** with no committed default: the internal API key that
Sentium.Web and the Sandbox use to authenticate to each other. Provide it either way:

- **Interactively** - on first run, the Aspire dashboard prompts for any parameter that has no
  value, and persists what you enter to user secrets.
- **Pre-seeded** - set it once with user secrets (the AppHost has a `UserSecretsId`):

  ```bash
  cd src/aspire/Sentium.AppHost
  dotnet user-secrets set "Parameters:internal-api-key" "<random-32-chars>"
  ```

The PostgreSQL password and the `llm-api-key` (the bearer token the inference servers require) are
generated by Aspire on first run and kept in the same user secrets.

### 3. Run

```bash
dotnet run --project src/aspire/Sentium.AppHost/Sentium.AppHost.csproj
```

The **Aspire dashboard** URL (with a one-time login token) is printed in the console. Open it to
watch every resource start, stream logs, and follow the model downloads (the `models-init` resource).

### What gets started

Sentium.Web (all six modules), the Sandbox, the portal (`sentium-portal`), and the infrastructure
(PostgreSQL with one `sentiumdb` database, SeaweedFS object storage, and the inference stack):

- `storage` runs SeaweedFS, the S3-compatible object store for workspace files, sandbox artifacts and
  inventory attachments, with generated `storage-access-key`/`storage-secret-key` parameters, in the
  `…-storage-data` volume (see [Object storage](#object-storage)).
- `models-init` downloads the model files pinned in [`infra/llm/models.lock`](../infra/llm/models.lock)
  into the `sentium-llm-models` volume and verifies each SHA-256, then exits.
- `llm` runs llama.cpp's `llama-server` in router mode for the chat models declared in
  [`infra/llm/models.ini`](../infra/llm/models.ini) (default `gemma-4-e4b`), on http://localhost:8090.
- `embeddings` runs a second `llama-server` for the embedding model (`embeddinggemma-2`), on
  http://localhost:8091.
- `whisper` (whisper.cpp, speech-to-text, http://localhost:8092) and `tts` (Kokoro, text-to-speech,
  http://localhost:8093) give the Companion its voice. Both run on the CPU. They are optional:
  Sentium.Web does not wait for them, and `Speech:Enabled=false` leaves them out (the `tts` image is
  about 5 GB). See [Voice](#voice).
- `backup` is the backup sidecar, built from its Dockerfile, writing to `backups/` at the repository root
  (`Backup:Destination` overrides it, `Backup:Enabled=false` leaves it out). Sentium.Web keeps its
  data-protection keys in your user profile under Aspire, so dev backups carry no keys. See [Backups](#backups).

Aspire **blocks** Sentium.Web until the default chat model is loaded and the embedding server is
healthy. Both servers reject every request except `/health` without the `llm-api-key`.

### Endpoints

| What                    | URL                                     |
| ----------------------- | --------------------------------------- |
| **Portal** (start here) | http://localhost:5173                   |
| Aspire dashboard        | printed on startup (with a login token) |

The portal sends you to its own `/login` page; the first account you register becomes the Sovereign (see [Accounts](#accounts-and-data-retention)). Sentium.Web's OpenAPI
document (`/openapi/v1.json`, Development only) is linked from its resource in the dashboard.

> **First run takes a while** - Docker pulls the infrastructure images and `models-init` downloads
> about 5 GB of model files. Subsequent starts reuse the persisted data volumes; the models volume is
> shared with Docker Compose, so models download only once per machine.

---

## Method B - Docker Compose (self-hosted deployment)

Self-host the entire platform with plain Docker Compose - Sentium.Web, the Sandbox, the portal, and
all backing infrastructure - without installing the .NET SDK or pnpm on the host. This is the
deployment-oriented companion to the [`docker-compose.yml`](../docker-compose.yml) at the repository
root.

### Prerequisites

| Requirement                                      | Notes                                                                                           |
| ------------------------------------------------ | ----------------------------------------------------------------------------------------------- |
| **Docker Engine 24+ with the Compose v2 plugin** | `docker compose version` should print v2.x. Docker Desktop (Windows/macOS) bundles it.          |
| **~20 GB free disk**                             | For base images, the three built images, the downloaded models, and the persisted data volumes. |
| **An NVIDIA GPU (optional)**                     | Strongly recommended for usable local-LLM latency. See [GPU acceleration](#gpu-acceleration).   |

You do **not** need Node/pnpm or the .NET SDK on the host - the portal and both .NET apps are
compiled inside multi-stage image builds.

### Quick start

```bash
# 1. Configure secrets and the LAN hostname
cp .env.example .env            # PowerShell: Copy-Item .env.example .env
#    …then edit the secrets (and SENTIUM_HOSTNAME, default sentium.home.arpa) in .env

# 2. Build and start everything
docker compose up --build

# 3. Export this installation's root certificate, to trust on each device
docker compose cp caddy:/data/caddy/pki/authorities/local/root.crt ./sentium-root-ca.crt
```

Point the hostname at the host and trust the certificate on each device
([LAN access](#lan-access-https-on-every-device)), then open the portal at **https://sentium.home.arpa**.

> **First run takes a while.** Docker downloads base images, builds three images, and `models-init`
> downloads about 5 GB of model files. `sentium-web` starts once the default chat model is loaded and
> the embedding server is healthy (watch `docker compose logs -f models-init llm`).

### Step-by-step

#### 1. Configure `.env`

Copy the template and edit it:

```bash
cp .env.example .env            # PowerShell: Copy-Item .env.example .env
```

At minimum, change every value under **Secrets** to a unique random string. Generate one with:

- **bash / macOS / Linux:** `openssl rand -base64 32`
- **PowerShell (Windows):** `[Convert]::ToBase64String((1..32 | % { Get-Random -Max 256 }))`

See the [Configuration reference](#configuration-reference) for every variable.

#### 2. Choose the hostname

`SENTIUM_HOSTNAME` (default `sentium.home.arpa`) is the name every device uses to reach Sentium; the
`caddy` service issues the portal's certificate for it. `home.arpa` is reserved for home networks
(RFC 8375), so the name never collides with a real domain. To also use the portal on the host itself
as `https://localhost`, list both: `SENTIUM_HOSTNAME=sentium.home.arpa, localhost`.

#### 3. Build and start

```bash
docker compose up --build          # foreground, streams all logs
# or
docker compose up --build -d       # detached / background
```

On every start Sentium.Web applies any pending EF Core migrations of every module, and the one-shot
`models-init` container downloads the model files pinned in `infra/llm/models.lock`, verifying each
SHA-256 and resuming interrupted downloads. A checksum mismatch makes it exit non-zero, which keeps the inference servers down.

To stop:

```bash
docker compose down                # stop & remove containers, keep data volumes
```

#### 4. Reach it from your devices

Follow [LAN access](#lan-access-https-on-every-device): make the hostname resolve to the host, then
trust the installation's root certificate on each device.

### What gets started

#### Infrastructure

| Service       | Image                                                       | Host port(s)   | Purpose                                                                                                                                                                                                                         |
| ------------- | ----------------------------------------------------------- | -------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `postgres`    | `pgvector/pgvector:pg18-trixie` (pinned digest)             | 127.0.0.1:5432 | Relational data + RAG vectors (pgvector) - one `sentiumdb` database, one schema per module (`identity`, `registry`, `sentinel`, `codex`, `locus`, `tempus`, `praxis`, `mcp`; the Quartz scheduler keeps its tables in `praxis`) |
| `storage`     | `chrislusf/seaweedfs:4.54` (pinned digest)                  | -              | S3-compatible object storage (workspace files, sandbox artifacts & inventory attachments); see [Object storage](#object-storage)                                                                                                |
| `models-init` | `curlimages/curl:8.22.0` (pinned digest)                    | -              | One-shot: downloads and checksum-verifies the model files from `infra/llm/models.lock`                                                                                                                                          |
| `llm`         | `ghcr.io/ggml-org/llama.cpp:server-b11804` (pinned digest)  | -              | Chat models: `llama-server` in router mode, presets from `infra/llm/models.ini`                                                                                                                                                 |
| `embeddings`  | `ghcr.io/ggml-org/llama.cpp:server-b11804` (pinned digest)  | -              | The RAG embedding model (768 dimensions)                                                                                                                                                                                        |
| `whisper`     | `ghcr.io/ggml-org/whisper.cpp` (pinned digest)              | -              | Speech-to-text for push-to-talk (CPU); Whisper `base.en` from `infra/llm/models.lock`. Optional, see [Voice](#voice)                                                                                                            |
| `tts`         | `ghcr.io/remsky/kokoro-fastapi-cpu:v0.10.0` (pinned digest) | -              | Text-to-speech for spoken replies (CPU); the Kokoro model is part of the image. Optional, see [Voice](#voice)                                                                                                                   |

#### Application services

| Service       | Image / Dockerfile                     | Exposed via                         | Role                                                                                                      |
| ------------- | -------------------------------------- | ----------------------------------- | --------------------------------------------------------------------------------------------------------- |
| `caddy`       | `caddy:2.10.2-alpine`                  | **443** (HTTPS), 80 (redirect only) | TLS for `SENTIUM_HOSTNAME` from a per-installation CA (`infra/caddy/Caddyfile`); proxies to `sentium-web` |
| `sentium-web` | `src/hosts/Sentium.Web/Dockerfile`     | internal (HTTP 8080)                | The modular monolith: every module, the API, the login session and the built portal (non-root, no caps)   |
| `sandbox`     | `src/hosts/Sentium.Sandbox/Dockerfile` | internal                            | Stateless, hardened Docker code execution; reachable only from `sentium-web`                              |
| `backup`      | `src/hosts/Sentium.Backup/Dockerfile`  | internal                            | Nightly verified backups to `BACKUP_DESTINATION`; see [Backups](#backups)                                 |

#### Endpoints once healthy

| What                    | URL                       |
| ----------------------- | ------------------------- |
| **Portal** (start here) | https://sentium.home.arpa |

The model and speech servers publish no port: they sit on the internal `sentium-inference` network with
`sentium-web` as their only peer and no route to the internet (the models are downloaded beforehand by
`models-init`). Reach them through `docker compose exec`, as below.

### Verifying the installation

```bash
# All containers should be "running" (and healthy where a healthcheck is defined).
docker compose ps

# Watch the model download finish - sentium-web waits for it.
docker compose logs -f models-init      # ends with "All models ready."

# Both inference servers answer /health without a key (200 once their model is loaded).
docker compose exec embeddings curl -fsS http://localhost:8080/health

# Confirm the portal is reachable over trusted HTTPS (expects 401, since there is no session yet).
curl --cacert sentium-root-ca.crt https://sentium.home.arpa/api/identity/account/session
```

Then open **https://sentium.home.arpa**, register the first account (it becomes the Sovereign - do this right
after installing, before anyone else can reach the portal), and start a conversation. The Vigil page
inside the portal shows a live health view of every module, the sandbox and each infrastructure
dependency.

### Configuration reference

All configuration lives in `.env` (see [`.env.example`](../.env.example)). Compose injects these
values plus the connection strings and service-discovery keys that mirror what Aspire provides at
runtime.

| Variable                        | Default                | Description                                                                             |
| ------------------------------- | ---------------------- | --------------------------------------------------------------------------------------- |
| `POSTGRES_PASSWORD`             | `change-me-…`          | PostgreSQL `postgres` superuser password (used only by `db-init` and `backup`).         |
| `POSTGRES_APP_PASSWORD`         | `change-me-…`          | Password of `sentium_app`, the non-superuser role `sentium-web` connects as (required). |
| `INTERNAL_API_KEY`              | `change-me-…`          | Pre-shared `X-Internal-Token` from `sentium-web` to `sandbox` and `backup`.             |
| `SENTIUM_HOSTNAME`              | `sentium.home.arpa`    | LAN hostname the certificate is issued for; comma-separate several names.               |
| `HTTPS_PORT`                    | `443`                  | Host HTTPS port of `caddy` (the portal and the API).                                    |
| `HTTP_PORT`                     | `80`                   | Host HTTP port of `caddy`; it only redirects to HTTPS.                                  |
| `LLM_API_KEY`                   | `change-me-…`          | Bearer token the `llm` and `embeddings` servers require from `sentium-web`.             |
| `SENTIUM_MODEL`                 | `gemma-4-e4b`          | Default chat model: a section name in `infra/llm/models.ini`.                           |
| `SENTIUM_EMBEDDING_MODEL`       | `embeddinggemma-2`     | Names the embedding model; change it with the model so stored knowledge is re-embedded. |
| `HF_TOKEN`                      | _(empty)_              | Hugging Face token, only for models from gated repositories.                            |
| `SPEECH_TRANSCRIPTION_ENDPOINT` | `http://whisper:8080`  | Speech-to-text server. Set it to empty to switch push-to-talk off.                      |
| `SPEECH_SYNTHESIS_ENDPOINT`     | `http://tts:8880`      | Text-to-speech server. Set it to empty to switch spoken replies off.                    |
| `SANDBOX_JOBS_DIR`              | `/tmp/sentium-sandbox` | Per-job sandbox working directory - identical on host and inside the Sandbox container. |
| `STORAGE_ACCESS_KEY`            | _(required)_           | S3 access key of the `storage` service. Hex only (`openssl rand -hex 20`).              |
| `STORAGE_SECRET_KEY`            | _(required)_           | S3 secret key of the `storage` service. Hex only (`openssl rand -hex 32`).              |
| `BACKUP_DESTINATION`            | `./backups`            | Host directory for backup archives, typically a NAS mount. See [Backups](#backups).     |
| `BACKUP_TIME`                   | `03:00`                | Local time of the nightly backup, in `BACKUP_TIMEZONE`.                                 |
| `BACKUP_TIMEZONE`               | `UTC`                  | IANA time zone for `BACKUP_TIME` (for example `Europe/Sofia`).                          |
| `BACKUP_KEEP_DAILY`             | `7`                    | Days for which the newest backup is kept.                                               |
| `BACKUP_KEEP_WEEKLY`            | `4`                    | ISO weeks for which the newest backup is kept.                                          |
| `BACKUP_AGE_RECIPIENT`          | _(empty)_              | age public key to encrypt archives to. Empty leaves them unencrypted.                   |
| `BACKUP_ENDPOINT`               | `http://backup:8080`   | Where `sentium-web` finds the backup service. Empty turns backup monitoring off.        |
| `LOG_MAX_SIZE`                  | `10m`                  | Size at which a container's log file is rotated.                                        |
| `LOG_MAX_FILE`                  | `3`                    | Rotated log files kept per container; older ones are deleted.                           |

> **Changing the port?** With `HTTPS_PORT` other than 443, include it in the URL
> (`https://sentium.home.arpa:8443`); the port-80 redirect then points at the wrong port, so use the
> HTTPS URL directly. The portal is served from the same origin as the API, so there is no CORS origin
> or API base to keep in sync.

### Platform notes

#### Windows / WSL2

- Run Docker Desktop with the **WSL2 backend**.
- The code sandbox bind-mounts the host Docker socket and a job directory that must share an
  **identical path** on host and container (`SANDBOX_JOBS_DIR`). Point it at a path **inside your
  WSL2 distro** (the default `/tmp/sentium-sandbox` resolves correctly under the WSL2 backend).

#### macOS

Works with Docker Desktop out of the box with the CPU image. Linux containers get no GPU on macOS, so
expect slower responses; for Aspire, set `Llm:UseGpu=false`.

#### Container security

Both .NET images run as **root**. The **Sandbox** needs it to drive the host Docker socket; Sentium.Web
no longer reads a mounted certificate, but its image does not switch to the non-root `app` user yet.

The two privileged sidecars and the object store sit on their own internal networks (no internet route):
`sandbox` on `sentium-sandbox` with only `sentium-web`, `backup` on `sentium-backup` with only `sentium-web` and
`postgres`, and `storage` on `sentium-storage` with only `sentium-web`, `sandbox` and `backup`. No other container
(the inference servers, speech, SearXNG, Caddy) can reach them. `storage` publishes no port: only its S3 API
checks credentials, its internal SeaweedFS ports do not.

### Voice

The Companion (the animated character in the sidebar) can listen and speak. Hold the microphone button in
the assistant or in the Companion's quick chat to talk; the reply to a spoken message is read aloud. Each
user turns this on or off, and picks a voice and speaking rate, under **Settings → Companion & voice**.

- Audio never leaves the home server. The browser sends a recording to Sentium.Web, which passes it to the
  `whisper` container and returns only the transcript; the recording is not stored or logged. Replies are
  synthesised by the `tts` container.
- Both containers run on the CPU, so they never take GPU memory from the chat model. Neither is published
  on the host in Compose.
- The microphone needs a secure context: `https://` (see [LAN access](#lan-access-https-on-every-device)) or `localhost`.
- Speech is optional. While a speech container is down the portal hides the matching voice controls and
  the Companion keeps animating silently. To run without speech at all:
  - **Compose**: set `SPEECH_TRANSCRIPTION_ENDPOINT=` and `SPEECH_SYNTHESIS_ENDPOINT=` (empty) in `.env`
    and start with `docker compose up -d --scale whisper=0 --scale tts=0`.
  - **Aspire**: `dotnet user-secrets set "Speech:Enabled" "false"` in the AppHost project.
- The first version targets English (Whisper `base.en`); other languages are untested.

---

## LAN access: HTTPS on every device

The Compose stack serves the portal at `https://<SENTIUM_HOSTNAME>` to every device on your network.
Browsers allow installing the portal as an app and using the microphone only over HTTPS when the host
is not `localhost`, so this is the supported way to use Sentium from phones and other PCs.

The `caddy` service creates a **certificate authority for this installation** on first start, issues the
portal's certificate from it and renews it automatically. The CA's private keys stay in the
`caddy-data` volume and never leave the host; devices only receive the public root certificate. Each
device needs two things: the hostname must resolve to the host, and the root certificate must be
trusted.

> Sentium is not meant to face the internet. To use it away from home, connect to your home network
> through a VPN of your choice (for example WireGuard or Tailscale); the same hostname and certificate
> then work unchanged.

### 1. Make the hostname resolve

Give the host a fixed LAN address first (a DHCP reservation on your router), then either:

- **Router DNS (recommended, works for every device including phones).** Add a local DNS record mapping
  `sentium.home.arpa` to the host's address. Most routers call this "local DNS", "static DNS" or
  "hostnames"; Pi-hole, AdGuard Home and OpenWrt have the same option.
- **Hosts file (per device).** Add a line such as `192.168.1.20  sentium.home.arpa`:
  - Windows: `C:\Windows\System32\drivers\etc\hosts` (edit as Administrator)
  - Linux / macOS: `/etc/hosts`
  - Android cannot edit its hosts file without root, so phones need the router DNS entry.

On the host itself, `127.0.0.1  sentium.home.arpa` in the hosts file works too.

A device that bypasses your router's DNS cannot resolve the name: on Android, set
**Settings → Network & internet → Private DNS** to _Automatic_ or _Off_, not a named provider.

Make sure the host's firewall allows inbound TCP 443 (and 80 for the redirect).

### 2. Export the root certificate

After the stack has started once:

```bash
docker compose cp caddy:/data/caddy/pki/authorities/local/root.crt ./sentium-root-ca.crt

# Note the fingerprint; compare it on each device before trusting the file.
openssl x509 -in sentium-root-ca.crt -noout -fingerprint -sha256
```

The file is public and safe to copy to devices (USB, a file share, a message to yourself). Don't serve
it over plain HTTP on the network: whoever can tamper with that download could hand out their own CA
instead.

### 3. Trust the root certificate

**Windows** (Edge, Chrome and Firefox use the Windows store):

```powershell
# In an elevated PowerShell
Import-Certificate -FilePath .\sentium-root-ca.crt -CertStoreLocation Cert:\LocalMachine\Root
```

Or double-click the file → **Install Certificate** → **Local Machine** → **Place all certificates in the
following store** → **Trusted Root Certification Authorities**. Restart the browser.

**Android** (Android 11+; menu names vary by vendor):

1. Copy `sentium-root-ca.crt` to the phone.
2. **Settings → Security & privacy → More security settings → Encryption & credentials → Install a
   certificate → CA certificate**, accept the warning, and pick the file.
3. Chrome and other Chromium browsers trust it immediately. Firefox for Android needs **Settings →
   About Firefox**, tap the logo five times, then **Settings → Secret settings → Use third party CA
   certificates**.

**Linux** (system store, used by curl and most tools):

```bash
# Debian / Ubuntu
sudo cp sentium-root-ca.crt /usr/local/share/ca-certificates/sentium-root-ca.crt
sudo update-ca-certificates

# Fedora / RHEL
sudo cp sentium-root-ca.crt /etc/pki/ca-trust/source/anchors/
sudo update-ca-trust
```

Chrome and Firefox on Linux keep their own certificate lists:

- **Chrome:** **Settings → Privacy and security → Security → Manage certificates → Custom → Installed by
  you → Import**, or from a shell (needs `libnss3-tools`):
  `certutil -d sql:$HOME/.pki/nssdb -A -t "C,," -n "Sentium Local CA" -i sentium-root-ca.crt`
- **Firefox:** **Settings → Privacy & Security → Certificates → View Certificates → Authorities →
  Import**, and tick _Trust this CA to identify websites_.

**macOS / iOS:** open the file; on macOS set it to _Always Trust_ in Keychain Access, on iOS install the
profile and then enable it under **Settings → General → About → Certificate Trust Settings**.

### 4. Check it

Open `https://sentium.home.arpa` on the device: it loads with no certificate warning. The portal's own
certificate is short-lived and renewed by Caddy in the background; only the root (valid for ten years)
is installed on devices.

### Changing the hostname or replacing the CA

- **New hostname:** change `SENTIUM_HOSTNAME` and run `docker compose up -d caddy`. The CA stays the
  same, so devices keep trusting it; only DNS needs updating.
- **New CA** (for example if the host was compromised): `docker compose down`, delete the `caddy-data`
  volume (`docker volume rm sentium_caddy-data`), start again, then re-export the root and replace it on
  every device (remove the old "Sentium Local CA" entry first).

---

## Sentium Satelles: household PCs

Sentium Satelles is a small desktop app (Windows, macOS, Linux) that lives in the notification area or menu bar.
Paired with your account, it reports the PC's health (CPU, memory, disks, uptime) to Vigil and shows your
Notifications as system notifications, even with the portal closed. The server can never make the PC do anything
else.

### Build the app

It is a [Tauri 2](https://tauri.app) app in `src/clients/sentium-satelles`. Build it on the platform you want it for,
with [Rust](https://rustup.rs) installed (on Linux also the
[Tauri system packages](https://tauri.app/start/prerequisites/#linux)). The Tauri CLI comes from crates.io, like the
rest of the app, so no Node.js is needed:

```bash
cargo install tauri-cli --version 2.12.4 --locked   # once
cd src/clients/sentium-satelles
cargo tauri build
```

The output is in `src-tauri/target/release/bundle/`:

| Platform | Output                                          | Notes                                                                            |
| -------- | ----------------------------------------------- | -------------------------------------------------------------------------------- |
| Windows  | `nsis/Sentium Satelles_<version>_x64-setup.exe` | Per-user install, no admin rights.                                               |
| macOS    | `macos/Sentium Satelles.app`, `dmg/…`           | Lives in the menu bar, no Dock icon.                                             |
| Linux    | `deb/…`, `appimage/…`                           | The tray icon needs an AppIndicator host (on GNOME, the AppIndicator extension). |

On Windows, use the installer rather than the bare `.exe`: Windows only shows notifications for apps registered
through a Start menu shortcut, which the installer creates.

### First run: unsigned app warnings

The builds are not code-signed.

- **Windows:** SmartScreen shows **"Windows protected your PC"**. Click **More info**, check the name, then
  **Run anyway**.
- **macOS:** Gatekeeper refuses the app on first open. Right-click it, choose **Open**, then **Open** again (or allow it
  under **System Settings → Privacy & Security**).

### Pair the PC

1. The PC must trust the server's certificate first (see
   [Trust the root certificate](#3-trust-the-root-certificate)). Sentium Satelles uses the operating system's own trust
   store and has no switch to ignore certificate errors. Against a server on the same PC, `http://localhost:<port>`
   also works.
2. In the portal, open **Profile → My devices → Pair a device**. It shows the server address and a code that
   is valid for 10 minutes and works once.
3. In Sentium Satelles's window, enter the server address and the code, then **Pair**. Within one report interval
   the PC shows **Online** in the **Devices** group on the Vigil page.

Each OS account on a PC is its own device, paired by its own user. A user can pair up to 10 devices.

### Using it

- The tray menu shows the connection state and unread count, and has **Open Sentium**, **Start at sign-in**,
  **Unpair** and **Exit**. Closing the window only hides it.
- Clicking a notification opens its page in the default browser. Links that do not point at the paired server
  open the Inbox instead.
- A PC that was asleep or switched off shows **Offline** with its last-seen time. Notifications it missed are not
  replayed; the unread dot on the icon catches up instead.
- A disk above 90% for three reports in a row sends its owner one `device.disk` notification.
- The report interval is the **Device report interval** setting under **Settings → Monitoring**.
- The device token is kept in the OS credential store (Windows Credential Manager, macOS Keychain, the Secret
  Service on Linux); the server address is in the app's local data folder.

### Unpairing

Unpair from the tray menu, or remove the device under **My devices** in the portal (a Sovereign can remove
anyone's). Either way the token stops working at once and Satelles returns to "not paired" within one report
interval.

---

## Method C - Front-end only

If the backend is already running (via Method A or B), you can run the portal on its own with the
Vite dev server - useful for UI work with hot reload:

```bash
cd src/clients/sentium-portal
pnpm install
pnpm dev            # Vite dev server on http://localhost:5173
```

The Vite dev server proxies `/api` to Sentium.Web, so the browser stays on one origin. Point
it at a running instance with the `API_PROXY_TARGET` environment variable (default
`https://localhost:7254`, the `https` launch profile of Sentium.Web; use `https://sentium.home.arpa`
for a Compose stack). Aspire sets it for you.

---

## GPU acceleration

Local inference is slow on CPU. To use an NVIDIA GPU you need the
[NVIDIA Container Toolkit](https://docs.nvidia.com/datacenter/cloud-native/container-toolkit/latest/install-guide.html)
installed on the host.

- **Aspire (Method A):** the CUDA build of llama-server (`server-cuda-b11804`, CUDA 12) runs **by
  default** with `--gpus all`. On a host without an NVIDIA GPU, switch to the CPU build:

  ```bash
  cd src/aspire/Sentium.AppHost
  dotnet user-secrets set "Llm:UseGpu" "false"
  ```

- **Compose (Method B):** GPU is **opt-in** so the stack still starts on GPU-less hosts. Add the
  [`docker-compose.gpu.yml`](../docker-compose.gpu.yml) override, which swaps in the CUDA image and
  reserves the GPU:

  ```bash
  docker compose -f docker-compose.yml -f docker-compose.gpu.yml up -d
  ```

Layers that do not fit in free VRAM stay on the CPU automatically (llama-server's `--fit` is on by
default), so smaller GPUs still help. Both methods run the same models with the same settings: flash
attention, a q8_0 KV cache, and 2 parallel slots of 16k tokens for the chat model (see
`infra/llm/models.ini`).

---

## Managing models

Which models exist is deployment configuration, not a runtime setting: the portal's **Models** page
shows each declared chat model with its status and lets a Sovereign **load** it ahead of its first
request or **unload** it to free GPU memory, but it cannot download or delete models.

- **[`infra/llm/models.lock`](../infra/llm/models.lock)** pins every model file: SHA-256, file name,
  and a Hugging Face download URL fixed to a commit revision. `models-init` downloads and verifies it.
- **[`infra/llm/models.ini`](../infra/llm/models.ini)** declares the chat models for the `llm` router.
  The section name is the model id agents, settings and the portal use; keys are `llama-server`
  arguments (`ctx-size`, `parallel`, ...).

**Add a chat model:** add its file to `models.lock` (take the SHA-256 from
`https://huggingface.co/api/models/<repo>/tree/<revision>`), add a `[model-id]` section with
`model = /models/<file>` to `models.ini`, and restart the stack (`models-init` downloads the file, the
router picks up the preset). Without `load-on-startup = true` the model loads on its first request.

**Change the embedding model:** update `models.lock`, the embeddings server's `--model` argument (in the
AppHost and `docker-compose.yml`), and `SENTIUM_EMBEDDING_MODEL` / `Rag:EmbeddingModelName`. It must
produce 768-dimensional vectors. On the next start Sentium.Web re-embeds every stored knowledge chunk
with the new model in the background; search quality is reduced until it finishes.

**Upgrade llama.cpp:** change the image tag and digest in `docker-compose.yml`,
`docker-compose.gpu.yml` and the AppHost's `LlamaConfig`, together. Re-check tool calling, thinking
output and embeddings against the new build before rolling it out.

---

## Day-two operations (Compose)

```bash
# Tail logs for one service (or all)
docker compose logs -f sentium-web
docker compose logs -f

# Rebuild after pulling new code
docker compose up --build -d

# Stop containers, keep data
docker compose down

# Full reset - delete ALL persisted data (databases, vectors, blobs, downloaded models, the CA).
# Archives in BACKUP_DESTINATION are a host directory and survive it.
docker compose down -v

# Fetch newly added models without a full reset (see Managing models)
docker compose up -d models-init && docker compose restart llm embeddings
```

Persisted state lives in named volumes: `postgres-data`, `storage-data`,
`web-dataprotection`, `caddy-data` (the installation's certificate authority) and `sentium-llm-models`
(the verified model files, shared with the Aspire AppHost). They survive `docker compose down` and are
only removed by `down -v`, which also deletes the downloaded models and creates a **new CA** on the next
start - every device then has to trust the new root certificate.

### Object storage

Files live in the `storage` service: SeaweedFS in single-process mode, speaking the S3 API on port 8333 inside
`sentium-storage` (see [ADR 0005](adr/0005-seaweedfs-replaces-azurite-behind-an-s3-object-store.md)). There are
three buckets, created on first write: `workspace-storage`, `sandbox-artifacts` and `locus-attachments`.

- **Health.** Compose waits for `/healthz` before starting `sentium-web`, `sandbox` and `backup`. Sentium.Web's
  `/health` includes an `object-storage` check that signs a real request, and Vigil has an `Object storage` target.
  By hand: `docker compose exec storage wget -qO- http://127.0.0.1:8333/healthz`.
- **Credentials.** `STORAGE_ACCESS_KEY` and `STORAGE_SECRET_KEY` in `.env` are the only identity. To rotate them,
  change both and run `docker compose up -d`; stored objects are unaffected and the old key stops working.
- **Backups.** The [backup service](#backups) copies every object through the S3 API. Do not copy the
  `storage-data` volume while it is running; SeaweedFS's index and data files can disagree mid-write.
- **Disk.** Deleted objects are reclaimed by SeaweedFS's vacuum (every 14 minutes once a volume is 30% garbage),
  so disk usage drops with a delay.
- **Upgrading SeaweedFS.** Change the digest in `docker-compose.yml`, `StorageConfig` (Aspire) and
  `e2e/compose.e2e.yaml` together, and run `dotnet test --project tests/Sentium.Tests.Integration --filter-class "*.ObjectStoreContractTests"`.

---

## Accounts and data retention

**The first account is the Sovereign.** On a fresh installation the login page offers **Register**; the first account
registered becomes the household's Sovereign (administrator). After that, registration is **closed**: the page only
offers sign-in. To let someone join, a Sovereign opens **Settings → Access → Open registration**, the person registers
(as a Member), and the Sovereign closes it again. A Sovereign grants the Sovereign role to others on the **Users** page.

An existing installation upgraded to this version keeps its accounts and has registration closed until a Sovereign
opens it.

**Passwords.** Everyone changes their own password under **Profile → Sign-in & security**, which also signs them out
of their other browsers (paired Satelles devices keep working; remove them on the same page). A Sovereign resets a
forgotten password or lifts a lockout (five wrong passwords lock an account for five minutes) from the **Users** page;
the account is signed out everywhere. If the only Sovereign has forgotten their password, reset it from the host:

```bash
docker compose exec sentium-web dotnet Sentium.Web.dll reset-password <username>
```

It prints a new generated password once; sign in with it and change it on the Profile page.

**Deleting an account** (Users page, Sovereign only) deletes the user's data in every module - conversations,
workspaces and files, knowledge, learnings, agents, skills, workflows and runs, sandbox history and artifacts, timeline,
notifications and personal settings - and unschedules their scheduled jobs.

**Retention.** History that grows with every agent action is pruned daily:

| Setting (environment variable)        | Default | What                                                                 |
| ------------------------------------- | ------- | -------------------------------------------------------------------- |
| `Sentinel__AuditRetentionDays`        | 180     | Sentinel policy-decision audit records                               |
| `Praxis__ExecutionLogRetentionDays`   | 90      | Sandbox execution history (code, file context, output and artifacts) |
| `Praxis__WorkflowRunRetentionDays`    | 180     | Workflow run history                                                 |
| `Praxis__UnusedLearningRetentionDays` | 0 (off) | Agent learnings no agent has recalled for this many days             |
| `Nuntius__RetentionDays`              | 90      | Notifications                                                        |
| `Vigil__IncidentRetentionDays`        | 365     | Resolved Vigil incidents (open ones are kept)                        |

Conversations, knowledge, memories and the timeline are your content and are never expired. The Knowledge Base page
shows how often each learning was recalled, so unused ones can also be deleted by hand.

**Disk space.** Vigil watches the disks the server sees (under Compose, the disk holding Docker's data, where the
database, object storage and logs live). It opens a warning incident at `Vigil__Disk__WarningPercent` (default 90) and
a critical one at `Vigil__Disk__CriticalPercent` (default 95), and notifies the Sovereigns. Backups in
`BACKUP_DESTINATION` on another disk are not covered; the Backups panel reports a failed run.

---

## Offline library (Orbis)

Orbis keeps a copy of world knowledge on your own disk: Wikipedia and its sister projects, Stack Exchange,
Project Gutenberg, DevDocs and anything else published as a [Kiwix](https://kiwix.org) ZIM file, plus offline
world maps. Once the books are on disk, everything works without internet: the portal's Library page (search
and reader), the Map page, and the assistants' `library_search`, `library_read` and `library_find_place` tools.
Internet is only needed to browse the Kiwix catalog, download books and update them.

### Switching it on

The setup wizard has an **Offline library** switch on its Features step. By hand, add the overlay to
`COMPOSE_FILE` in `.env` and choose where the books go:

```bash
COMPOSE_FILE=docker-compose.yml:docker-compose.orbis.yml
ORBIS_LIBRARY_DIR=/mnt/data/orbis   # optional; without it the books live in the orbis-library Docker volume
```

`docker compose up -d` then starts `orbis-init` (a one-shot that prepares the folder and hands it to
`sentium-web`'s user, uid 1654) and `kiwix-serve` (pinned by digest, on the internal `sentium-orbis` network
with no published port). The browser never talks to kiwix-serve: Sentium.Web proxies the article pages behind
the normal sign-in, with scripts switched off.

Under Aspire (Method A) the library is on by default, kept in `.orbis/` at the repository root; set
`Orbis__Enabled=false` (or user secrets) to run without it.

### How much disk it needs

Approximate English sizes ("maxi" includes pictures, "nopic" leaves them out):

| Book                                           | Size     |
| ---------------------------------------------- | -------- |
| Wikipedia, maxi                                | ~110 GB  |
| Wikipedia, nopic                               | ~50 GB   |
| Wiktionary, Wikibooks, Wikisource, Wikivoyage  | ~40 GB   |
| Stack Overflow + selected Stack Exchange sites | ~100 GB  |
| Project Gutenberg                              | ~70 GB   |
| DevDocs, iFixit, WikiMed (medicine)            | ~15 GB   |
| World map (Protomaps planet `.pmtiles`)        | ~120 GB  |

Plan for 1 TB or more if you want most of it: an update downloads next to the build it replaces, and the old one
is deleted only after the new one is verified. Vigil warns when less than 20 GB is free on the library disk.

### Adding books

- **From the catalog:** Library → **Manage books** → **Catalog** (Sovereigns only). Filter by language and
  category, then **Download**. Downloads run one at a time, resume after interruptions and restarts, and are
  checked against the SHA-256 the Kiwix mirrors publish before the file is added. Progress shows live on the
  **Downloads** tab; you can pause, resume and cancel.
- **By hand:** copy `.zim` files into the `books/` folder of the library (from library.kiwix.org, or from a USB
  drive during an outage). They are picked up by the next scan (every 10 minutes, or **Rescan books**) and
  shown as "checking" until their built-in checksum has been verified (minutes for a large book); a file that
  fails is never served. Files copied in by hand must be readable by uid 1001 (`chmod a+r`), the user
  kiwix-serve runs as. Prefer the catalog: its downloads are also checked against the checksum Kiwix publishes.

To remove a book, use **Delete** on its card under **Manage books** → **Installed**: the file and its search
index are deleted, and an older build of the same book, if one is on disk, is served instead.

Of two builds of the same book (for example `wikipedia_en_all_maxi_2026-05.zim` and `..._2026-11.zim`) only the
newest is served; links in answers use the dateless name (`wikipedia_en_all_maxi`), so they survive updates.

### Search by meaning

Besides kiwix's own full-text search, Orbis builds a semantic index of each book's article intros with the
local embedding model (one vector per article, ~10–20 GB for a full Wikipedia). It runs in the background after
a book is added; the book card shows its progress. A full Wikipedia takes hours with a GPU and days on a CPU;
keyword search works from the start. An update of a book only embeds the intros that changed. ZIM files built
before about 2021 (xz-compressed) are served and searched by keyword, but not indexed by meaning.

### Maps

Copy a [Protomaps](https://protomaps.com) basemap into the library's `maps/` folder: the whole planet from
`build.protomaps.com`, or a region cut with the `pmtiles` tool, which only downloads the part it needs:

```bash
docker run --rm -v /mnt/data/orbis/maps:/out protomaps/go-pmtiles:v1.31.2 \
  extract https://build.protomaps.com/20261127.pmtiles /out/bulgaria.pmtiles --bbox=22.3,41.2,28.7,44.3
```

The Map page draws it with Sentium's own renderer (no map library, no fonts or icons to fetch) and places every
library article that has coordinates on it. Within a minute of a map arriving, Orbis reads the names of its places
(countries, regions, cities, towns, villages and neighbourhoods) so the Map page's **Find a place** box finds them by
their local or English name (София or Sofia). A country takes seconds; the planet build takes a while, in the
background. Replacing a map file reads it again; removing it removes its names.

### Updates and integrity checks

Orbis never goes online on its own. To update, open **Manage books** → **Installed** and press **Check for
updates** while online: it refreshes the Kiwix catalog, and every book with a newer build gets an **Update**
button. The update downloads next to the current build and replaces it once its checksum matches.

Settings → **Offline library** (Sovereigns):

- **Offline library on**: switch the whole library off (pages, search, the assistants' library tools, scans,
  downloads, indexing and checks) without touching the books on disk; a running download resumes later from
  where it stopped. The Library and Map links leave the sidebar while it is off.
- **Verify books every**: how often each book's built-in checksum is verified (default monthly). A book that fails
  is taken out of service and the Sovereigns are notified; this never needs the internet.
- **Download speed limit** and **Keep previous versions** (older builds left on disk after an update).

### Backing the library up

The nightly backup keeps the library's catalogue (which books, their versions and checksums) but not the books,
and not the semantic index or the map place names, which are rebuilt from the books and maps after a restore. The books can always be downloaded
again, except during the outage you keep them for: mirror the library folder to a second disk, for example

```bash
rsync -a --delete /mnt/data/orbis/ /mnt/external/orbis/
```

and keep a smaller set (WikiMed, a "nopic" Wikipedia) on a phone or laptop with the Kiwix app, since the server
needs power too.

---

## Backups

The `backup` service writes one verified archive of everything needed to rebuild the installation on a new
machine every night, prunes old archives, and reports to Vigil. It is a separate container so that
`sentium-web` never holds the database superuser tools, and it keeps running while `sentium-web` is down.
The Aspire AppHost runs it too (see [What gets started](#what-gets-started)); everything below describes the
Compose installation.

### What a backup contains

| Part                 | Source                                                           | Why                                                      |
| -------------------- | ---------------------------------------------------------------- | -------------------------------------------------------- |
| Database             | `pg_dump -Fc` of `sentiumdb`: every module schema, Quartz tables | All application state and schedules                      |
| Blobs                | Every bucket of the object store, copied through the S3 API      | Inventory photos, workspace files, sandbox artifacts     |
| Data-protection keys | The `web-dataprotection` volume                                  | Sign-in cookies and MCP server secrets encrypted at rest |
| Manifest             | Generated                                                        | Sentium version, time, and the size and SHA-256 per part |

Not included: the model files (`models-init` downloads and verifies them again), your `.env`
file, and the `caddy-data` volume with the installation's certificate authority. **Keep a copy of `.env`
somewhere safe**: the restored database needs the `POSTGRES_PASSWORD` and the other secrets you started with.
Without the old CA, a restored installation creates a new one and every device must trust the new root
certificate ([LAN access](#lan-access-https-on-every-device)).

The database dump is consistent while Sentium is in use. A file uploaded during the run may be missing from
that night's archive; the next one picks it up.

### Choosing the destination

Point `BACKUP_DESTINATION` in `.env` at a directory on another disk, ideally a NAS share the host mounts at
boot (`/etc/fstab`). Then create the marker file once:

```bash
sudo mkdir -p /mnt/nas/sentium-backups
sudo touch /mnt/nas/sentium-backups/.sentium-backups
docker compose up -d backup
```

The service refuses to write to a destination without `.sentium-backups`. When the share is not mounted, the
empty mount point has no marker, so the run fails and Vigil raises an incident, instead of backups silently
filling the local disk.

Plan for about `BACKUP_KEEP_DAILY + BACKUP_KEEP_WEEKLY` archives (11 by default), each roughly the size of
the database dump plus all blobs.

Archives are named `sentium-<UTC time>.tar` (`.tar.age` when encrypted). A run writes a hidden
`.sentium-….partial` file, verifies it (every checksum against the manifest, and a clean `pg_restore --list`),
and only then renames it. A file with the final name is therefore always a complete, verified backup.
Retention keeps the newest backup of each of the last 7 days and of each of the last 4 ISO weeks, and never
deletes the newest backup. `status.json` next to the archives records the last run.

### Encrypting archives

Encryption is off by default. To turn it on, create an [age](https://age-encryption.org) key pair **on
another machine** and give the backup service only the public key:

```bash
age-keygen -o sentium-backup.key        # prints "Public key: age1..."
# then in .env on the Sentium host:
#   BACKUP_AGE_RECIPIENT=age1...
docker compose up -d backup
```

Keep `sentium-backup.key` off the Sentium host, for example in a password manager. Losing it makes every
encrypted archive unreadable. Archives are verified before they are encrypted.

### Checking on backups

- **System → Backups** (Sovereigns only) lists the archives with their sizes, the last result and the next
  run, and has **Back up now**.
- **Vigil** has a `Backup` target. It turns unhealthy when the newest verified backup is older than 36 hours
  (`Backup__MaxAgeHours` on `sentium-web`), when the last run failed, or when the destination is not mounted.
  The incident notifies every Sovereign as `system.backup`.
- `docker compose logs backup` shows each run.

### Restoring

A restore is all or nothing. The archive is decrypted and every part checked against the manifest before
anything is written, and an archive made by a newer Sentium version is refused (update the installation
first). It restores into an empty installation; `--replace` discards the current data instead.

1. Put the code and your `.env` on the machine, and stop the application if it is running:
   ```bash
   docker compose stop sentium-web sandbox backup caddy
   ```
2. On a new machine or after a disk failure the volumes are already empty. To restore over an existing
   installation, either wipe it with `docker compose down -v` (this also deletes the downloaded models and
   the CA) or pass `--replace` in the next step.
3. Run the restore from a Linux, macOS or WSL shell:
   ```bash
   infra/backup/restore.sh /mnt/nas/sentium-backups/sentium-20261115T030000Z.tar
   # encrypted archives need the identity file:
   infra/backup/restore.sh /mnt/nas/sentium-backups/sentium-20261115T030000Z.tar.age --identity ~/sentium-backup.key
   ```
   It starts `postgres` and `storage`, restores the database in a single transaction, then the blobs and the
   keys. If the files fail after the database succeeded, run it again with `--replace`.
4. Start the stack with `docker compose up -d`. Sentium.Web applies any newer database migrations on startup.

To check an archive without restoring it:

```bash
docker compose --profile restore run --rm -v /mnt/nas/sentium-backups:/a:ro backup-restore verify /a/sentium-20261115T030000Z.tar
```

**Without the data-protection keys** everything else still restores, but everyone has to sign in again, and
the headers and environment values of MCP servers can no longer be decrypted: re-enter them under
AI & automation → MCP servers. Paired Devices keep working, because their tokens are stored hashed in the
database.

### Restore drill

A backup is only as good as the last restore that worked. Run this drill after installing and after major
upgrades, on a spare machine or in a separate copy of the installation directory with its own `.env` and
`BACKUP_DESTINATION`:

1. Sign in, add an inventory item with a photo, a timeline entry and a schedule.
2. Open **System → Backups**, select **Back up now**, and wait for the new archive to appear.
3. Run `docker compose down -v`. The destination is kept.
4. Run `infra/backup/restore.sh <the new archive>`, then `docker compose up -d`.
5. Sign in with the same password. Open the item and download its photo, then check the timeline entry, the
   schedule and the MCP server configuration.

---

## Troubleshooting

### Building from source

**`dotnet restore` fails with `NU1901`-`NU1904` (a known vulnerability).**
NuGet audit checks every package in the graph, transitive ones included, and warnings are errors. Bump the
package in `Directory.Packages.props` to a fixed version; for a transitive package, add or raise its pin in the
"Transitive pins" group there. Then run `dotnet restore Sentium.slnx --force-evaluate` and commit the changed
`packages.lock.json` files. Don't suppress an advisory without a written reason.

**`dotnet restore --locked-mode` fails with `NU1004`.**
A project's package references no longer match its `packages.lock.json`. Run
`dotnet restore Sentium.slnx --force-evaluate` and commit the lock files together with the change that caused it.

### Aspire (Method A)

**The dashboard or a service fails with a TLS / certificate error.**
Run `dotnet dev-certs https --trust` (then restart). On Linux you may need to trust the cert in your
browser manually.

**Startup hangs waiting on a resource / a service never goes green.**
Open the dashboard and check the resource's logs. The most common cause on first run is the model
download (`models-init`, about 5 GB) - the inference servers and Sentium.Web wait until it finishes.
If `models-init` exits with an error, a file failed its checksum or could not be downloaded.

**`llm` or `embeddings` fails to start with a GPU error.**
The host has no usable NVIDIA GPU or container toolkit. Set `Llm:UseGpu=false` (see
[GPU acceleration](#gpu-acceleration)).

**A service errors that a parameter has no value.**
Provide the `internal-api-key` parameter via the dashboard prompt or `dotnet user-secrets` (see
[Method A, step 2](#2-provide-the-secret-parameter-first-run)).

### Docker Compose (Method B)

**Other devices time out, but the portal works on the host itself (Windows).**
When Docker Desktop first starts, Windows asks whether to allow `com.docker.backend` through the firewall; dismissing
that prompt creates inbound **block** rules for it, and a block rule overrides any allow rule. In PowerShell as
Administrator, check and disable them, then allow the two ports Sentium publishes on Private networks only:

```powershell
Get-NetFirewallApplicationFilter | Where-Object Program -match 'com.docker.backend' |
  Get-NetFirewallRule | Where-Object { $_.Direction -eq 'Inbound' -and $_.Action -eq 'Block' } |
  Disable-NetFirewallRule
New-NetFirewallRule -DisplayName "Sentium HTTP/HTTPS" -Direction Inbound -Protocol TCP -LocalPort 80,443 -Action Allow -Profile Private
```

Make sure the network itself is set to Private. Test from the other device with
`Test-NetConnection <hostname> -Port 443`; `ping` is blocked by Windows by default and proves nothing.

**The build fails during `pnpm install` with `ERR_PNPM_LOCKFILE_CONFIG_MISMATCH`.**
Make sure you are on a current checkout - the frontend Dockerfiles must copy each package's
`pnpm-workspace.yaml` (which carries the pnpm `overrides`) alongside `package.json` and
`pnpm-lock.yaml` before the frozen install. This is already handled in the committed Dockerfiles.

**Browser warns the certificate is not trusted.**
The device does not trust this installation's root certificate yet, or trusts an older one (after
`down -v` or a deleted `caddy-data` volume the CA is new). Re-export it and follow
[Trust the root certificate](#3-trust-the-root-certificate). On Linux, Chrome and Firefox keep their own
lists.

**The site can't be reached, or the certificate is for a different name.**
The hostname does not resolve to the host, or you are browsing to a name that is not in
`SENTIUM_HOSTNAME` (an IP address included). Check with `nslookup sentium.home.arpa` from the device and
see [Make the hostname resolve](#1-make-the-hostname-resolve).

**`caddy` fails to start with "address already in use".**
Something on the host already listens on port 80 or 443. Change `HTTP_PORT` / `HTTPS_PORT` in `.env`.

**`sentium-web` does not start / waits on `llm` or `embeddings`.**
The models are still downloading or loading. Watch `docker compose logs -f models-init llm` until
`models-init` prints `All models ready.` and the router reports the model loaded. If `models-init`
fails with `FAILED`, the download was interrupted repeatedly or a checksum did not match; re-run it.

**Agent chat fails with "model ... not found".**
The model id is not declared in `infra/llm/models.ini`. Check `SENTIUM_MODEL` and the agent's model.

**`sentium-web` restarts repeatedly / can't connect to PostgreSQL.**
`sentium-web` waits for the PostgreSQL healthcheck. If `postgres` never goes healthy, check
`docker compose logs postgres` - the most common cause is an empty `POSTGRES_PASSWORD` in `.env`.

**Sandbox code execution fails.**
Verify the host Docker socket is mounted and `SANDBOX_JOBS_DIR` resolves to the same absolute path on
host and container. On Windows, that path must live inside your WSL2 distro. `sentium-web` calls the
Sandbox with `INTERNAL_API_KEY`: if it is empty or the two containers disagree, the Sandbox answers 401.
A run Sentinel denies is not an error: it shows as **Denied** in the execution history.

**Port already in use.**
Change the offending `*_PORT` value in `.env`.

---

## Aspire vs. Compose parity

Both full-stack methods are functionally equivalent. The intentional differences are:

| Aspect            | Aspire AppHost                                         | Docker Compose                                                                                              |
| ----------------- | ------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------- |
| TLS / auth cookie | Handled by the Aspire HTTPS dev pipeline (`localhost`) | Caddy terminates TLS for the LAN hostname with a per-installation CA; Sentium.Web runs plain HTTP behind it |
| Model readiness   | Startup **blocks** until models are ready (`WaitFor`)  | Same, via `depends_on: service_healthy` on `llm` and `embeddings`                                           |
| GPU               | CUDA by default (`Llm:UseGpu=false` for CPU)           | Opt-in (`docker-compose.gpu.yml`) so the stack starts on GPU-less hosts                                     |
| Inference API key | Generated by Aspire (`llm-api-key` user secret)        | `LLM_API_KEY` in `.env`                                                                                     |
| Observability     | Aspire dashboard                                       | `docker compose logs`                                                                                       |
| Runtime user      | Apps run as the host developer (`dotnet run`)          | Both .NET images run as root (the Sandbox drives the host Docker socket)                                    |
| Backups           | Sidecar to `backups/` in the repo; no key ring in it   | The `backup` service to `BACKUP_DESTINATION`; see [Backups](#backups)                                       |

Everything else - Sentium.Web and its six modules, the separate Sandbox, the single PostgreSQL
database (with pgvector), the SeaweedFS object store, the `X-Internal-Token` security model, per-user data isolation, the Sentinel PDP, the
pinned llama.cpp build, and the default `gemma-4-e4b` / `embeddinggemma-2` models - matches between the two setups exactly.
