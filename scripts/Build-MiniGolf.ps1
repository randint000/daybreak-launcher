param(
    [Parameter(Mandatory)] [string] $Source,
    [Parameter(Mandatory)] [string] $Output
)

$ErrorActionPreference = 'Stop'
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$outputPath = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $outputPath) { throw 'Choose a new build directory.' }

$project = New-Item -ItemType Directory -Path (Join-Path $outputPath 'source') -Force
$archive = Join-Path $outputPath 'upstream.tar'
& git -C $sourcePath archive --format=tar "--output=$archive" c140ae87c0f16982b1de8d9043a699f2c705fed5
if ($LASTEXITCODE -ne 0) { throw 'Could not export the pinned Little Skies source.' }
& tar.exe -xf $archive -C $project.FullName
if ($LASTEXITCODE -ne 0) { throw 'Could not extract the Little Skies source.' }
Remove-Item -LiteralPath $archive

Push-Location -LiteralPath $project.FullName
try {
    & npm.cmd ci --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'Little Skies build dependencies did not install.' }
    & .\node_modules\.bin\helder.cmd build --target windows-x86_64
    if ($LASTEXITCODE -ne 0) { throw 'Little Skies could not build for Windows x64.' }

    $dist = New-Item -ItemType Directory -Path (Join-Path $outputPath 'dist')
    $notices = New-Item -ItemType Directory -Path (Join-Path $dist.FullName 'notices')
    Copy-Item -LiteralPath 'bin/windows-x86_64/little-skies.exe', 'LICENSE' -Destination $dist.FullName
    Copy-Item -LiteralPath 'fonts/Fredoka-OFL.txt', 'fonts/Nunito-OFL.txt' -Destination $notices.FullName
    Copy-Item -LiteralPath 'node_modules/helder/LICENSE' -Destination (Join-Path $notices.FullName 'helder.txt')
    Copy-Item -LiteralPath 'node_modules/@helder.build/win32-x64/LICENSE.libuv',
        'node_modules/@helder.build/win32-x64/LICENSE.mbedtls' -Destination $notices.FullName
} finally {
    Pop-Location
}
