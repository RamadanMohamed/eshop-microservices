# Shares the running shop on a free public HTTPS link (Cloudflare quick tunnel; no account needed).
# The link works only while this window is open and the containers run; it changes every time.
#
#   ./deploy/share-public.ps1        (Ctrl+C to stop sharing)
#
# Needs cloudflared: winget install --id Cloudflare.cloudflared

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

$cloudflared = (Get-Command cloudflared -ErrorAction SilentlyContinue).Source
if (-not $cloudflared) {
    $cloudflared = @("${env:ProgramFiles(x86)}\cloudflared\cloudflared.exe", "$env:ProgramFiles\cloudflared\cloudflared.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $cloudflared) { throw "cloudflared is not installed. Run: winget install --id Cloudflare.cloudflared" }

# Public mode for the shop: Production error pages and HTTPS-aware cookies behind the tunnel
Push-Location $root
try {
    docker compose -f docker-compose.yml -f docker-compose.local.yml -f docker-compose.public.yml up -d --no-deps shopping.web
    if ($LASTEXITCODE -ne 0) { throw "Could not start shopping.web" }
} finally { Pop-Location }

Write-Host "Starting tunnel; the public https://....trycloudflare.com link appears below." -ForegroundColor Cyan
# QUIC over IPv4: on this network TCP port 7844 (HTTP/2 mode) and IPv6 QUIC are blocked
& $cloudflared tunnel --no-autoupdate --protocol quic --edge-ip-version 4 --url http://localhost:6005
