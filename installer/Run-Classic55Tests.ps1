param(
    [Parameter(Mandatory = $true)][string]$FFmpeg,
    [string]$OutputDirectory = (Join-Path (Split-Path $PSScriptRoot -Parent) '../work/classic55-tests')
)
$ErrorActionPreference = 'Stop'
$ffmpegPath = (Resolve-Path -LiteralPath $FFmpeg).Path
$previousFFmpeg = $env:CLASSIC_TEST_FFMPEG
$env:CLASSIC_TEST_FFMPEG = $ffmpegPath
try {
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'classic55-tests') -Filter '*.cs' | ForEach-Object FullName)
    & (Join-Path $PSScriptRoot 'Run-Classic54NativeTest.ps1') -Source $sources -OutputDirectory $OutputDirectory -Name 'Classic55Tests'
} finally {
    $env:CLASSIC_TEST_FFMPEG = $previousFFmpeg
}
