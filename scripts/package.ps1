# Builds the folder that goes into Jellyfin's plugins folder, and a zip of it, under artifacts.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$meta = Get-Content "$root/src/PrerollPlus/meta.json" -Raw | ConvertFrom-Json
$build = "$root/artifacts/build"
$folder = "$root/artifacts/PrerollPlus"

dotnet publish "$root/src/PrerollPlus" -c Release -o $build -v quiet
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

$version = [Reflection.AssemblyName]::GetAssemblyName("$build/PrerollPlus.dll").Version
if ("$version" -ne $meta.version) { throw "meta.json says $($meta.version), but the build is $version." }

if (Test-Path $folder) { Remove-Item $folder -Recurse }
New-Item $folder -ItemType Directory | Out-Null
foreach ($file in @('meta.json', $meta.imagePath) + $meta.assemblies) { Copy-Item "$build/$file" $folder }
Copy-Item "$root/LICENSE" $folder

# Not with Compress-Archive, which writes backslashes that Linux does not take for folders.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open((New-Item "$root/artifacts/PrerollPlus-$version.zip" -Force).FullName, 'Update')
foreach ($file in Get-ChildItem $folder) {
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, "PrerollPlus/$($file.Name)") | Out-Null
}
$zip.Dispose()

Remove-Item $build -Recurse

Write-Host "artifacts/PrerollPlus and artifacts/PrerollPlus-$version.zip"
