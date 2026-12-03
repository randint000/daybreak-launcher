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

& $Dotnet publish (Join-Path $root 'src/Daybreak.csproj') -c Release -r win-x64 --self-contained true '-p:RuntimeFrameworkVersion=10.0.15' '-p:PublishSingleFile=true' '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:EnableCompressionInSingleFile=true' '-p:DebugType=None' -o $outputPath
if ($LASTEXITCODE -ne 0) { throw 'Daybreak publish failed.' }
Get-ChildItem -LiteralPath $outputPath -File -Filter 'Microsoft.Web.WebView2.*.xml' |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName }

$checkersArchive = Join-Path $outputPath 'checkers.zip'
$checkers = Join-Path $games 'wavde'
$checkersFiles = @('checkers', 'LICENSE', 'favicon.svg', 'fonts', 'icons/apple-touch-icon.png',
    'shared.css', 'soft.css', 'manpage.css', 'manpage.js', 'gamekit.js', 'net.js')
& git -C (Join-Path $inputsPath 'wavde') archive --format=zip "--output=$checkersArchive" 4a54432035e70a665697c3965b57fcaf8e7e0dca -- @checkersFiles
if ($LASTEXITCODE -ne 0) { throw 'Could not archive the pinned Checkers source.' }
Expand-Bundle $checkersArchive $checkers
Remove-Item -LiteralPath $checkersArchive
$checkersPage = Join-Path $checkers 'checkers/index.html'
$html = [IO.File]::ReadAllText($checkersPage)
# The upstream collection home and manifest are outside the standalone Checkers package.
$html = $html -replace '<a class="back" href="../">[^<]+</a>', ''
$html = $html.Replace('<link rel="manifest" href="../manifest.json">', '')
[IO.File]::WriteAllText($checkersPage, $html)

$blackjackArchive = Join-Path $inputsPath 'The-Green-Room-v0.1.4.zip'
$blackjackHash = '8BCA631E0B934BECB88BC9415947D4CF435DD766F09CB21FE8D9AD5B227AA1BC'
if ((Get-FileHash -LiteralPath $blackjackArchive -Algorithm SHA256).Hash -ne $blackjackHash) {
    throw 'The Blackjack archive does not match the official release.'
}
Expand-Bundle $blackjackArchive (Join-Path $games 'blackjack')
Expand-Bundle (Join-Path $inputsPath 'jfxchess_windows.zip') $games
Expand-Bundle (Join-Path $inputsPath 'svg-1.9.1-win64.zip') $games
Rename-Item -LiteralPath (Join-Path $games 'svg-1.9.1-win64') -NewName 'super-video-golf'
Copy-Item -LiteralPath (Join-Path $inputsPath 'jfx-source/LICENSE.TXT') -Destination (Join-Path $games 'jfxchess/LICENSE.TXT')

$miniGolf = Join-Path $inputsPath 'mini-golf-build/dist'
if (!(Test-Path -LiteralPath (Join-Path $miniGolf 'index.html')) -or
    !(Test-Path -LiteralPath (Join-Path $miniGolf 'LICENSE'))) {
    throw 'Run Build-MiniGolf.ps1 to stage the offline Mini Golf Mania build.'
}
Copy-Item -LiteralPath $miniGolf -Destination (Join-Path $games 'mini-golf-mania') -Recurse

$runtime = Join-Path $inputsPath 'fixed/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.45.x64'
if (!(Test-Path -LiteralPath (Join-Path $runtime 'msedgewebview2.exe') -PathType Leaf)) { throw 'The fixed WebView2 runtime is missing.' }
Copy-Item -LiteralPath $runtime -Destination (Join-Path $outputPath 'WebView2Runtime') -Recurse

Copy-Item -LiteralPath (Join-Path $root 'docs/game-library.md') -Destination (Join-Path $outputPath 'Game Credits.md')
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $outputPath
Write-Output "Offline launcher staged in $outputPath"
