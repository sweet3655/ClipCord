# Builds CordShelf.exe into .\build with the C# compiler that ships with
# Windows (.NET Framework 4.8). No SDK, Visual Studio or download needed.
param([ValidateSet("x86","x64")][string]$Platform="x86", [switch]$ManifestOnly)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$fw  = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$wpf = Join-Path $fw "WPF"
if (-not (Test-Path $csc)) { throw ".NET Framework 4.x not found at $fw" }

New-Item -ItemType Directory -Force build | Out-Null
$refs = @(
  "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll", "/r:$wpf\WindowsBase.dll",
  "/r:$fw\System.Xaml.dll", "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll",
  "/r:Microsoft.VisualBasic.dll", "/r:System.dll", "/r:System.Core.dll"
)

$version = [regex]::Match((Get-Content -Raw src/Version.cs), 'Number\s*=\s*"([0-9]+\.[0-9]+\.[0-9]+)"').Groups[1].Value
if (!$version) { throw "Invalid release number" }
$manifest = [IO.File]::ReadAllText((Resolve-Path src/app.manifest)) -replace 'assemblyIdentity version="[^"]+"', ('assemblyIdentity version="' + $version + '.0"')
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'build/app.manifest'),$manifest)
if ($ManifestOnly) { return }
# 1. The icon, drawn by the same code the tray uses.
& $csc /nologo /target:exe /out:build\MakeIcon.exe /r:System.Drawing.dll tools\MakeIcon.cs src\AppIcon.cs
if ($LASTEXITCODE) { throw "MakeIcon failed" }
& build\MakeIcon.exe build\CordShelf.ico build\icon.png
Remove-Item build\MakeIcon.exe

# 2. The app.
& $csc /nologo /target:winexe "/platform:$Platform" /optimize+ /out:build\CordShelf.exe /win32icon:build\CordShelf.ico /win32manifest:build\app.manifest $refs (Get-ChildItem src\*.cs).FullName
if ($LASTEXITCODE) { throw "Build failed" }
Write-Host "Built $(Resolve-Path build\CordShelf.exe)"
