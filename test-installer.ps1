# Isolated installer test. Uses a private temp folder, temporary HKCU test
# keys and a private mutex. No real startup entries or desktop links.
param([string]$MakeNSIS = 'makensis.exe')
$ErrorActionPreference = 'Stop'
$compiler = (Get-Command $MakeNSIS -CommandType Application -ErrorAction Stop).Source
$id = [Guid]::NewGuid().ToString('N')
$root = Join-Path ([IO.Path]::GetTempPath()) ("ClipCord-Setup-" + $id)
$folder = Join-Path $root 'ClipCord App'
$menu = Join-Path $root 'Start Menu.lnk'
$desk = Join-Path $root 'Desktop.lnk'
$bin = Join-Path $folder 'ClipCord.exe'
$uninstall = Join-Path $folder 'Uninstall.exe'
$key = "HKCU:\Software\ClipCord-SetupTests\$id"
$arp = "$key\Uninstall"
$login = "$key\Run"
$foreign = '"C:\Portable\ClipCord.exe"'
$keep = Join-Path $folder 'user-saved-file.txt'
$launcher = New-Object -ComObject WScript.Shell

function Assert-ClipCordSetup([bool]$condition, [string]$reason) {
    if (!$condition) { throw "Installer test failed - $reason" }
}
function Invoke-ClipCordSetup([string]$path, [int]$expected = 0) {
    $proc = Start-Process -FilePath $path -WorkingDirectory $root -WindowStyle Hidden -ArgumentList '/S' -PassThru
    if (!$proc.WaitForExit(20000)) { throw 'Test timeout' }
    Assert-ClipCordSetup ($proc.ExitCode -eq $expected) "$path exited $($proc.ExitCode), expected $expected"
}
function Remove-ClipCordTestInstall {
    Invoke-ClipCordSetup $uninstall
    $until = [DateTime]::UtcNow.AddSeconds(15)
    while (((Test-Path -LiteralPath $arp) -or (Test-Path -LiteralPath $uninstall)) -and [DateTime]::UtcNow -lt $until) {
        Start-Sleep -Milliseconds 120
    }
    Assert-ClipCordSetup (!(Test-Path -LiteralPath $arp) -and !(Test-Path -LiteralPath $uninstall) -and !(Test-Path -LiteralPath $bin)) 'uninstall or registration'
}
function Get-ClipCordTestRun {
    return (Get-ItemProperty -LiteralPath $login -Name ClipCord -ErrorAction SilentlyContinue).ClipCord
}
function Set-ClipCordTestLink([string]$location, [string]$target) {
    $shortcut = $launcher.CreateShortcut($location)
    $shortcut.TargetPath = $target
    $shortcut.Save()
}
function Set-ClipCordTestRun([string]$value) {
    New-Item -ItemType RegistryKey -Path $login -Force | Out-Null
    New-ItemProperty -LiteralPath $login -Name ClipCord -PropertyType String -Value $value -Force | Out-Null
}

Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    if (!(Test-Path -LiteralPath 'build\ClipCord.exe')) { & .\build.ps1 }
    & $compiler /V2 /WX "/DQA_DIR=$root" "/DQA_ID=$id" 'installer\ClipCord.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'QA build failed' }
    $setup = (Resolve-Path -LiteralPath 'build\ClipCord-Setup-QA.exe').Path

    $guard = New-Object System.Threading.Mutex($false, "Local\ClipCord.QA.$id")
    try { Invoke-ClipCordSetup $setup 32 }
    finally { $guard.Dispose() }
    Assert-ClipCordSetup (!(Test-Path -LiteralPath $folder) -and !(Test-Path -LiteralPath $arp)) 'guard should not install'
    Write-Host 'PASS running application blocks installation without touching its files.'

    New-Item -ItemType Directory -Path $folder | Out-Null
    [IO.File]::WriteAllText($bin,'existing file')
    Invoke-ClipCordSetup $setup 5
    Assert-ClipCordSetup ([IO.File]::ReadAllText($bin) -eq 'existing file') 'collision'
    Remove-Item -LiteralPath $bin
    Invoke-ClipCordSetup $setup
    $info = Get-ItemProperty -LiteralPath $arp
    Assert-ClipCordSetup ($info.InstallLocation -eq $folder -and $info.DisplayVersion -eq '1.0.0' -and $info.UninstallString -eq ('"' + $uninstall + '"')) 'uninstall details'
    Assert-ClipCordSetup ((Get-FileHash -LiteralPath $bin).Hash -eq (Get-FileHash -LiteralPath 'build\ClipCord.exe').Hash) 'changed exe'
    Assert-ClipCordSetup ((Get-FileHash -LiteralPath (Join-Path $folder 'USAGE.txt')).Hash -eq (Get-FileHash -LiteralPath 'docs\usage.md').Hash) 'documentation (en)'
    Assert-ClipCordSetup ((Get-FileHash -LiteralPath (Join-Path $folder 'USAGE.zh-CN.txt')).Hash -eq (Get-FileHash -LiteralPath 'docs\usage.zh-CN.md').Hash) 'documentation (zh-CN)'
    foreach ($name in @('LICENSE','drag-and-drop-test-拖放自测.html')) {
        Assert-ClipCordSetup ((Get-FileHash -LiteralPath (Join-Path $folder $name)).Hash -eq (Get-FileHash -LiteralPath $name).Hash) $name
    }
    Assert-ClipCordSetup ((Test-Path -LiteralPath $menu) -and $launcher.CreateShortcut($menu).TargetPath -eq $bin) 'start link'
    Assert-ClipCordSetup (!(Test-Path -LiteralPath $desk) -and !(Get-ClipCordTestRun)) 'default startup and desktop'
    Write-Host 'PASS clean installation into path with spaces, registry, start link, exact binaries and optional items off.'

    Set-ClipCordTestLink $desk $bin
    Set-ClipCordTestRun $foreign
    Set-ItemProperty -LiteralPath $arp -Name DisplayVersion -Value '9.0.0'
    Invoke-ClipCordSetup $setup 4
    Set-ItemProperty -LiteralPath $arp -Name DisplayVersion -Value '0.9.0'
    Invoke-ClipCordSetup $setup
    Assert-ClipCordSetup ((Get-ClipCordTestRun) -eq ('"' + $bin + '"') -and (Test-Path -LiteralPath $desk)) 'upgrade options'
    Assert-ClipCordSetup ((Get-ItemProperty -LiteralPath $arp).DisplayVersion -eq '1.0.0') 'upgrade version'
    Remove-ClipCordTestInstall
    Assert-ClipCordSetup (!(Test-Path -LiteralPath $menu) -and !(Test-Path -LiteralPath $desk) -and !(Get-ClipCordTestRun)) 'shortcut or Run entry left behind'
    Write-Host 'PASS upgrade, downgrade protection, existing startup preference, owned link and startup removal.'

    Invoke-ClipCordSetup $setup
    [IO.File]::WriteAllText($keep,'keep')
    Set-ClipCordTestLink $menu $keep
    Set-ClipCordTestRun $foreign
    Remove-ClipCordTestInstall
    Assert-ClipCordSetup ((Get-ClipCordTestRun) -eq $foreign -and (Test-Path -LiteralPath $menu) -and $launcher.CreateShortcut($menu).TargetPath -eq $keep -and [IO.File]::ReadAllText($keep) -eq 'keep') 'foreign files, shortcuts or login entry'
    Write-Host 'PASS uninstaller preserves other files, redirected links and portable autostart.'
}
finally {
    # Only the exact, generated paths of this test are eligible for cleanup.
    foreach ($path in @($menu,$desk,$bin,$uninstall,$keep,(Join-Path $folder 'LICENSE'),(Join-Path $folder 'USAGE.txt'),(Join-Path $folder 'USAGE.zh-CN.txt'),(Join-Path $folder 'drag-and-drop-test-拖放自测.html'))) {
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    foreach ($path in @($folder,$root)) {
        if ([IO.Directory]::Exists($path) -and [IO.Directory]::GetFileSystemEntries($path).Length -eq 0) { [IO.Directory]::Delete($path) }
    }
    foreach ($path in @($login,$arp,$key,'HKCU:\Software\ClipCord-SetupTests')) {
        if ((Test-Path -LiteralPath $path) -and (Get-Item -LiteralPath $path).SubKeyCount -eq 0) {
            if ($path -ne 'HKCU:\Software\ClipCord-SetupTests' -or (Get-Item -LiteralPath $path).ValueCount -eq 0) { Remove-Item -LiteralPath $path }
        }
    }
    Pop-Location
}
