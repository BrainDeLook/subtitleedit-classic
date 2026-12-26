param(
    [string]$Archive,
    [Parameter(Mandatory = $true)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$cache = Join-Path $PSScriptRoot '../src/seconv/obj/upstream-550'
New-Item -ItemType Directory -Force -Path $cache | Out-Null
if (!$Archive) {
    $Archive = Join-Path $cache 'v5.5.0.zip'
    if (!(Test-Path -LiteralPath $Archive)) {
        Invoke-WebRequest -UseBasicParsing -Uri 'https://codeload.github.com/SubtitleEdit/subtitleedit/zip/refs/tags/v5.5.0' -OutFile $Archive
    }
}
if ((Get-FileHash -LiteralPath $Archive).Hash -ne 'CD46FF57B60C3E5009F89E24C15549B88799A4B966B6F4673C33313CAD17A9A7') {
    throw 'Unexpected source archive for Subtitle Edit 5.5.0 (80fdaad).'
}
$source = Join-Path $cache 'subtitleedit-5.5.0'
if (!(Test-Path -LiteralPath (Join-Path $cache 'extracted'))) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $Archive).Path, (Resolve-Path -LiteralPath $cache).Path)
    New-Item -ItemType File -Path (Join-Path $cache 'extracted') | Out-Null
}
$publish = Join-Path $cache 'publish'
& dotnet publish (Join-Path $source 'src/seconv/SeConv.csproj') -c Release -p:Version=5.5.0 -p:ManagePackageVersionsCentrally=false -p:ImportDirectoryBuildTargets=false -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o $publish
if ($LASTEXITCODE -ne 0) { throw 'seconv55 compilation failed.' }
Copy-Item -LiteralPath (Join-Path $publish 'seconv.exe') -Destination (Join-Path $OutputDirectory 'seconv55.exe') -Force
