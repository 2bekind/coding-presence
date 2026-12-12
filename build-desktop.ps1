$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& (Join-Path $root 'build.ps1')
Push-Location (Join-Path $root 'desktop')
try {
    npm ci --no-audit --no-fund
    if ($LASTEXITCODE) { throw 'Frontend dependency installation failed.' }
    npm run build
    if ($LASTEXITCODE) { throw 'Frontend build failed.' }
    $cargo = Get-Command cargo -ErrorAction SilentlyContinue
    $cargoPath = if ($cargo) { $cargo.Source } else { Join-Path $env:USERPROFILE '.cargo\bin\cargo.exe' }
    & $cargoPath build --release --locked --manifest-path src-tauri/Cargo.toml
    if ($LASTEXITCODE) { throw 'Tauri build failed.' }
    $dist = Join-Path $root 'dist\CodingPresence-Desktop'
    New-Item -ItemType Directory -Force $dist | Out-Null
    Copy-Item node_modules/@phosphor-icons/react/LICENSE (Join-Path $dist 'LICENSE-Phosphor.txt') -Force
    Copy-Item src/fonts/LICENSE-Inter.txt (Join-Path $dist 'LICENSE-Inter.txt') -Force
    Copy-Item src-tauri/target/release/coding-presence.exe (Join-Path $dist 'CodingPresence.exe') -Force
    Copy-Item (Join-Path $root 'dist\CodingPresence.Windows.x64.exe') (Join-Path $dist 'CodingPresence.Engine.exe') -Force
} finally {
    Pop-Location
}
