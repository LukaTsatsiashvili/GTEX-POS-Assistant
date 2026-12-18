[CmdletBinding()]
param([switch]$Installer, [string]$InnoCompiler)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/GTEX.PosAssistant/GTEX.PosAssistant.csproj'
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$version = [string]$projectXml.Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected numeric app version.' }
$rid = 'win-x64'
$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish/win-x64'
$portable = Join-Path $artifacts 'portable/win-x64'
$release = Join-Path $artifacts 'release'
foreach ($dir in @($publish,$portable)) {
    if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
}
New-Item -ItemType Directory -Path $release -Force | Out-Null
& dotnet publish $project -c Release -r $rid --self-contained true -o $publish -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
$source = Join-Path $publish 'GTEX.PosAssistant.exe'
if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw 'Published executable missing.' }
$unexpected = @(Get-ChildItem -LiteralPath $publish -Recurse -File | Where-Object {
    $_.FullName -ne $source -and $_.Extension -notin @('.txt','.md','.xml','.pdb')
})
if ($unexpected.Count -gt 0) { throw ("Unexpected sidecars: " + (($unexpected | ForEach-Object Name) -join ', ')) }
$exe = Join-Path $portable 'GTEX POS Assistant.exe'
Copy-Item -LiteralPath $source -Destination $exe
Get-ChildItem -LiteralPath $publish -File | Where-Object { $_.Extension -in @('.txt','.md') } | Copy-Item -Destination $portable
Copy-Item -LiteralPath (Join-Path $root 'docs/portable-readme.txt') -Destination $portable
$zip = Join-Path $release "GTEX-POS-Assistant-$version-$rid-portable.zip"
Compress-Archive -Path (Join-Path $portable '*') -DestinationPath $zip -Force
$targets = @($zip)
Write-Host "Portable EXE: $exe"
Write-Host "Portable ZIP: $zip"
if ($Installer) {
    if (!$InnoCompiler) {
        $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if ($cmd) { $InnoCompiler = $cmd.Source }
        else {
            $bases = @([Environment]::GetEnvironmentVariable('ProgramFiles(x86)'),$env:ProgramFiles,(Join-Path $env:LOCALAPPDATA 'Programs')) | Where-Object { $_ }
            foreach ($location in $bases) {
                foreach ($name in @('Inno Setup 7','Inno Setup 6')) {
                    $candidate = Join-Path (Join-Path $location $name) 'ISCC.exe'
                    if (Test-Path -LiteralPath $candidate) { $InnoCompiler = $candidate; break }
                }
                if ($InnoCompiler) { break }
            }
        }
    }
    if (!$InnoCompiler -or !(Test-Path -LiteralPath $InnoCompiler)) {
        throw 'Inno compiler not found. Portable EXE and ZIP are ready. Specify -InnoCompiler with the full ISCC.exe path.'
    }
    & $InnoCompiler "/DAppVersion=$version" (Join-Path $root 'installer/GTEX.PosAssistant.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed ($LASTEXITCODE)" }
    $setup = Join-Path $release "GTEX-POS-Assistant-$version-$rid-setup.exe"
    if (!(Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Installer output missing.' }
    $targets += $setup
    Write-Host "Installer: $setup"
}
$hashes = (@($exe) + $targets) | ForEach-Object {
    $hash = Get-FileHash -LiteralPath $_ -Algorithm SHA256
    "$($hash.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_))"
}
$hashes | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ASCII
