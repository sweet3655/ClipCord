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
$old = Join-Path $root 'ClipCord App'
$oldBin = Join-Path $old 'ClipCord.exe'
$oldDoc = Join-Path $old 'USAGE.txt'
$oldMenu = Join-Path $root 'ClipCord Menu.lnk'
$oldDesk = Join-Path $root 'ClipCord Desktop.lnk'
$legacy = "$key\Legacy"
$approved = "$key\Approved"
$zhDesk = Join-Path $root 'ClipCord 图绳 Desktop.lnk'
$zhMenu = Join-Path $root 'ClipCord 图绳 Menu.lnk'
$launcher = New-Object -ComObject WScript.Shell

function Assert-CordShelfSetup([bool]$condition, [string]$reason) {
    if (!$condition) { throw "Installer test failed - $reason" }
}
function Invoke-CordShelfSetup([string]$path, [int]$expected = 0, [string]$options = '/S') {
    $proc = Start-Process -FilePath $path -WorkingDirectory $root -WindowStyle Hidden -ArgumentList $options -PassThru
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
    if (!(Test-Path -LiteralPath $login)) { New-Item -ItemType RegistryKey -Path $login -Force | Out-Null }
    New-ItemProperty -LiteralPath $login -Name CordShelf -PropertyType String -Value $value -Force | Out-Null
}

Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path $root | Out-Null
    if (!(Test-Path -LiteralPath 'build\CordShelf.exe')) { & .\build.ps1 }
    $version = (Get-Item 'build/CordShelf.exe').VersionInfo.ProductVersion.Substring(1)
    & $compiler /INPUTCHARSET UTF8 /V2 /WX "/DVERSION=$version" "/DQA_DIR=$root" "/DQA_ID=$id" 'installer\CordShelf.nsi'
    if ($LASTEXITCODE -ne 0) { throw 'QA build failed' }
    $setup = (Resolve-Path -LiteralPath 'build\CordShelf-Setup-QA.exe').Path

    $guard = New-Object System.Threading.Mutex($false, "Local\CordShelf.QA.$id")
    try { Invoke-CordShelfSetup $setup 32 }
    finally { $guard.Dispose() }
    Assert-CordShelfSetup (!(Test-Path -LiteralPath $folder) -and !(Test-Path -LiteralPath $arp)) 'guard should not install'
    Write-Host 'PASS running application blocks installation without touching its files.'

    New-Item -ItemType Directory -Path $old | Out-Null
    foreach ($name in 'ClipCord.exe','Uninstall.exe','keep.txt') {
        [IO.File]::WriteAllText((Join-Path $old $name),'keep')
    }
    New-Item -Path $legacy -Force | Out-Null
    Set-ItemProperty $legacy DisplayName 'ClipCord'
    Set-ItemProperty $legacy InstallLocation $old
    Set-ItemProperty $legacy UninstallString ('"' + $old + '\Uninstall.exe"')
    New-Item -Path $login -Force | Out-Null
    Set-ItemProperty $login ClipCord ('"' + $oldBin + '"')
    Set-CordShelfTestLink $oldDesk $oldBin
    Set-CordShelfTestLink $oldMenu (Join-Path $old 'keep.txt')
    $guard = New-Object System.Threading.Mutex($false, "Local\ClipCord.QA.$id")
    try { Invoke-CordShelfSetup $setup 32 }
    finally { $guard.Dispose() }
    Assert-CordShelfSetup ((Test-Path $oldBin) -and !(Test-Path $folder)) 'ClipCord running'
    Invoke-CordShelfSetup $setup 0 '/S /KEEPCLIPCORD'
    Assert-CordShelfSetup ((Test-Path $bin) -and (Test-Path $oldBin) -and (Test-Path "$old\Uninstall.exe") -and (Test-Path $legacy)) 'keep ClipCord installation'
    Assert-CordShelfSetup ($launcher.CreateShortcut($oldDesk).TargetPath -eq $oldBin -and (Test-Path $oldMenu)) 'keep ClipCord shortcuts'
    Assert-CordShelfSetup (!(Get-CordShelfTestRun) -and (Get-ItemProperty $login).ClipCord -eq ('"' + $oldBin + '"')) 'keep only ClipCord startup'
    Remove-CordShelfTestInstall
    Assert-CordShelfSetup ((Test-Path $oldBin) -and (Test-Path $legacy)) 'removing CordShelf keeps ClipCord'
    Write-Host 'PASS optional coexistence without duplicate startup.'
    foreach ($value in @(('"' + $bin + '"'),$bin)) {
        Set-CordShelfTestRun $value
        Invoke-CordShelfSetup $setup 0 '/S /KEEPCLIPCORD'
        Assert-CordShelfSetup (!(Get-CordShelfTestRun) -and (Get-ItemProperty $login).ClipCord -eq ('"' + $oldBin + '"')) 'two enabled startup entries'
        Remove-CordShelfTestInstall
    }
    Set-CordShelfTestRun $foreign
    Invoke-CordShelfSetup $setup 0 '/S /KEEPCLIPCORD'
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq $foreign -and (Get-ItemProperty $login).ClipCord) 'portable startup silently changed'
    Remove-CordShelfTestInstall
    Remove-ItemProperty -LiteralPath $login -Name CordShelf
    Write-Host 'PASS two enabled startup entries resolved for quoted and bare installation paths, portable Run preserved.'

    # A conflicting replacement shortcut must not switch login or remove the old app.
    Set-CordShelfTestLink $menu (Join-Path $old 'keep.txt')
    Invoke-CordShelfSetup $setup 7
    Assert-CordShelfSetup (!(Get-CordShelfTestRun) -and (Get-ItemProperty $login).ClipCord -and (Test-Path $oldBin)) 'conflicting shortcut modified startup'
    Assert-CordShelfSetup ($launcher.CreateShortcut($menu).TargetPath -eq (Join-Path $old 'keep.txt')) 'foreign shortcut replaced'
    Remove-CordShelfTestInstall
    Remove-Item -LiteralPath $menu
    $busy = [IO.File]::Open($oldBin, 'Open', 'Read', 'Read')
    try { Invoke-CordShelfSetup $setup 7 } finally { $busy.Dispose() }
    Assert-CordShelfSetup ((Test-Path $oldBin) -and (Test-Path "$old\Uninstall.exe") -and (Test-Path $legacy) -and (Test-Path $oldDesk)) 'locked legacy lost its uninstaller'
    Assert-CordShelfSetup (!(Get-CordShelfTestRun) -and (Get-ItemProperty $login).ClipCord) 'duplicate startup after lock'
    Remove-CordShelfTestInstall
    Write-Host 'PASS shortcut conflict and locked legacy preserve startup and uninstaller.'
    $loginFailure = Join-Path $root 'simulate-login-restore-failure'
    [IO.File]::WriteAllText($loginFailure,'QA only')
    try { Invoke-CordShelfSetup $setup 8 } finally { Remove-Item -LiteralPath $loginFailure }
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq 'QA mismatch' -and (Get-ItemProperty $login).ClipCord -and (Test-Path $oldBin)) 'early login recovery failure'
    Remove-ItemProperty -LiteralPath $login -Name CordShelf
    Remove-CordShelfTestInstall
    Write-Host 'PASS startup rollback mismatch before staging reports recovery failure (exit 8).'
    [IO.File]::WriteAllText($oldDoc,'original')
    foreach($locked in @($oldDoc, (Join-Path $old 'Uninstall.exe'),$oldDesk)) {
        $busy=[IO.File]::Open($locked,'Open','Read','Read')
        try { Invoke-CordShelfSetup $setup 7 } finally { $busy.Dispose() }
        Assert-CordShelfSetup ((Test-Path $oldBin) -and (Test-Path "$old\Uninstall.exe") -and (Test-Path $legacy) -and (Test-Path $oldDesk) -and [IO.File]::ReadAllText($oldDoc) -eq 'original') 'staged legacy restore'
        Assert-CordShelfSetup (!(Get-CordShelfTestRun) -and (Get-ItemProperty $login).ClipCord) 'restore login on late lock'
        Remove-CordShelfTestInstall
    }
    Write-Host 'PASS locked manual, uninstaller and shortcut leave original app, documents and startup intact.'
    $readonly = Get-Item -LiteralPath $oldDesk
    $readonly.IsReadOnly = $true
    try { Invoke-CordShelfSetup $setup 7 } finally { $readonly.IsReadOnly = $false }
    Assert-CordShelfSetup ((Test-Path $legacy) -and (Test-Path $oldBin) -and (Get-ItemProperty $login).ClipCord) 'read-only desktop shortcut'
    Remove-CordShelfTestInstall
    $failure = Join-Path $root 'simulate-late-failure'
    [IO.File]::WriteAllText($failure,'QA only')
    try { Invoke-CordShelfSetup $setup 7 } finally { Remove-Item -LiteralPath $failure }
    Assert-CordShelfSetup ([IO.File]::ReadAllText($oldBin) -eq 'keep' -and [IO.File]::ReadAllText($oldDoc) -eq 'original' -and (Test-Path "$old\Uninstall.exe")) 'restore after partial delete'
    Assert-CordShelfSetup ((Test-Path $legacy) -and (Test-Path $oldDesk) -and !(Get-CordShelfTestRun) -and (Get-ItemProperty $login).ClipCord) 'restore metadata on late failure'
    Remove-CordShelfTestInstall
    Write-Host 'PASS read-only legacy link and rollback after staged EXE deletion.'
    $linkFailure = Join-Path $root 'simulate-link-delete-failure'
    $beforeHash = (Get-FileHash -LiteralPath $oldDesk).Hash
    [IO.File]::WriteAllText($linkFailure,'QA only')
    try { Invoke-CordShelfSetup $setup 7 } finally { Remove-Item -LiteralPath $linkFailure }
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath $oldDesk).Hash -eq $beforeHash -and (Test-Path $oldBin) -and
        @(Get-ChildItem -LiteralPath $old -Directory -Force).Count -eq 0) 'unchanged shortcut falsely reported as conflict'
    Remove-CordShelfTestInstall
    Write-Host 'PASS rollback after shortcut backup with original still present.'
    $conflict = Join-Path $root 'simulate-restore-conflict'
    [IO.File]::WriteAllText($conflict,'new file')
    try { Invoke-CordShelfSetup $setup 8 } finally { Remove-Item -LiteralPath $conflict }
    $backups = @(Get-ChildItem -LiteralPath $old -Directory -Force)
    Assert-CordShelfSetup ($backups.Count -eq 1) 'retained recovery directory'
    $recovery = $backups[0].FullName
    Assert-CordShelfSetup ($backups[0].Parent.FullName -eq $old -and !($backups[0].Attributes -band [IO.FileAttributes]::ReparsePoint)) 'recovery directory outside fixture'
    $backupExe = Join-Path $recovery 'legacy-ClipCord.exe'
    Assert-CordShelfSetup ([IO.File]::ReadAllText($oldBin) -eq 'new file' -and [IO.File]::ReadAllText($backupExe) -eq 'keep') 'conflicting restore lost a file'
    Assert-CordShelfSetup ((Test-Path $legacy) -and (Test-Path $oldDesk) -and (Get-ItemProperty $login).ClipCord -and !(Get-CordShelfTestRun)) 'conflict metadata'
    Assert-CordShelfSetup ([IO.File]::ReadAllText($oldDoc) -eq 'original' -and (Test-Path "$old\Uninstall.exe")) 'other files not restored'
    Remove-CordShelfTestInstall
    [IO.File]::WriteAllText($oldBin,[IO.File]::ReadAllText($backupExe))
    foreach ($name in 'legacy-ClipCord.exe','legacy-USAGE.txt','legacy-Uninstall.exe','link-desktop.lnk') {
        Remove-Item -LiteralPath (Join-Path $recovery $name)
    }
    [IO.Directory]::Delete($recovery,$false)
    Write-Host 'PASS rollback collision preserves both files, durable recovery directory, restored shortcut and login.'
    Invoke-CordShelfSetup $setup
    Assert-CordShelfSetup (!(Test-Path $oldBin) -and !(Test-Path $legacy) -and !(Test-Path $oldDesk) -and !(Test-Path "$old\Uninstall.exe")) 'legacy cleanup'
    Assert-CordShelfSetup ((Test-Path "$old\keep.txt") -and (Test-Path $oldMenu)) 'legacy user files'
    Assert-CordShelfSetup ($launcher.CreateShortcut($desk).TargetPath -eq $bin -and $launcher.CreateShortcut($menu).TargetPath -eq $bin) 'legacy shortcuts'
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq ('"' + $bin + '"') -and !(Get-ItemProperty $login).ClipCord) 'legacy login'
    Remove-CordShelfTestInstall
    Write-Host 'PASS ClipCord upgrade, lock, login, shortcuts and file preservation.'

    # Recreate the first Chinese release and a disabled StartupApproved entry.
    foreach ($name in 'ClipCord.exe','Uninstall.exe','使用说明.txt','拖放自测.html') {
        [IO.File]::WriteAllText((Join-Path $old $name),'test')
    }
    New-Item -Path $legacy -Force | Out-Null
    Set-ItemProperty $legacy DisplayName 'ClipCord 图绳'
    Set-ItemProperty $legacy InstallLocation $old
    Set-ItemProperty $legacy UninstallString ('"' + $old + '\Uninstall.exe"')
    New-Item -Path $login -Force | Out-Null
    Set-ItemProperty $login ClipCord ('"' + $oldBin + '"')
    New-Item -Path $approved -Force | Out-Null
    New-ItemProperty $approved -Name ClipCord -PropertyType Binary -Value ([byte[]](3,0,0,0,1,0,0,0,0,0,0,0)) | Out-Null
    Set-CordShelfTestLink $zhDesk $oldBin
    Set-CordShelfTestLink $zhMenu $oldBin
    Set-CordShelfTestRun ('"' + $bin + '"')
    Assert-CordShelfSetup ((Get-ItemProperty $login).ClipCord -and (Get-CordShelfTestRun)) 'coexistence fixture missing Run values'
    Invoke-CordShelfSetup $setup 0 '/S /KEEPCLIPCORD'
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq ('"' + $bin + '"')) 'disabled ClipCord erased current login'
    Assert-CordShelfSetup ((Get-ItemProperty $login).ClipCord -eq ('"' + $oldBin + '"')) 'coexistence erased disabled ClipCord'
    Remove-CordShelfTestInstall
    Invoke-CordShelfSetup $setup
    Assert-CordShelfSetup (!(Get-CordShelfTestRun) -and !(Get-ItemProperty $login).ClipCord) 'disabled old startup enabled'
    Assert-CordShelfSetup (!(Test-Path $zhDesk) -and !(Test-Path $zhMenu) -and !(Test-Path $oldBin) -and !(Test-Path "$old\使用说明.txt") -and !(Test-Path "$old\拖放自测.html") -and (Test-Path $desk)) 'early Chinese migration'
    Remove-CordShelfTestInstall
    Write-Host 'PASS early Chinese release, disabled Task Manager startup and old filenames.'

    New-Item -Path $arp -Force | Out-Null
    Set-ItemProperty $arp InstallLocation $old
    Invoke-CordShelfSetup $setup 5
    Set-ItemProperty $arp InstallLocation (Join-Path $root 'missing')
    Set-ItemProperty $login ClipCord '"C:\Other\Unrelated.exe"'
    $guard = New-Object System.Threading.Mutex($false, "Local\ClipCord.QA.$id")
    try { Invoke-CordShelfSetup $setup } finally { $guard.Dispose() }
    Assert-CordShelfSetup ((Test-Path $bin) -and (Get-ItemProperty $login).ClipCord -eq '"C:\Other\Unrelated.exe"') 'stale registration and unrelated Run'
    Remove-CordShelfTestInstall
    Remove-ItemProperty -LiteralPath $login -Name ClipCord
    Write-Host 'PASS stale alternate location, real alternate location, foreign ClipCord login and unused mutex.'
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    [IO.File]::WriteAllText($bin,'existing file')
    Invoke-CordShelfSetup $setup 5
    Assert-CordShelfSetup ([IO.File]::ReadAllText($bin) -eq 'existing file') 'collision'
    Remove-Item -LiteralPath $bin
    Invoke-CordShelfSetup $setup
    $info = Get-ItemProperty -LiteralPath $arp
    Assert-CordShelfSetup ($info.InstallLocation -eq $folder -and $info.DisplayVersion -eq $version -and $info.UninstallString -eq ('"' + $uninstall + '"')) 'uninstall details'
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath $bin).Hash -eq (Get-FileHash -LiteralPath 'build\CordShelf.exe').Hash) 'changed exe'
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath (Join-Path $folder 'USAGE.txt')).Hash -eq (Get-FileHash -LiteralPath 'docs\usage.md').Hash) 'documentation (en)'
    Assert-CordShelfSetup ((Get-FileHash -LiteralPath (Join-Path $folder 'USAGE.zh-CN.txt')).Hash -eq (Get-FileHash -LiteralPath 'docs\usage.zh-CN.md').Hash) 'documentation (zh-CN)'
    foreach ($name in @('LICENSE','drag-and-drop-test-拖放自测.html')) {
        Assert-CordShelfSetup ((Get-FileHash -LiteralPath (Join-Path $folder $name)).Hash -eq (Get-FileHash -LiteralPath $name).Hash) $name
    }
    Assert-CordShelfSetup ((Test-Path -LiteralPath $menu) -and $launcher.CreateShortcut($menu).TargetPath -eq $bin) 'start link'
    Assert-CordShelfSetup (!(Test-Path -LiteralPath $desk) -and (Get-CordShelfTestRun) -eq ('"' + $bin + '"')) 'default startup and desktop'
    New-ItemProperty $approved -Name CordShelf -PropertyType Binary -Value ([byte[]](3,0,0,0,1,0,0,0,0,0,0,0)) -Force | Out-Null
    Set-CordShelfTestRun $foreign
    Invoke-CordShelfSetup $setup
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq $foreign -and (Get-ItemProperty $approved).CordShelf[0] -eq 3) 'preserve disabled CordShelf autostart'
    Remove-ItemProperty -LiteralPath $approved -Name CordShelf
    Write-Host 'PASS same-name reinstall respects disabled StartupApproved.'
    Remove-ItemProperty -LiteralPath $login -Name CordShelf
    Invoke-CordShelfSetup $setup
    Assert-CordShelfSetup (!(Get-CordShelfTestRun)) 'reinstall respects disabled startup'
    Write-Host 'PASS clean installation into path with spaces, registry, start link, exact binaries and default startup and opt-out.'

    Set-CordShelfTestLink $desk $bin
    Set-CordShelfTestRun $foreign
    Set-ItemProperty -LiteralPath $arp -Name DisplayVersion -Value '9.0.0'
    Invoke-CordShelfSetup $setup 4
    Set-ItemProperty -LiteralPath $arp -Name DisplayVersion -Value '0.9.0'
    Invoke-CordShelfSetup $setup
    Assert-CordShelfSetup ((Get-CordShelfTestRun) -eq ('"' + $bin + '"') -and (Test-Path -LiteralPath $desk)) 'upgrade options'
    Assert-CordShelfSetup ((Get-ItemProperty -LiteralPath $arp).DisplayVersion -eq $version) 'upgrade version'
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
    if ($oldDoc -and (Test-Path -LiteralPath $oldDoc)) { Remove-Item -LiteralPath $oldDoc }
    foreach ($path in @($zhDesk,$zhMenu,(Join-Path $old '使用说明.txt'),(Join-Path $old '拖放自测.html'),$oldMenu,$oldDesk,$oldBin,(Join-Path $old 'keep.txt'),(Join-Path $old 'Uninstall.exe'),$menu,$desk,$bin,$uninstall,$keep,(Join-Path $folder 'LICENSE'),(Join-Path $folder 'USAGE.txt'),(Join-Path $folder 'USAGE.zh-CN.txt'),(Join-Path $folder 'drag-and-drop-test-拖放自测.html'))) {
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    foreach ($path in @($old,$folder,$root)) {
        if ([IO.Directory]::Exists($path) -and [IO.Directory]::GetFileSystemEntries($path).Length -eq 0) { [IO.Directory]::Delete($path) }
    }
    foreach ($path in @($approved,$legacy,$login,$arp,$key,'HKCU:\Software\CordShelf-SetupTests')) {
        if ((Test-Path -LiteralPath $path) -and (Get-Item -LiteralPath $path).SubKeyCount -eq 0) {
            if ($path -ne 'HKCU:\Software\CordShelf-SetupTests' -or (Get-Item -LiteralPath $path).ValueCount -eq 0) { Remove-Item -LiteralPath $path }
        }
    }
    Pop-Location
}
