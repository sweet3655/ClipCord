# NSIS must be supplied by the builder. Nothing is downloaded or installed.
param([string]$MakeNSIS = 'makensis.exe', [switch]$UseExistingBuild)
$ErrorActionPreference = 'Stop'
$compiler = (Get-Command $MakeNSIS -CommandType Application -ErrorAction Stop).Source
Push-Location $PSScriptRoot
try {
    if (!$UseExistingBuild) { & .\build.ps1 }
    $app = (Get-Item -LiteralPath 'build\CordShelf.exe').VersionInfo
    if ($app.ProductName -ne 'CordShelf' -or $app.ProductVersion -ne ('v' + (Select-String -Path src/Version.cs -Pattern 'Number = "([0-9.]+)"').Matches[0].Groups[1].Value)) { throw 'Check the CordShelf product version' }
    & $compiler /INPUTCHARSET UTF8 /V2 /WX "/DVERSION=$($app.ProductVersion.Substring(1))" 'installer\CordShelf.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'NSIS build failed' }
    $setup = Get-Item -LiteralPath ('build\CordShelf-' + $app.ProductVersion + '-Setup.exe')
    if ($setup.VersionInfo.ProductVersion -ne $app.ProductVersion) { throw 'Inconsistent installer version' }
    Write-Host "Built $($setup.FullName)"
}
finally { Pop-Location }
