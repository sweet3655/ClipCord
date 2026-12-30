# Build and verify the three GitHub assets plus a SHA-256 manifest.
# Windows PowerShell 5.1 or PowerShell 7, .NET Framework 4.8 and NSIS 3.13.
param([string]$MakeNSIS = 'makensis.exe')
$ErrorActionPreference = 'Stop'
$compiler = (Get-Command $MakeNSIS -CommandType Application -ErrorAction Stop).Source
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tag = 'v' + (Select-String -Path (Join-Path $PSScriptRoot 'src/Version.cs') -Pattern 'Number = "([0-9.]+)"').Matches[0].Groups[1].Value
$stage = $null
$prefix = "CordShelf-$tag"
Push-Location $PSScriptRoot
try {
    & .\build.ps1
    & .\test.ps1
    & .\test-installer.ps1 -MakeNSIS $compiler

    & .\build-installer.ps1 -MakeNSIS $compiler -UseExistingBuild
    $root = (Get-Location).Path
    $stage = Join-Path $root ('build\pack-' + [Guid]::NewGuid().ToString('N'))
    $portable = Join-Path $stage 'portable'
    $source = Join-Path $stage 'source'
    $out = Join-Path $root "dist\$tag"
    foreach ($folder in @($portable,$source,$out)) {
        New-Item -Path $folder -ItemType Directory -Force | Out-Null
    }
    foreach ($file in @('build\CordShelf.exe','LICENSE','drag-and-drop-test-拖放自测.html')) {
        Copy-Item -LiteralPath $file -Destination $portable
    }
    Copy-Item -LiteralPath 'docs\usage.md' -Destination (Join-Path $portable 'USAGE.txt')
    Copy-Item -LiteralPath 'docs\usage.zh-CN.md' -Destination (Join-Path $portable 'USAGE.zh-CN.txt')

    # Allow-list sources, never ship a local profile, trace, config or test output.
    $files = @('.gitignore','LICENSE','README.md','README.zh-CN.md','RELEASE.md','build.cmd','build.ps1','test.ps1',
               'build-installer.ps1','test-installer.ps1','pack-release.ps1','drag-and-drop-test-拖放自测.html',
               'src\app.manifest','installer\CordShelf.nsi','docs\icon.png','docs\preview.png','docs\preview.zh-CN.png',
               'docs\usage.md','docs\usage.zh-CN.md')
    foreach ($dir in @('src','tests','tools')) {
        foreach ($f in (Get-ChildItem -LiteralPath $dir -Filter '*.cs' -File)) {
            $files += "$dir\$($f.Name)"
        }
    }
    foreach ($item in $files) {
        $dest = Join-Path $source $item
        New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force | Out-Null
        Copy-Item -LiteralPath $item -Destination $dest
    }
    foreach ($kind in @('Portable','Source')) {
        $tree = Join-Path $stage $kind
        $archive = Join-Path $stage "$prefix-$kind.zip"
        $expanded = Join-Path $stage "verify-$kind"
        [IO.Compression.ZipFile]::CreateFromDirectory($tree,$archive,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
        [IO.Compression.ZipFile]::ExtractToDirectory($archive,$expanded,[Text.Encoding]::UTF8)
        $originals = @(Get-ChildItem -LiteralPath $tree -File -Recurse -Force)
        $copies = @(Get-ChildItem -LiteralPath $expanded -File -Recurse -Force)
        if (!$originals.Count -or $originals.Count -ne $copies.Count) { throw "File count mismatch in $kind" }
        foreach ($file in $originals) {
            $relative = $file.FullName.Substring($tree.Length + 1)
            $test = Join-Path $expanded $relative
            if ((Get-FileHash -LiteralPath $test).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) {
                throw "Archive mismatch $relative"
            }
        }
        Write-Host "$kind verified - $($copies.Count) files"
    }
    Copy-Item -LiteralPath "build\$prefix-Setup.exe" -Destination $out -Force
    foreach ($kind in @('Portable','Source')) {
        Copy-Item -LiteralPath (Join-Path $stage "$prefix-$kind.zip") -Destination $out -Force
    }
    $checksums = foreach ($name in @("$prefix-Setup.exe","$prefix-Portable.zip","$prefix-Source.zip")) {
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $out $name)).Hash.ToLowerInvariant()
        "$hash  $name"
    }
    [IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'),($checksums -join [char]10)+[char]10,[Text.Encoding]::ASCII)
    Write-Host "Release assets ready in $out"
}
finally {
    Pop-Location
    if ($stage -and (Test-Path -LiteralPath $stage)) {
        $resolved = (Resolve-Path -LiteralPath $stage).Path
        $parent = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'build')).Path
        if ((Split-Path -Parent $resolved) -eq $parent -and (Split-Path -Leaf $resolved) -match '^pack-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
