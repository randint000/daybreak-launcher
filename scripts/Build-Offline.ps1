param(
    [Parameter(Mandatory)] [string] $Inputs,
    [Parameter(Mandatory)] [string] $Output,
    [string] $Dotnet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$inputsPath = (Resolve-Path -LiteralPath $Inputs).Path
$outputPath = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $outputPath) { throw 'Choose a new output folder for each build.' }
New-Item -ItemType Directory -Path $outputPath | Out-Null
$games = New-Item -ItemType Directory -Path (Join-Path $outputPath 'Games')

function Expand-Bundle([string] $archive, [string] $target) {
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    & tar.exe -xf $archive -C $target
    if ($LASTEXITCODE -ne 0) { throw "Could not extract $archive." }
}

function Copy-GameSource([string] $name, [string] $destination, [string] $revision) {
    $clone = Join-Path $inputsPath $name
    $archive = Join-Path $outputPath "$destination.zip"
    & git -C $clone archive --format=zip "--output=$archive" $revision
    if ($LASTEXITCODE -ne 0) { throw "Could not archive $name at $revision." }
    Expand-Bundle $archive (Join-Path $games $destination)
    Remove-Item -LiteralPath $archive
}

& $Dotnet publish (Join-Path $root 'src/Daybreak.csproj') -c Release -r win-x64 --self-contained true '-p:RuntimeFrameworkVersion=10.0.15' '-p:PublishSingleFile=true' '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:EnableCompressionInSingleFile=true' '-p:DebugType=None' -o $outputPath
if ($LASTEXITCODE -ne 0) { throw 'Daybreak publish failed.' }

Copy-GameSource 'wavde' 'wavde' '4a54432035e70a665697c3965b57fcaf8e7e0dca'
Copy-GameSource 'arcade' 'arcade' 'b718ed3c2b92aea243023a7cd07668481584027f'
Copy-GameSource 'board' 'train' '0188a5d87fc0a5a10639a9c9cf32c8a67e0462c1'
Copy-GameSource 'hanafuda' 'hanafuda' 'b16a9eb804a9e429904a6d60c7e3146c24127aa2'
Copy-GameSource 'mymahjong' 'mymahjong' 'cf52224cb08432880bac7745d30be9f71f254f66'

Expand-Bundle (Join-Path $inputsPath 'trumpcards_3.80.0_windows_amd64.zip') (Join-Path $games 'trumpcards')
$cardFrontend = Join-Path $inputsPath 'trumpcards-release-source/public'
if (!(Test-Path -LiteralPath (Join-Path $cardFrontend 'index.html') -PathType Leaf)) {
    throw 'Build the matching go_trumpcards frontend before packaging.'
}
Copy-Item -LiteralPath $cardFrontend -Destination (Join-Path $games 'trumpcards/public') -Recurse
Expand-Bundle (Join-Path $inputsPath 'jfxchess_windows.zip') $games
Expand-Bundle (Join-Path $inputsPath 'svg-1.9.1-win64.zip') $games
Rename-Item -LiteralPath (Join-Path $games 'svg-1.9.1-win64') -NewName 'super-video-golf'
Copy-Item -LiteralPath (Join-Path $inputsPath 'jfx-source/LICENSE.TXT') -Destination (Join-Path $games 'jfxchess/LICENSE.TXT')

$runtime = Join-Path $inputsPath 'fixed/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64'
if (!(Test-Path -LiteralPath (Join-Path $runtime 'msedgewebview2.exe') -PathType Leaf)) { throw 'The fixed WebView2 runtime is missing.' }
Copy-Item -LiteralPath $runtime -Destination (Join-Path $outputPath 'WebView2Runtime') -Recurse

Copy-Item -LiteralPath (Join-Path $root 'docs/game-library.md') -Destination (Join-Path $outputPath 'Game Credits.md')
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $outputPath
Write-Output "Offline launcher staged in $outputPath"
