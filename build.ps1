$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw 'Install .NET Framework 4.8 to build Coding Presence.' }
$source = @(Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Select-Object -ExpandProperty FullName)
$icon = Join-Path $PSScriptRoot 'assets\icon.ico'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
foreach ($platform in 'x64', 'x86') {
    $exe = Join-Path $dist "CodingPresence.Windows.$platform.exe"
    & $compiler /nologo /target:winexe /optimize+ "/platform:$platform" "/win32icon:$icon" "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll $source
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $platform" }
}
Get-ChildItem $dist -Filter '*.exe' | Get-FileHash -Algorithm SHA256 | ForEach-Object {
    "$($_.Hash.ToLowerInvariant())  $(Split-Path $_.Path -Leaf)"
} | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding Ascii
