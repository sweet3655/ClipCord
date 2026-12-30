$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$fw = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fw "WPF"
New-Item -ItemType Directory -Force build | Out-Null
$refs = @(
    "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll", "/r:$wpf\WindowsBase.dll",
    "/r:$fw\System.Xaml.dll", "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll",
    "/r:Microsoft.VisualBasic.dll", "/r:System.dll", "/r:System.Core.dll"
)
& .\build.ps1 -ManifestOnly
& "$fw\csc.exe" /nologo /optimize+ /define:TEST_CORDSHELF /target:exe /platform:x86 /main:CordShelf.PreviewTests /out:build\PreviewTests.exe /win32manifest:build\app.manifest $refs (Get-ChildItem src\*.cs).FullName (Get-ChildItem tests\*.cs).FullName
if ($LASTEXITCODE) { throw "Test build failed" }
& build\PreviewTests.exe
if ($LASTEXITCODE) { throw "Preview tests failed" }

# Exercise production Line and Sounds with no real dialogs, audio or recycling.
$audioSources = (Get-ChildItem src\*.cs -Exclude 'Prompts.cs','SafeRecycle.cs').FullName
& "$fw\csc.exe" /nologo /optimize+ /define:TEST_CORDSHELF /define:TEST_SOUNDS /target:exe /platform:x86 /main:CordShelf.CountAudit /out:build\SoundTests.exe $refs $audioSources tests\SoundTests.cs
if ($LASTEXITCODE) { throw "Sound test build failed" }
& build\SoundTests.exe
if ($LASTEXITCODE) { throw "Sound tests failed" }
