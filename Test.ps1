[CmdletBinding()]
param([switch]$Plugin,[switch]$NoRestore,[string]$Game2Dir)
$ErrorActionPreference='Stop'
$project=Get-Item "$PSScriptRoot/Mod/*/*.vrgproj"
$name=$project.BaseName
function Invoke-Checked([string]$Exe, [string[]]$Arguments) {
    & $Exe @Arguments
    if($LASTEXITCODE){throw "$Exe exited with code $LASTEXITCODE"}
}

Invoke-Checked node @("$PSScriptRoot/tests/closed.cjs")
$build=@('-c','Debug','-m:1','--nologo','-v:q','-p:NuGetAudit=false')
if($NoRestore){$build+='--no-restore'}
if(!$Game2Dir){$Game2Dir=(& "$PSScriptRoot/Plugin/tools/find-game.ps1" -First).Split('|')[1]}
$physics="$PSScriptRoot/tests/physics/Physics.csproj"
Invoke-Checked dotnet (@('build',$physics,"-p:Game2Dir=$Game2Dir")+$build)
Invoke-Checked dotnet @('run','--project',$physics,'--no-build','-c','Debug')
if($Plugin){
    if(!$Game2Dir){
        $game=(& "$PSScriptRoot/Plugin/tools/find-game.ps1" -First | Select-Object -First 1) -split '\|'
        if($game[0] -ne 'Steam'){throw 'Supply -Game2Dir with the path to the retail Game2 folder.'}
        $Game2Dir=$game[1]
    }
    $pluginDir="$PSScriptRoot/Plugin/bin/Debug"
    if(Get-Process -Name SpaceEngineers2 -ErrorAction SilentlyContinue){
        $latest=Get-ChildItem "$PSScriptRoot/bin" -Directory -Filter 'build-*' | Sort-Object Name -Descending | Select-Object -First 1
        if($latest){$pluginDir="$($latest.FullName)/Plugin"}
    }
    Invoke-Checked dotnet (@('build',"$PSScriptRoot/Plugin/$name.csproj","-p:Game2Dir=$Game2Dir",'-o',$pluginDir)+$build)
    Invoke-Checked dotnet (@('build',"$PSScriptRoot/tests/compat-host/compat-host.csproj")+$build)
    $hostDll=(Get-ChildItem "$PSScriptRoot/tests/compat-host/bin/Debug" -Filter compat-host.dll -File -Recurse | Select-Object -First 1).FullName
    $result=& dotnet $hostDll "$pluginDir/$name.dll" $Game2Dir
    $result
    if($LASTEXITCODE -or ($result -match '^(WARN|OFF|CRASH|NOFEATURES)\|') -or !($result -match '^OK\|')){throw 'Plugin compatibility check failed'}
    Invoke-Checked dotnet @($hostDll,"$pluginDir/$name.dll",$Game2Dir,'--patch-check')
    if($latest){Set-Content -LiteralPath "$pluginDir/verified.txt" -Value (Get-FileHash -LiteralPath "$pluginDir/$name.dll").Hash}
}

