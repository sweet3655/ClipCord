# Isolated installer test. Uses a private temp folder, temporary HKCU test
# keys and a private mutex. No real startup entries or desktop links.
param([string]$MakeNSIS = 'makensis.exe')
$ErrorActionPreference = 'Stop'
$compiler = (Get-Command $MakeNSIS -CommandType Application -ErrorAction Stop).Source
$id = [Guid]::NewGuid().ToString('N')
$root = Join-Path ([IO.Path]::GetTempPath()) ("CordShelf-Setup-" + $id)
$folder = Join-Path $root 'CordShelf App'
$menu = Join-Path $root 'Start Menu.lnk'
$desk = Join-Path $root 'Desktop.lnk'
$bin = Join-Path $folder 'CordShelf.exe'
$uninstall = Join-Path $folder 'Uninstall.exe'
$key = "HKCU:\Software\CordShelf-SetupTests\$id"
$arp = "$key\Uninstall"
$login = "$key\Run"
$foreign = '"C:\Portable\CordShelf.exe"'
$keep = Join-Path $folder 'user-saved-file.txt'
$launcher = New-Object -ComObject WScript.Shell

function Assert-CordShelfSetup([bool]$condition, [string]$reason) {
    if (!$condition) { throw "Installer test failed - $reason" }
}
function Invoke-CordShelfSetup([string]$path, [int]$expected = 0) {
    $proc = Start-Process -FilePath $path -WorkingDirectory $root -WindowStyle Hidden -ArgumentList '/S' -PassThru
    if (!$proc.WaitForExit(20000)) { throw 'Test timeout' }
    Assert-CordShelfSetup ($proc.ExitCode -eq $expected) "$path exited $($proc.ExitCode), expected $expected"
}
function Remove-CordShelfTestInstall {
    Invoke-CordShelfSetup $uninstall
    $until = [DateTime]::UtcNow.AddSeconds(15)
    while (((Test-Path -LiteralPath $arp) -or (Test-Path -LiteralPath $uninstall)) -and [DateTime]::UtcNow -lt $until) {
        Start-Sleep -Milliseconds 120
    }
    Assert-CordShelfSetup (!(Test-Path -LiteralPath $arp) -and !(Test-Path -LiteralPath $uninstall) -and !(Test-Path -LiteralPath $bin)) 'uninstall or registration'
}
function Get-CordShelfTestRun {
    return (Get-ItemProperty -LiteralPath $login -Name CordShelf -ErrorAction SilentlyContinue).CordShelf
}
function Set-CordShelfTestLink([string]$location, [string]$target) {
    $shortcut = $launcher.CreateShortcut($location)
    $shortcut.TargetPath = $target
    $shortcut.Save()
}
function Set-CordShelfTestRun([string]$value) {
    New-Item -ItemType RegistryKey -Path $login -Force | Out-Null
    New-ItemProperty -LiteralPath $login -Name CordShelf -PropertyType String -Value $value -Force | Out-Null
}

Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    if (!(Test-Path -LiteralPath 'build\CordShelf.exe')) { & .\build.ps1 }
    & $compiler /V2 /WX "/DQA_DIR=$root" "/DQA_ID=$id" 'installer\CordShelf.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'QA build failed' }
    $setup = (Resolve-Path -LiteralPath 'build\CordShelf-Setup-QA.exe').Path

    $guard = New-Object System.Threading.Mutex($false, "Local\CordShelf.QA.$id")
    try { Invoke-CordShelfSetup $setup 32 }
    finally { $guard.Dispose() }
    Assert-CordShelfSetup (!(Test-Path -LiteralPath $folder) -and !(Test-Path -LiteralPath $arp)) 'guard should not install'
    Write-Host 'PASS running application blocks installation without touching its files.'

    New-Item -ItemType Directory -Path $folder | Out-Null
    [IO.File]::WriteAllText($bin,'existing file')
    Invoke-CordShelfSetup $setup 5
    Assert-CordShelfSetup ([IO.File]::ReadAllText($bin) -eq 'existing file') 'collision'
    Remove-Item -LiteralPath $bin
    Invoke-CordShelfSetup $setup
    $info = Get-ItemProperty -LiteralPath $arp
    Assert-CordShelfSetup ($info.InstallLocation -eq $folder -and $info.DisplayVersion -eq '1.0.1' -and $info.UninstallString -eq ('"' + $uninstall + '"')) 'uninstall details'
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath $bin).Hash -eq (Get-FileHash -LiteralPath 'build\CordShelf.exe').Hash) 'changed exe'
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath (Join-Path $folder 'USAGE.txt')).Hash -eq (Get-FileHash -LiteralPath 'docs\usage.md').Hash) 'documentation (en)'
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath (Join-Path $folder 'USAGE.zh-CN.txt')).Hash -eq (Get-FileHash -LiteralPath 'docs\usage.zh-CN.md').Hash) 'documentation (zh-CN)'
    foreach ($name in @('LICENSE','drag-and-drop-test-拖放自测.html')) {
        Assert-CordShelfSetup ((Get-FileHash -LiteralPath (Join-Path $folder $name)).Hash -eq (Get-FileHash -LiteralPath $name).Hash) $name
    }
    Assert-CordShelfSetup ((Test-Path -LiteralPath $menu) -and $launcher.CreateShortcut($menu).TargetPath -eq $bin) 'start link'
    Assert-CordShelfSetup (!(Test-Path -LiteralPath $desk) -and !(Get-CordShelfTestRun)) 'default startup and desktop'
    Write-Host 'PASS clean installation into path with spaces, registry, start link, exact binaries and optional items off.'

    Set-CordShelfTestLink $desk $bin
    Set-CordShelfTestRun $foreign
    Set-ItemProperty -LiteralPath $arp -Name DisplayVersion -Value '9.0.0'
    Invoke-CordShelfSetup $setup 4
    Set-ItemProperty -LiteralPath $arp -Name DisplayVersion -Value '0.9.0'
    Invoke-CordShelfSetup $setup
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq ('"' + $bin + '"') -and (Test-Path -LiteralPath $desk)) 'upgrade options'
    Assert-CordShelfSetup ((Get-ItemProperty -LiteralPath $arp).DisplayVersion -eq '1.0.1') 'upgrade version'
    Remove-CordShelfTestInstall
    Assert-CordShelfSetup (!(Test-Path -LiteralPath $menu) -and !(Test-Path -LiteralPath $desk) -and !(Get-CordShelfTestRun)) 'shortcut or Run entry left behind'
    Write-Host 'PASS upgrade, downgrade protection, existing startup preference, owned link and startup removal.'

    Invoke-CordShelfSetup $setup
    [IO.File]::WriteAllText($keep,'keep')
    Set-CordShelfTestLink $menu $keep
    Set-CordShelfTestRun $foreign
    Remove-CordShelfTestInstall
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq $foreign -and (Test-Path -LiteralPath $menu) -and $launcher.CreateShortcut($menu).TargetPath -eq $keep -and [IO.File]::ReadAllText($keep) -eq 'keep') 'foreign files, shortcuts or login entry'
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
    foreach ($path in @($login,$arp,$key,'HKCU:\Software\CordShelf-SetupTests')) {
        if ((Test-Path -LiteralPath $path) -and (Get-Item -LiteralPath $path).SubKeyCount -eq 0) {
            if ($path -ne 'HKCU:\Software\CordShelf-SetupTests' -or (Get-Item -LiteralPath $path).ValueCount -eq 0) { Remove-Item -LiteralPath $path }
        }
    }
    Pop-Location
}
