[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GameDirectory,
    [ValidateSet('Build','Install','Uninstall')][string]$Action = 'Install',
    [string]$OriginalDll,
    [string]$OutputDll = (Join-Path $PSScriptRoot 'dist\DirectionalNeedleStrike.dll')
)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GameDirectory).ProviderPath
if (!(Test-Path -LiteralPath (Join-Path $game 'Hollow Knight Silksong.exe') -PathType Leaf)) { throw 'Not a Silksong game directory.' }
$dest = Join-Path $game 'BepInEx\plugins\DirectionalNeedleStrike\DirectionalNeedleStrike.dll'
$backup = $dest + '.before-f8-enhancement.bak'
$receipt = $backup + '.sha256'
$originalHash = 'C74CDA4F4121EC3FF30AD8EA2AD424759CBE04ED01AC948B5308BDD663FBB113'
function Get-Sha($file) { (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash }
function Assert-Closed {
    if (Get-Process -Name 'Hollow Knight Silksong' -ErrorAction SilentlyContinue) { throw 'Close Silksong first.' }
}
function Assert-Original($file) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Sha $file) -ne $originalHash) {
        throw 'This patch supports only the original Directional Needle Strike 1.2.10 build listed in the README.'
    }
}
if ($Action -eq 'Uninstall') {
    Assert-Closed
    Assert-Original $backup
    if (!(Test-Path -LiteralPath $receipt -PathType Leaf) -or (Get-Sha $dest) -ne (Get-Content -LiteralPath $receipt -Raw).Trim()) { throw 'The installed DLL no longer matches this installation. Restore the original backup manually if intended.' }
    $removed = $dest + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    [IO.File]::Replace($backup, $dest, $removed)
    if ((Get-Sha $dest) -ne $originalHash) { throw "Restore verification failed. Previous DLL: $removed" }
    Remove-Item -LiteralPath $removed,$receipt
    Write-Host 'Original DLL restored. Config files and saves were not removed.'
    return
}
if ($Action -eq 'Install') {
    Assert-Closed
    if (Test-Path -LiteralPath $backup) { throw 'Backup already exists. Restore your original installation before retrying.' }
    if (Test-Path -LiteralPath $receipt) { throw 'Installation receipt already exists. Inspect the plugin directory before retrying.' }
    Assert-Original $dest
}
if (!$OriginalDll) { $OriginalDll = $dest }
$original = (Resolve-Path -LiteralPath $OriginalDll).ProviderPath
Assert-Original $original
$core = Join-Path $game 'BepInEx\core'
$managed = Join-Path $game 'Hollow Knight Silksong_Data\Managed'
$cecil = Join-Path $core 'Mono.Cecil.dll'
$refs = @((Join-Path $core 'BepInEx.dll')) + @('mscorlib','netstandard','UnityEngine.CoreModule','UnityEngine.InputLegacyModule','UnityEngine.IMGUIModule','UnityEngine.TextRenderingModule' | ForEach-Object { Join-Path $managed ($_ + '.dll') })
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach ($file in ($refs + @($cecil,$csc))) { if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing prerequisite: $file" } }
$src = Join-Path $PSScriptRoot 'src'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('dns-enhancement-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $base = Join-Path $temp 'hooks.dll'
    $panel = Join-Path $temp 'SettingsPanel.build.dll'
    $merge = Join-Path $temp 'MergePanel.exe'
    $final = Join-Path $temp 'DirectionalNeedleStrike.dll'
    & (Join-Path $src 'Add-PanelHooks.ps1') -GameDirectory $game -InputDll $original -OutputDll $base | Out-Null
    & $csc /nologo /target:library /optimize+ /nostdlib+ /noconfig /codepage:65001 "/out:$panel" @($refs | ForEach-Object { "/r:$_" }) (Join-Path $src 'DnsSettingsPanel.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Panel compilation failed.' }
    Copy-Item -LiteralPath $cecil -Destination $temp
    & $csc /nologo /optimize+ "/out:$merge" "/r:$cecil" (Join-Path $src 'MergeDnsPanel.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Merger compilation failed.' }
    & $merge $base $panel $final $core $managed
    if ($LASTEXITCODE -ne 0) { throw 'Patch verification failed.' }
    $builtHash = Get-Sha $final
    if ($Action -eq 'Build') {
        $output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDll)
        if (Test-Path -LiteralPath $output) { throw "Output already exists: $output" }
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $output))
        Copy-Item -LiteralPath $final -Destination $output
        if ((Get-Sha $output) -ne $builtHash) { throw 'Output verification failed.' }
        Write-Host "Built and verified: $output"
    } else {
        $stage = $dest + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
        try {
            Copy-Item -LiteralPath $final -Destination $stage
            if ((Get-Sha $stage) -ne $builtHash) { throw 'Staging verification failed.' }
            Assert-Closed
            Assert-Original $dest
            if ((Test-Path -LiteralPath $backup) -or (Test-Path -LiteralPath $receipt)) { throw 'Backup or receipt appeared during build.' }
            [IO.File]::Replace($stage, $dest, $backup)
            if ((Get-Sha $dest) -ne $builtHash -or (Get-Sha $backup) -ne $originalHash) { throw 'Installation verification failed.' }
            [IO.File]::WriteAllText($receipt,$builtHash)
            Write-Host "Installed and backed up. In game, press F8. Backup: $backup"
        } finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage } }
    }
} finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse } }
