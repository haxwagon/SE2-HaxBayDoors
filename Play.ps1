#requires -Version 7.0
[CmdletBinding()]
param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$engine=(& "$PSScriptRoot/Plugin/tools/find-game.ps1" -First | Select-Object -First 1) -split '\|'
if($engine[0] -ne 'Steam' -or $engine[2] -ne '4.1.1.97'){throw 'This build targets Steam SE2 4.1.1.97.'}
$game=$engine[1]
$root=Split-Path $game -Parent
function Assert-BayInput([string]$File){
    if(!(Test-Path -LiteralPath $File -PathType Leaf) -or !(Get-Item -LiteralPath $File).Length){throw "Missing $File. Run that project's build first."}
}
Assert-BayInput "$game/SpaceEngineers2.exe"
Assert-BayInput "$root/GameData/Vanilla/Vanilla.vrgproj"
Assert-BayInput "$root/VRage/GameData/Engine/Engine.vrgproj"
$build=Get-ChildItem "$PSScriptRoot/bin" -Directory -Filter 'build-*' | Sort-Object Name -Descending | Select-Object -First 1
$project="$($build.FullName)/HaxBayDoors"
$plugin="$PSScriptRoot/Plugin/bin/Debug/HaxBayDoors.dll"
$stage="$($build.FullName)/Plugin"
if((Test-Path "$stage/verified.txt") -and (Get-Item "$stage/HaxBayDoors.dll").LastWriteTimeUtc -gt (Get-Item $plugin).LastWriteTimeUtc){
    $plugin="$stage/HaxBayDoors.dll"
    if((Get-Content "$stage/verified.txt") -ne (Get-FileHash $plugin).Hash){throw "Unverified plugin"}
}
Assert-BayInput $plugin
foreach($file in 'definitionsets','contentcache'){Assert-BayInput "$project/Content/$file.vrb"}
$trial=Join-Path $PSScriptRoot ('bin/trial-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$options=@("-projectPaths:$project/HaxBayDoors.vrgproj","-globalProjectDirs:$root\GameData;$root\VRage\GameData","-plugins:$plugin","-appData:$trial","-startContent:EmptyWorld")
if($CheckOnly){Write-Output "Verified HaxBayDoors on $($engine[2])";return}
if(Get-Process -Name SpaceEngineers2 -ErrorAction SilentlyContinue){throw 'Close SE2 before launching another instance.'}
$null=New-Item -ItemType Directory -Path $trial
$arguments=$options|ForEach-Object {'"'+$_+'"'}
Start-Process -FilePath "$game/SpaceEngineers2.exe" -WorkingDirectory $game -ArgumentList $arguments

