param(
    [Parameter(Mandatory)] [string] $Source,
    [Parameter(Mandatory)] [string] $Output,
    [string] $Bun = 'bun'
)

$ErrorActionPreference = 'Stop'
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$outputPath = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $outputPath) { throw 'Choose a new build directory.' }
New-Item -ItemType Directory -Path $outputPath | Out-Null
$archive = Join-Path $outputPath 'upstream.tar'
& git -C $sourcePath archive --format=tar "--output=$archive" 02221db622d6f42e701a6bb710fd28d76e5bef07
if ($LASTEXITCODE -ne 0) { throw 'Could not export the pinned Mini Golf Mania source.' }
& tar.exe -xf $archive -C $outputPath
if ($LASTEXITCODE -ne 0) { throw 'Could not extract the pinned mini golf source.' }
Remove-Item -LiteralPath $archive

Push-Location -LiteralPath $outputPath
try {
    # Compile the upstream Play route as a standalone app with its original engine, controls, and course.
    @"
{
  "name": "mini-golf-mania-offline",
  "private": true,
  "type": "module",
  "dependencies": {
    "@dimforge/rapier3d-compat": "0.11.2",
    "@skeletonlabs/skeleton": "2.11.0",
    "@skeletonlabs/tw-plugin": "0.2.4",
    "@sveltejs/vite-plugin-svelte": "2.5.3",
    "@tailwindcss/forms": "0.5.11",
    "autoprefixer": "10.4.21",
    "postcss": "8.5.6",
    "simplex-noise": "4.0.3",
    "svelte": "4.2.20",
    "tailwindcss": "3.4.19",
    "three": "0.155.0",
    "vite": "4.5.14"
  }
}
"@ | Set-Content -LiteralPath 'package.json' -Encoding ascii

    @'
import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';
import { svelte, vitePreprocess } from '@sveltejs/vite-plugin-svelte';

export default defineConfig({
  plugins: [svelte({ configFile: false, preprocess: vitePreprocess() })],
  resolve: { alias: { '$lib': fileURLToPath(new URL('./src/lib', import.meta.url)) } },
  publicDir: 'static',
});
'@ | Set-Content -LiteralPath 'vite.config.js' -Encoding ascii

    @"
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <link rel="icon" href="/favicon.png">
  <title>Mini Golf Mania</title>
</head>
<body data-theme="rocket">
  <div id="app"></div>
  <script type="module" src="/src/daybreak.js"></script>
</body>
</html>
"@ | Set-Content -LiteralPath 'index.html' -Encoding ascii

    @"
import './app.postcss';
import MiniGolf from './routes/play/+page.svelte';

new MiniGolf({ target: document.getElementById('app') });
"@ | Set-Content -LiteralPath 'src/daybreak.js' -Encoding ascii

    # Use system fonts offline. The game's window supplies the close button.
    $css = Join-Path $outputPath 'src/app.postcss'
    $style = [IO.File]::ReadAllText($css) -replace '(?m)^@import url\("https://fonts\.googleapis\.com/[^\r\n]*\r?\n', ''
    [IO.File]::WriteAllText($css, $style)
    $tailwind = Join-Path $outputPath 'tailwind.config.cjs'
    [IO.File]::WriteAllText($tailwind, [IO.File]::ReadAllText($tailwind).Replace("Roboto Mono'", 'Consolas'))
    $drawer = Join-Path $outputPath 'src/lib/components/play/PlayMenuDrawer.svelte'
    $menu = [IO.File]::ReadAllText($drawer) -replace '(?s)\s*<!-- Exit back to previous page -->.*?</button>\s*</div>', ''
    [IO.File]::WriteAllText($drawer, $menu)

    & $Bun install --ignore-scripts
    if ($LASTEXITCODE -ne 0) { throw 'Mini Golf Mania dependencies failed to install.' }
    & node .\node_modules\vite\bin\vite.js build --logLevel warn
    if ($LASTEXITCODE -ne 0) { throw 'The standalone Mini Golf Mania build failed.' }

    Copy-Item -LiteralPath 'LICENSE' -Destination 'dist'
    $licenses = New-Item -ItemType Directory -Path 'dist/third-party-licenses'
    foreach ($name in '@dimforge/rapier3d-compat', 'three', 'svelte', 'simplex-noise') {
        $notice = Get-ChildItem -LiteralPath "node_modules/$name" -File -Filter 'LICENSE*' | Select-Object -First 1
        if (!$notice) { throw "Missing upstream license for $name." }
        $file = ($name -split '/')[-1]
        Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenses.FullName "$file.txt")
    }
} finally {
    Pop-Location
}
