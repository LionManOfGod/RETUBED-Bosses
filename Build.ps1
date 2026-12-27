param([switch]$Trial)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$core="$root\recompdata\mods\BepInEx\core"
$refs=Get-ChildItem "$root\recompdata\game\RETUBED_Data\Managed\*.dll","$core\BepInEx.dll","$core\0Harmony.dll" | ForEach-Object { "-r:$($_.FullName)" }
$art=Get-ChildItem "$PSScriptRoot\art" -File | Sort-Object Name | ForEach-Object { "-resource:$($_.FullName),guide/$($_.Name)" }
$sources=(Get-ChildItem "$PSScriptRoot\*.cs","$PSScriptRoot\shared\*.cs" | Sort-Object FullName).FullName | Where-Object { $Trial -or $_ -notlike '*\Trial.cs' }
$out=if($Trial){"$PSScriptRoot\build\trial"}else{$PSScriptRoot}
New-Item -ItemType Directory -Force $out | Out-Null
$env:DOTNET_ROLL_FORWARD='Major'
& "$root\app\dotnet\dotnet.exe" "$root\app\tools\roslyn\tasks\net6.0\bincore\csc.dll" -noconfig -nologo -nostdlib+ -deterministic+ "-pathmap:$PSScriptRoot=/_/bosses" -target:library -optimize+ -nowarn:1701,1702,1591,0649 $(if($Trial){'-define:TRIAL'}) "-out:$out\Bosses.dll" $refs $art $sources
if ($LASTEXITCODE) { throw 'Compilation failed' }
