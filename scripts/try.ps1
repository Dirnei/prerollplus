# Builds the plugin and starts it in a fresh Jellyfin with a small test library.
# -Clips uses a folder of your own, which the plugin may then write to.
param([int]$Port = 8097, [string]$Clips)

$ErrorActionPreference = 'Stop'
$name = 'prerollplus-try'
$root = Split-Path $PSScriptRoot

function Invoke-Checked([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Failed: $Command" }
}

Invoke-Checked { dotnet build "$root/src/PrerollPlus" -v quiet }
Invoke-Checked { docker build -q -t prerollplus-jellyfin "$root/tests/jellyfin" }

if (docker ps -aq --filter "name=^$name$") { Invoke-Checked { docker rm -f -v $name } | Out-Null }
$mount = if ($Clips) { @('-v', "$(Resolve-Path $Clips):/clips") } else { @() }
Invoke-Checked { docker create --name $name -p "127.0.0.1:${Port}:8096" @mount prerollplus-jellyfin } | Out-Null
Invoke-Checked { docker cp "$root/src/PrerollPlus/bin/Debug/net10.0/." "${name}:/plugin" }
Invoke-Checked { docker start $name } | Out-Null
Invoke-Checked { docker exec $name bash /test/setup.sh }

Write-Host "http://localhost:$Port - user admin, password admin. Stop it with: docker rm -f -v $name"
