# Builds the folder that goes into Jellyfin's plugins folder, and a zip of its files for a plugin catalog, under artifacts.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$build = "$root/artifacts/build"
$folder = "$root/artifacts/PrerollPlus"

dotnet build "$root/src/PrerollPlus" -c Release -o $build -v quiet
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
$meta = Get-Content "$build/meta.json" -Raw | ConvertFrom-Json

if (Test-Path $folder) { Remove-Item $folder -Recurse }
New-Item $folder -ItemType Directory | Out-Null
foreach ($file in @('meta.json', $meta.imagePath) + $meta.assemblies) { Copy-Item "$build/$file" $folder }
Copy-Item "$root/LICENSE" $folder

$zip = "artifacts/PrerollPlus-$($meta.version).zip"
if (Test-Path "$root/$zip") { Remove-Item "$root/$zip" }
Compress-Archive "$folder/*" "$root/$zip"
Remove-Item $build -Recurse

Write-Host "artifacts/PrerollPlus and $zip"
