[CmdletBinding()]
param(
    [ValidateSet('Prepare','Android','RebuildAndroid','Desktop','Test')] [string]$Action='Android',
    [string]$Editor='D:\GameDev\Tools\Unity\6000.3.31f1\Editor\Unity.exe'
)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
Push-Location $project
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    if($Action -eq 'Test'){
        & node Tools/validate.cjs
        if($LASTEXITCODE){throw 'Asset check failed'}
        $csc='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe'
        if(!(Test-Path $csc)){$csc=(Get-Command csc.exe).Source}
        & $csc /nologo /langversion:9 /optimize+ /out:Logs/FrameBudgetTest.exe Assets/Scripts/FrameBudget.cs Tests/FrameBudgetTest.cs
        if($LASTEXITCODE){throw 'Frame budget test compilation failed'}
        & .\Logs\FrameBudgetTest.exe
        if($LASTEXITCODE){throw 'Frame budget regression failed'}
        & $csc /nologo /langversion:9 /optimize+ /out:Logs/WalkTest.exe Assets/Scripts/WalkSurface.cs Tests/WalkTest.cs
        if($LASTEXITCODE){throw 'Walk test compilation failed'}
        & .\Logs\WalkTest.exe
        if($LASTEXITCODE){throw 'Route regression failed'}
        & .\Tests\MotionTest.ps1 -Compiler $csc
        & .\Tests\SoundTest.ps1
        & .\Tests\MatchTest.ps1 -Compiler $csc
        & .\Tests\CombatSoundTest.ps1
        & .\Tests\SquadTest.ps1 -Compiler $csc
        return
    }
    $target=if($Action -eq 'Desktop'){'Win64'}else{'Android'}
    if(!(Test-Path $Editor)){throw "Unity Editor not found at $Editor"}
    $log=Join-Path $project "Logs\$Action.log"
    $run=Start-Process -FilePath $Editor -WindowStyle Hidden -PassThru -ArgumentList @(
        '-batchmode','-nographics','-quit','-projectPath',('"{0}"' -f $project),
        '-buildTarget',$target,'-executeMethod',"WestTaihu.Editor.CampusBuild.$Action",
        '-logFile',('"{0}"' -f $log)
    )
    $run.WaitForExit()
    if($run.ExitCode -ne 0){
        Get-Content -LiteralPath $log -Tail 45
        throw "Unity exit $($run.ExitCode). See $log"
    }
    Select-String -Path $log -Pattern 'WESTTAIHU_' | ForEach-Object Line
}
finally{Pop-Location}

