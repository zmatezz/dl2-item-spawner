$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$out  = Join-Path $root 'dist\DL2ItemSpawner.exe'

New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null

$sources = Get-ChildItem -Path (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$out",
    "/win32icon:$(Join-Path $root 'resources\app.ico')",
    "/win32manifest:$(Join-Path $root 'resources\app.manifest')",
    "/resource:$(Join-Path $root 'resources\items.txt.gz'),DL2ItemSpawner.items.txt.gz",
    "/resource:$(Join-Path $root 'resources\app.ico'),DL2ItemSpawner.app.ico",
    "/reference:$wpf\PresentationCore.dll",
    "/reference:$wpf\PresentationFramework.dll",
    "/reference:$wpf\WindowsBase.dll",
    '/reference:System.Xaml.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll',
    '/reference:System.Core.dll',
    '/reference:System.dll'
) + $sources

Write-Host "Compiling DL2ItemSpawner.exe..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$item = Get-Item $out
Write-Host ("SUCCESS: {0} ({1:N0} KB)" -f $item.FullName, ($item.Length / 1KB))
