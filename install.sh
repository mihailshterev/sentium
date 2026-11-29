#!/usr/bin/env bash
# Sentium installer: the one file a production install needs (Linux, macOS, or Git Bash/WSL on Windows).
#
#   curl -fsSL https://raw.githubusercontent.com/mihailshterev/sentium/main/install.sh | bash
#   ./install.sh [--dir DIR] [--ref REF] [--port PORT] [--listen ADDRESS] [--no-browser]
#
# It checks Docker, gets the source (the checkout it sits in, or a download of --ref into --dir), then starts the setup
# wizard: a small web app on http://127.0.0.1:8099 that asks a few questions, writes .env and shows the stack coming
# up. The wizard has no access to Docker; this script runs `docker compose` when the wizard asks for it and reports
# back through files in .setup/. Run it again at any time to change the configuration; secrets are always kept.
set -euo pipefail

REPO="${SENTIUM_REPO:-mihailshterev/sentium}"
REF="main"
INSTALL_DIR="${HOME}/sentium"
SETUP_PORT=8099
SETUP_LISTEN="127.0.0.1"
OPEN_BROWSER=true

SETUP_PROJECT="sentium-setup"
SETUP_COMPOSE="infra/setup/compose.yml"
STATE_DIR=".setup"
POLL_SECONDS=2
SETUP_START_TIMEOUT=600
BACKUP_MARKER=".sentium-backups"
CA_PATH="/data/caddy/pki/authorities/local/root.crt"

if [[ -t 1 ]]; then
  _bold=$'\e[1m' _dim=$'\e[2m' _green=$'\e[32m' _yellow=$'\e[33m' _red=$'\e[31m' _reset=$'\e[0m'
else
  _bold="" _dim="" _green="" _yellow="" _red="" _reset=""
fi

step() { printf '\n%s==> %s%s\n' "$_bold" "$*" "$_reset"; }
ok() { printf '  %s✓%s %s\n' "$_green" "$_reset" "$*"; }
warn() { printf '  %s!%s %s\n' "$_yellow" "$_reset" "$*"; }
die() {
  printf '\n%sError:%s %s\n' "$_red" "$_reset" "$*" >&2
  exit 1
}
has() { command -v "$1" >/dev/null 2>&1; }

usage() {
  sed -n '2,10p' "$0" 2>/dev/null | sed 's/^# \{0,1\}//'
  exit 2
}

while [[ $# -gt 0 ]]; do
  case $1 in
    --dir) INSTALL_DIR=$2; shift ;;
    --ref) REF=$2; shift ;;
    --port) SETUP_PORT=$2; shift ;;
    --listen) SETUP_LISTEN=$2; shift ;;
    --no-browser) OPEN_BROWSER=false ;;
    -h | --help) usage ;;
    *) usage ;;
  esac
  shift
done

host_os() {
  case "$(uname -s)" in
    Linux) echo linux ;;
    Darwin) echo darwin ;;
    MINGW* | MSYS* | CYGWIN*) echo windows ;;
    *) echo unknown ;;
  esac
}

check_docker() {
  step "Checking Docker"
  has docker || die "Docker is not installed: https://docs.docker.com/get-docker/"
  docker info >/dev/null 2>&1 || die "Docker is installed but its daemon is not running (or you may not use it). Start Docker and run this again."
  docker compose version >/dev/null 2>&1 || die "Docker Compose v2 is missing: https://docs.docker.com/compose/install/"
  ok "Docker $(docker version --format '{{.Server.Version}}'), Compose $(docker compose version --short)"
}

# The checkout this script lives in, an earlier download in --dir, or a fresh download of --ref.
locate_source() {
  step "Locating the Sentium source"
  local here=""
  if [[ -n ${BASH_SOURCE[0]:-} && -f ${BASH_SOURCE[0]} ]]; then
    here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
  fi

  if [[ -n $here && -f $here/docker-compose.yml && -f $here/$SETUP_COMPOSE ]]; then
    ROOT=$here
    ok "Using this checkout: $ROOT"
    return
  fi

  if [[ -f $INSTALL_DIR/docker-compose.yml && -f $INSTALL_DIR/$SETUP_COMPOSE ]]; then
    ROOT=$(cd "$INSTALL_DIR" && pwd)
    ok "Using the earlier download in $ROOT (delete it to download $REF again)"
    return
  fi

  has tar || die "tar is needed to unpack the download."
  local url="https://codeload.github.com/$REPO/tar.gz/$REF"
  mkdir -p "$INSTALL_DIR"
  if has curl; then
    curl -fsSL "$url" | tar -xz -C "$INSTALL_DIR" --strip-components=1
  elif has wget; then
    wget -qO- "$url" | tar -xz -C "$INSTALL_DIR" --strip-components=1
  else
    die "curl or wget is needed to download Sentium."
  fi
  ROOT=$(cd "$INSTALL_DIR" && pwd)
  ok "Downloaded $REPO@$REF to $ROOT"
}

env_value() {
  [[ -f .env ]] || return 0
  sed -n "s/^$1=//p" .env | tail -n 1 | tr -d '\r'
}

port_in_use() {
  (exec 3<>"/dev/tcp/127.0.0.1/$1") 2>/dev/null
}

stack_running() {
  [[ -n $(docker ps -q --filter "label=com.docker.compose.project=sentium" --filter status=running 2>/dev/null) ]]
}

# What the wizard shows on its first page and checks the answers against.
write_host_facts() {
  step "Looking at this machine"
  local os cpus memory disk gpu=false running=false busy=() port
  os=$(host_os)
  read -r cpus memory < <(docker info --format '{{.NCPU}} {{.MemTotal}}')
  disk=$(df -Pk . | awk 'NR==2 { printf "%.0f", $4 * 1024 }')
  if has nvidia-smi && nvidia-smi -L >/dev/null 2>&1; then gpu=true; fi
  if stack_running; then running=true; fi

  if [[ $running == false ]]; then
    for port in 80 443 "$(env_value HTTP_PORT)" "$(env_value HTTPS_PORT)"; do
      [[ -n $port ]] && port_in_use "$port" && busy+=("$port")
    done
  fi

  local busy_json
  busy_json=$(printf '%s\n' "${busy[@]:-}" | sort -un | grep . | paste -sd, - || true)
  mkdir -p "$STATE_DIR"
  printf '{"os":"%s","dockerVersion":"%s","composeVersion":"%s","cpus":%s,"memoryBytes":%s,"diskFreeBytes":%s,"nvidiaGpu":%s,"busyPorts":[%s],"stackRunning":%s}\n' \
    "$os" "$(docker version --format '{{.Server.Version}}')" "$(docker compose version --short)" \
    "${cpus:-0}" "${memory:-0}" "${disk:-0}" "$gpu" "$busy_json" "$running" >"$STATE_DIR/host-facts.json"
  ok "$os, $cpus CPUs, $((memory / 1024 / 1024 / 1024)) GB for Docker, GPU: $gpu"
}

random_token() {
  if has openssl; then
    openssl rand -hex 32
  else
    head -c 32 /dev/urandom | od -An -tx1 | tr -d ' \n'
  fi
}

# The wizard's compose file insists on a token; any value will do to stop or inspect it.
export SETUP_TOKEN="${SETUP_TOKEN:-unset}"

setup_compose() {
  docker compose -p "$SETUP_PROJECT" -f "$SETUP_COMPOSE" "$@"
}

stop_setup() {
  setup_compose down --remove-orphans >/dev/null 2>&1 || true
}

# In the background with no stdin: a browser launcher that waits (or a shell that misreads its arguments) must never
# hold up the installer.
open_browser() {
  local url=$1
  [[ $OPEN_BROWSER == true ]] || return 0
  case "$(host_os)" in
    darwin) open "$url" </dev/null >/dev/null 2>&1 & ;;
    # "//c", not "/c": Git Bash rewrites a lone "/c" into the path "C:/", which leaves cmd.exe waiting for input.
    windows) cmd.exe //c start "" "$url" </dev/null >/dev/null 2>&1 & ;;
    linux)
      if [[ -n ${DISPLAY:-}${WAYLAND_DISPLAY:-} ]] && has xdg-open; then
        xdg-open "$url" </dev/null >/dev/null 2>&1 &
      fi
      ;;
  esac
}

start_wizard() {
  step "Starting the setup wizard (the first build takes a few minutes)"
  local token probe_host
  token=$(random_token)
  export SETUP_TOKEN=$token SETUP_PORT SETUP_BIND=$SETUP_LISTEN SETUP_USER=0:0
  [[ $(host_os) == linux ]] && SETUP_USER="$(id -u):$(id -g)"

  rm -f "$STATE_DIR/finished" "$STATE_DIR/root-ca.crt"
  setup_compose up -d --build
  trap stop_setup EXIT
  trap 'exit 130' INT TERM

  probe_host=$SETUP_LISTEN
  [[ $probe_host == 0.0.0.0 ]] && probe_host=127.0.0.1
  local waited=0
  until curl -fs -o /dev/null "http://$probe_host:$SETUP_PORT/" 2>/dev/null; do
    sleep 1
    waited=$((waited + 1))
    ((waited < SETUP_START_TIMEOUT)) || die "The wizard did not start; see: docker compose -p $SETUP_PROJECT logs"
  done

  local url="http://$probe_host:$SETUP_PORT/#token=$token"
  ok "Wizard ready"
  printf '\n  %sOpen:%s %s\n' "$_bold" "$_reset" "$url"
  if [[ $SETUP_LISTEN != 127.0.0.1 ]]; then
    warn "Listening on $SETUP_LISTEN: anyone on the network with the link can configure this machine."
  elif [[ $(host_os) == linux && -z ${DISPLAY:-}${WAYLAND_DISPLAY:-} ]]; then
    printf '  %sOn a headless server, tunnel it from your computer: ssh -L %s:127.0.0.1:%s %s@<this-host>%s\n' \
      "$_dim" "$SETUP_PORT" "$SETUP_PORT" "$(id -un)" "$_reset"
  fi
  open_browser "$url"
}

json_field() {
  [[ -f $1 ]] && sed -n "s/.*\"$2\":\"\([^\"]*\)\".*/\1/p" "$1" | head -n 1
}

write_install_status() {
  local id=$1 state=$2 code=${3:-null} now
  now=$(date -u +%Y-%m-%dT%H:%M:%SZ)
  printf '{"id":"%s","state":"%s","exitCode":%s,"startedAt":"%s","finishedAt":%s}\n' \
    "$id" "$state" "$code" "${INSTALL_STARTED:-$now}" "$([[ $state == running ]] && echo null || echo "\"$now\"")" \
    >"$STATE_DIR/install.json.tmp"
  mv -f "$STATE_DIR/install.json.tmp" "$STATE_DIR/install.json"
}

# Container states, the model download's last lines and the root certificate, for the wizard's progress page.
report_status() {
  [[ -f .env ]] || return 0
  if docker compose ps --all --format json >"$STATE_DIR/services.json.tmp" 2>/dev/null; then
    mv -f "$STATE_DIR/services.json.tmp" "$STATE_DIR/services.json"
  fi
  if docker compose logs --no-color --no-log-prefix --tail 6 models-init >"$STATE_DIR/models-init.log.tmp" 2>/dev/null; then
    mv -f "$STATE_DIR/models-init.log.tmp" "$STATE_DIR/models-init.log"
  fi
  if [[ ! -s $STATE_DIR/root-ca.crt ]]; then
    docker compose cp "caddy:$CA_PATH" "$STATE_DIR/root-ca.crt" >/dev/null 2>&1 || rm -f "$STATE_DIR/root-ca.crt"
  fi
}

# The backup service refuses a destination without its marker (so an unmounted NAS share is noticed).
prepare_backup_destination() {
  local destination
  destination=$(env_value BACKUP_DESTINATION)
  destination=${destination:-./backups}
  if mkdir -p "$destination" 2>/dev/null; then
    [[ -e $destination/$BACKUP_MARKER ]] || touch "$destination/$BACKUP_MARKER" 2>/dev/null || true
  else
    echo "Could not create the backup destination $destination; create it and its $BACKUP_MARKER marker by hand." >>"$STATE_DIR/compose.log"
  fi
}

run_install() {
  local id=$1 code=0
  INSTALL_STARTED=$(date -u +%Y-%m-%dT%H:%M:%SZ)
  : >"$STATE_DIR/compose.log"
  write_install_status "$id" running
  prepare_backup_destination

  # Speech switched off: its containers are left out of the stack, so stop any that an earlier run started.
  if [[ $(env_value COMPOSE_FILE) == *no-speech* ]]; then
    docker compose rm --stop --force whisper tts >>"$STATE_DIR/compose.log" 2>&1 || true
  fi

  docker compose up -d --build --remove-orphans >>"$STATE_DIR/compose.log" 2>&1 &
  local pid=$!
  while kill -0 "$pid" 2>/dev/null; do
    report_status
    sleep "$POLL_SECONDS"
  done
  wait "$pid" || code=$?

  if [[ $code -eq 0 ]]; then
    write_install_status "$id" succeeded 0
    ok "Stack started; waiting for the wizard to finish"
  else
    write_install_status "$id" failed "$code"
    warn "docker compose failed (exit $code); the wizard shows the log and can try again"
  fi
}

serve_wizard() {
  step "Follow the wizard in your browser (Ctrl+C here cancels)"
  local handled requested
  handled=$(json_field "$STATE_DIR/install.json" id || true)

  while [[ ! -f $STATE_DIR/finished ]]; do
    requested=$(json_field "$STATE_DIR/apply.json" id || true)
    if [[ -n $requested && $requested != "$handled" ]]; then
      printf '  Installing with the new settings…\n'
      run_install "$requested"
      handled=$requested
    fi

    report_status
    [[ -n $(setup_compose ps -q --status running 2>/dev/null) ]] || die "The wizard container stopped; see: docker compose -p $SETUP_PROJECT logs"
    sleep "$POLL_SECONDS"
  done
}

summary() {
  local host port url
  host=$(env_value SENTIUM_HOSTNAME | cut -d, -f1 | tr -d ' ')
  port=$(env_value HTTPS_PORT)
  url="https://${host:-sentium.home.arpa}"
  [[ -n $port && $port != 443 ]] && url="$url:$port"

  step "Done"
  ok "Sentium: $url"
  if [[ -s $STATE_DIR/root-ca.crt ]]; then
    printf '  Root certificate for your devices: %s/%s/root-ca.crt (also at http://%s/sentium-root-ca.crt)\n' "$ROOT" "$STATE_DIR" "${host:-sentium.home.arpa}"
  fi
  printf '  Change settings later: %s/install.sh    Logs: docker compose logs -f\n' "$ROOT"
}

check_docker
locate_source
cd "$ROOT"
write_host_facts
start_wizard
serve_wizard
stop_setup
trap - EXIT
summary
