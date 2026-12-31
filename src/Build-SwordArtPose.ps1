param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$Baseline,
    [Parameter(Mandatory=$true)][string]$Output,
    [Parameter(Mandatory=$true)][string]$WorkDir
)
$ErrorActionPreference = 'Stop'
$GameRoot = (Resolve-Path -LiteralPath $GameRoot).Path
$Baseline = (Resolve-Path -LiteralPath $Baseline).Path
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if ($Baseline -ieq $Output -or (Test-Path -LiteralPath $Output)) { throw 'Output must be a new file.' }
$expected = 'B67998C10ED956530D482F5E2533B00F6791C1D5E5740BFC2F70E402D9A03C44'
if ((Get-FileHash -LiteralPath $Baseline -Algorithm SHA256).Hash -cne $expected) { throw 'Expected the Hunter-aligned 1.2.10 local build as the base.' }
$work = (New-Item -ItemType Directory -Path $WorkDir -Force).FullName
$managed = Join-Path $GameRoot 'Hollow Knight Silksong_Data\Managed'
$core = Join-Path $GameRoot 'BepInEx\core'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$helper = Join-Path $work 'DnsSwordArtPose.helper.dll'
$merger = Join-Path $work 'MergeDnsSwordArtPose.exe'
$staged = Join-Path $work ('pose-' + [guid]::NewGuid().ToString('N') + '.dll')
$refs = @('Assembly-CSharp','Assembly-CSharp-firstpass','PlayMaker','TeamCherry.TK2D','TeamCherry.SharedUtils','UnityEngine','UnityEngine.CoreModule','netstandard') | ForEach-Object { '/r:' + (Join-Path $managed "$_.dll") }
& $csc /nologo /target:library /optimize+ "/out:$helper" $refs (Join-Path $PSScriptRoot 'DnsSwordArtPose.cs')
if ($LASTEXITCODE -ne 0) { throw 'Sword art pose compilation failed.' }
$cecil = Join-Path $core 'Mono.Cecil.dll'
Copy-Item -LiteralPath $cecil -Destination $work -Force
& $csc /nologo /optimize+ "/out:$merger" "/r:$cecil" (Join-Path $PSScriptRoot 'MergeDnsSwordArtPose.cs')
if ($LASTEXITCODE -ne 0) { throw 'Merge tool compilation failed.' }
Add-Type -Path $cecil
try {
    [void][Reflection.Assembly]::LoadFrom($merger).EntryPoint.Invoke($null, [object[]]@(,([string[]]@($Baseline, $helper, $staged, $managed, $core))))
    Move-Item -LiteralPath $staged -Destination $Output
    Get-FileHash -LiteralPath $Output -Algorithm SHA256
} finally {
    if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
}
