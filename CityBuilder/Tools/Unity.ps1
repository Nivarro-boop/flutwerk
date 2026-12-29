[CmdletBinding()]
param(
    [ValidateSet('Setup','Preview','Release','Mac','EditMode','PlayMode','Check','QA')]
    [string] $Action='Preview',
    [string] $Editor='C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$logs=Join-Path $root 'Logs'
New-Item -ItemType Directory -Force $logs | Out-Null
if($Action -eq 'Check'){
    Push-Location (Split-Path $root)
    try{
        $cli=Join-Path (Split-Path $Editor) 'Data\DotNetSdk\dotnet.exe'
        & $cli run --project "$PSScriptRoot\Check.csproj" -c Release
        if($LASTEXITCODE -ne 0){throw 'Simulationstest fehlgeschlagen'}
    }finally{Pop-Location}
    return
}
$log=Join-Path $logs "$Action.log"
if($Action -eq 'QA'){
    $app=Join-Path $root 'Builds\Preview\Flutwerk.exe'
    $argsList="-logFile `"$log`" -screen-fullscreen 0 -screen-width 1440 -screen-height 810 -force-d3d12 -deltaQA `"$logs`""
}else{
    $app=$Editor
    $argsList="-batchmode -projectPath `"$root`" -logFile `"$log`""
    if($Action -in 'EditMode','PlayMode'){
        $argsList+=" -runTests -testPlatform $Action -testResults `"$logs\$Action.xml`""
        if($Action -eq 'EditMode'){$argsList+=' -nographics'}
    }else{
        if($Action -eq 'Mac'){$argsList+=' -buildTarget StandaloneOSX'}
        $argsList+=" -quit -force-d3d12 -executeMethod DeltaBuild.$Action"
    }
}
$job=Start-Process -FilePath $app -WindowStyle Hidden -ArgumentList $argsList -Wait -PassThru
if($job.ExitCode -ne 0){Get-Content $log -Tail 30;throw "Unity $Action ($($job.ExitCode))"}
if($Action -eq 'QA'){
    foreach($marker in 'FLUTWERK_QA','FLUTWERK_START_OK'){
        if(!(Select-String -Path $log -Pattern $marker)){throw "Player-Test unvollständig ($marker)"}
    }
    if(Select-String -Path $log -Pattern 'Exception:|Shader error|Assertion failed'){throw 'Laufzeitfehler im Player-Test'}
}
if($Action -eq 'Release'){
    # Spielfertige Kopie direkt im Projektordner, ohne die 1,8 GB Hilfsdateien zur Fehlersuche
    $game=Join-Path (Split-Path $root) 'Flutwerk'
    New-Item -ItemType Directory -Force $game | Out-Null
    Get-ChildItem "$root\Builds\Windows" | Where-Object Name -notlike '*_BackUpThisFolder_*' | Copy-Item -Destination $game -Recurse -Force
    Write-Output "Spiel liegt in $game"
}
Write-Output "OK $Action ($log)"
