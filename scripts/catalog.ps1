# Writes artifacts/manifest.json, the catalog from which Jellyfin installs the packaged version.
# -Previous is the manifest.json of the last release, whose versions are kept.
param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$Tag,
    [string]$Changelog = '',
    [string]$Previous,
    [string]$Downloads = "https://github.com/$Repository/releases/download/$Tag",
    [string]$Logo = "https://raw.githubusercontent.com/$Repository/$Tag/src/PrerollPlus/logo.png"
)

$ErrorActionPreference = 'Stop'
$artifacts = "$(Split-Path $PSScriptRoot)/artifacts"
$meta = Get-Content "$artifacts/PrerollPlus/meta.json" -Raw | ConvertFrom-Json
$zip = "PrerollPlus-$($meta.version).zip"

$versions = @([ordered]@{
    version   = $meta.version
    changelog = $Changelog
    targetAbi = $meta.targetAbi
    sourceUrl = "$Downloads/$zip"
    checksum  = (Get-FileHash "$artifacts/$zip" -Algorithm MD5).Hash.ToLowerInvariant()
    timestamp = (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
})
if ($Previous) {
    $old = Get-Content $Previous -Raw | ConvertFrom-Json
    $versions += @($old)[0].versions | Where-Object version -ne $meta.version
}

$plugin = [ordered]@{
    guid        = $meta.guid
    name        = $meta.name
    overview    = $meta.overview
    description = $meta.description
    owner       = $Repository.Split('/')[0]
    category    = $meta.category
    imageUrl    = $Logo
    versions    = $versions
}
# Without a byte order mark, in every PowerShell.
[IO.File]::WriteAllText("$artifacts/manifest.json", (ConvertTo-Json @($plugin) -Depth 5))
Write-Host 'artifacts/manifest.json'
