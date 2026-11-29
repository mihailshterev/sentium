<#
.SYNOPSIS
  Sentium installer for Windows: the one file a production install needs.

.DESCRIPTION
  Checks Docker Desktop, gets the source (the checkout this script sits in, or a download of -Ref into -Dir), then
  starts the setup wizard: a small web app on http://127.0.0.1:8099 that asks a few questions, writes .env and shows
  the stack coming up. The wizard has no access to Docker; this script runs `docker compose` when the wizard asks for
  it and reports back through files in .setup\. Run it again at any time to change the configuration; secrets are kept.

  & ([scriptblock]::Create((irm https://raw.githubusercontent.com/mihailshterev/sentium/main/install.ps1)))
  .\install.ps1 [-Dir C:\sentium] [-Ref main] [-Port 8099] [-Listen 127.0.0.1] [-NoBrowser]
#>
[CmdletBinding()]
param(
  [string]$Dir = (Join-Path $HOME "sentium"),
  [string]$Ref = "main",
  [int]$Port = 8099,
  [string]$Listen = "127.0.0.1",
  [switch]$NoBrowser
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 3

$Repo = if ($env:SENTIUM_REPO) { $env:SENTIUM_REPO } else { "mihailshterev/sentium" }
$SetupProject = "sentium-setup"
$SetupCompose = "infra/setup/compose.yml"
$StateDir = ".setup"
$PollSeconds = 2
$SetupStartTimeoutSeconds = 600
$BackupMarker = ".sentium-backups"
$CaPath = "/data/caddy/pki/authorities/local/root.crt"
$Utf8 = New-Object System.Text.UTF8Encoding($false)

function Write-Step([string]$Text) { Write-Host ""; Write-Host "==> $Text" -ForegroundColor White }
function Write-Ok([string]$Text) { Write-Host "  [ok] $Text" -ForegroundColor Green }
function Write-Warn([string]$Text) { Write-Host "  [!]  $Text" -ForegroundColor Yellow }
function Stop-WithError([string]$Text) { Write-Host ""; Write-Host "Error: $Text" -ForegroundColor Red; exit 1 }

# docker writes progress to stderr; with $ErrorActionPreference = Stop that must not count as a failure.
function Invoke-Docker {
  $previous = $ErrorActionPreference
  $ErrorActionPreference = "Continue"
  try { $output = & docker @args 2>$null; return $output } finally { $ErrorActionPreference = $previous }
}

function Write-AtomicFile([string]$Path, [string]$Content) {
  $temporary = "$Path.tmp"
  [System.IO.File]::WriteAllText($temporary, $Content, $Utf8)
  Move-Item -Force $temporary $Path
}

function Test-Docker {
  Write-Step "Checking Docker"
  if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Stop-WithError "Docker Desktop is not installed: https://docs.docker.com/desktop/setup/install/windows-install/"
  }
  Invoke-Docker info | Out-Null
  if ($LASTEXITCODE -ne 0) { Stop-WithError "Docker Desktop is not running. Start it and run this again." }
  Invoke-Docker compose version | Out-Null
  if ($LASTEXITCODE -ne 0) { Stop-WithError "Docker Compose v2 is missing; update Docker Desktop." }
  Write-Ok ("Docker {0}, Compose {1}" -f (Invoke-Docker version --format "{{.Server.Version}}"), (Invoke-Docker compose version --short))
}

function Find-Source {
  Write-Step "Locating the Sentium source"
  $here = if ($PSScriptRoot) { $PSScriptRoot } else { $null }
  foreach ($candidate in @($here, $Dir)) {
    if ($candidate -and (Test-Path (Join-Path $candidate "docker-compose.yml")) -and (Test-Path (Join-Path $candidate $SetupCompose))) {
      Write-Ok "Using $candidate"
      return (Resolve-Path $candidate).Path
    }
  }

  New-Item -ItemType Directory -Force -Path $Dir | Out-Null
  $archive = Join-Path ([System.IO.Path]::GetTempPath()) "sentium-$Ref.tar.gz"
  Invoke-WebRequest -UseBasicParsing -Uri "https://codeload.github.com/$Repo/tar.gz/$Ref" -OutFile $archive
  & tar -xzf $archive -C $Dir --strip-components=1
  if ($LASTEXITCODE -ne 0) { Stop-WithError "Unpacking the download failed." }
  Remove-Item $archive
  Write-Ok "Downloaded $Repo@$Ref to $Dir"
  return (Resolve-Path $Dir).Path
}

function Get-EnvValue([string]$Key) {
  if (-not (Test-Path ".env")) { return "" }
  $line = Get-Content ".env" | Where-Object { $_ -match "^$Key=" } | Select-Object -Last 1
  if ($line) { return $line.Substring($Key.Length + 1).Trim() }
  return ""
}

function Test-PortInUse([int]$Number) {
  $client = New-Object System.Net.Sockets.TcpClient
  try {
    $connect = $client.BeginConnect("127.0.0.1", $Number, $null, $null)
    return ($connect.AsyncWaitHandle.WaitOne(300) -and $client.Connected)
  } catch { return $false } finally { $client.Close() }
}

function Test-StackRunning {
  return [bool](Invoke-Docker ps -q --filter "label=com.docker.compose.project=sentium" --filter status=running)
}

function Write-HostFacts {
  Write-Step "Looking at this machine"
  $info = (Invoke-Docker info --format "{{.NCPU}} {{.MemTotal}}") -split " "
  $drive = Get-PSDrive -Name ((Get-Location).Path.Substring(0, 1))
  $gpu = [bool](Get-Command nvidia-smi -ErrorAction SilentlyContinue)
  $running = Test-StackRunning

  $busy = @()
  if (-not $running) {
    foreach ($candidate in @(80, 443, (Get-EnvValue "HTTP_PORT"), (Get-EnvValue "HTTPS_PORT"))) {
      if ($candidate -and (Test-PortInUse ([int]$candidate))) { $busy += [int]$candidate }
    }
  }

  $facts = [ordered]@{
    os             = "windows"
    dockerVersion  = [string](Invoke-Docker version --format "{{.Server.Version}}")
    composeVersion = [string](Invoke-Docker compose version --short)
    cpus           = [int]$info[0]
    memoryBytes    = [long]$info[1]
    diskFreeBytes  = [long]$drive.Free
    nvidiaGpu      = $gpu
    busyPorts      = @($busy | Sort-Object -Unique)
    stackRunning   = $running
  }
  New-Item -ItemType Directory -Force -Path $StateDir | Out-Null
  Write-AtomicFile (Join-Path $StateDir "host-facts.json") ($facts | ConvertTo-Json -Compress)
  Write-Ok ("{0} CPUs, {1} GB for Docker, GPU: {2}" -f $facts.cpus, [math]::Round($facts.memoryBytes / 1GB), $gpu)
}

function Invoke-SetupCompose {
  Invoke-Docker compose -p $SetupProject -f $SetupCompose @args
}

function Stop-Wizard {
  Invoke-SetupCompose down --remove-orphans | Out-Null
}

function Start-Wizard {
  Write-Step "Starting the setup wizard (the first build takes a few minutes)"
  $bytes = New-Object byte[] 32
  [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
  $token = -join ($bytes | ForEach-Object { $_.ToString("x2") })

  $env:SETUP_TOKEN = $token
  $env:SETUP_PORT = "$Port"
  $env:SETUP_BIND = $Listen
  $env:SETUP_USER = "0:0"
  Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $StateDir "finished"), (Join-Path $StateDir "root-ca.crt")

  # Build output is worth seeing here, so this one call is not silenced.
  & docker compose -p $SetupProject -f $SetupCompose up -d --build
  if ($LASTEXITCODE -ne 0) { Stop-WithError "Starting the wizard failed." }

  $probeHost = if ($Listen -eq "0.0.0.0") { "127.0.0.1" } else { $Listen }
  $deadline = (Get-Date).AddSeconds($SetupStartTimeoutSeconds)
  while ($true) {
    try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 "http://${probeHost}:$Port/" | Out-Null; break } catch { }
    if ((Get-Date) -gt $deadline) { Stop-WithError "The wizard did not start; see: docker compose -p $SetupProject logs" }
    Start-Sleep -Seconds 1
  }

  $url = "http://${probeHost}:$Port/#token=$token"
  Write-Ok "Wizard ready"
  Write-Host ""
  Write-Host "  Open: $url" -ForegroundColor White
  if ($Listen -ne "127.0.0.1") { Write-Warn "Listening on ${Listen}: anyone on the network with the link can configure this machine." }
  if (-not $NoBrowser) { Start-Process $url }
}

function Get-JsonId([string]$Path) {
  if (-not (Test-Path $Path)) { return "" }
  try { return [string](Get-Content -Raw $Path | ConvertFrom-Json).id } catch { return "" }
}

function Write-InstallStatus([string]$Id, [string]$State, $Code, [string]$StartedAt) {
  $status = [ordered]@{
    id         = $Id
    state      = $State
    exitCode   = $Code
    startedAt  = $StartedAt
    finishedAt = $(if ($State -eq "running") { $null } else { (Get-Date).ToUniversalTime().ToString("o") })
  }
  Write-AtomicFile (Join-Path $StateDir "install.json") ($status | ConvertTo-Json -Compress)
}

function Update-Status {
  if (-not (Test-Path ".env")) { return }
  $services = Invoke-Docker compose ps --all --format json
  if ($LASTEXITCODE -eq 0) { Write-AtomicFile (Join-Path $StateDir "services.json") (($services | Out-String)) }
  $models = Invoke-Docker compose logs --no-color --no-log-prefix --tail 6 models-init
  if ($LASTEXITCODE -eq 0) { Write-AtomicFile (Join-Path $StateDir "models-init.log") (($models | Out-String)) }
  $ca = Join-Path $StateDir "root-ca.crt"
  if (-not (Test-Path $ca) -or (Get-Item $ca).Length -eq 0) {
    Invoke-Docker compose cp "caddy:$CaPath" $ca | Out-Null
    if ($LASTEXITCODE -ne 0) { Remove-Item -Force -ErrorAction SilentlyContinue $ca }
  }
}

function Initialize-BackupDestination {
  $destination = Get-EnvValue "BACKUP_DESTINATION"
  if (-not $destination) { $destination = ".\backups" }
  try {
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    $marker = Join-Path $destination $BackupMarker
    if (-not (Test-Path $marker)) { New-Item -ItemType File -Path $marker | Out-Null }
  } catch {
    Add-Content (Join-Path $StateDir "compose.log") "Could not create the backup destination $destination; create it and its $BackupMarker marker by hand."
  }
}

function Invoke-Install([string]$Id) {
  $startedAt = (Get-Date).ToUniversalTime().ToString("o")
  $log = Join-Path $StateDir "compose.log"
  Set-Content -Path $log -Value "" -NoNewline
  Write-InstallStatus $Id "running" $null $startedAt
  Initialize-BackupDestination

  if ((Get-EnvValue "COMPOSE_FILE") -like "*no-speech*") {
    Invoke-Docker compose rm --stop --force whisper tts | Out-Null
  }

  # cmd's redirection keeps the log plain UTF-8 and merges docker's stderr progress into it.
  $process = Start-Process -FilePath cmd.exe -ArgumentList "/c docker compose up -d --build --remove-orphans >> `"$log`" 2>&1" `
    -NoNewWindow -PassThru
  while (-not $process.HasExited) {
    Update-Status
    Start-Sleep -Seconds $PollSeconds
  }

  if ($process.ExitCode -eq 0) {
    Write-InstallStatus $Id "succeeded" 0 $startedAt
    Write-Ok "Stack started; waiting for the wizard to finish"
  } else {
    Write-InstallStatus $Id "failed" $process.ExitCode $startedAt
    Write-Warn "docker compose failed (exit $($process.ExitCode)); the wizard shows the log and can try again"
  }
}

function Wait-Wizard {
  Write-Step "Follow the wizard in your browser (Ctrl+C here cancels)"
  $handled = Get-JsonId (Join-Path $StateDir "install.json")

  while (-not (Test-Path (Join-Path $StateDir "finished"))) {
    $requested = Get-JsonId (Join-Path $StateDir "apply.json")
    if ($requested -and $requested -ne $handled) {
      Write-Host "  Installing with the new settings..."
      Invoke-Install $requested
      $handled = $requested
    }

    Update-Status
    if (-not (Invoke-SetupCompose ps -q --status running)) {
      Stop-WithError "The wizard container stopped; see: docker compose -p $SetupProject logs"
    }
    Start-Sleep -Seconds $PollSeconds
  }
}

function Write-Summary([string]$Root) {
  $hostName = ((Get-EnvValue "SENTIUM_HOSTNAME") -split ",")[0].Trim()
  if (-not $hostName) { $hostName = "sentium.home.arpa" }
  $httpsPort = Get-EnvValue "HTTPS_PORT"
  $url = "https://$hostName"
  if ($httpsPort -and $httpsPort -ne "443") { $url = "${url}:$httpsPort" }

  Write-Step "Done"
  Write-Ok "Sentium: $url"
  if (Test-Path (Join-Path $StateDir "root-ca.crt")) {
    Write-Host "  Root certificate for your devices: $Root\$StateDir\root-ca.crt (also at http://$hostName/sentium-root-ca.crt)"
  }
  Write-Host "  Change settings later: $Root\install.ps1    Logs: docker compose logs -f"
}

Test-Docker
$root = Find-Source
Push-Location $root
try {
  Write-HostFacts
  Start-Wizard
  Wait-Wizard
} finally {
  Stop-Wizard
  Pop-Location
}
Push-Location $root
try { Write-Summary $root } finally { Pop-Location }
