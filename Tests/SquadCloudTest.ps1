# Only run explicitly against your own deployed service.
param([string]$Compiler='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command csc.exe).Source}
    $common=@('/nologo','/langversion:9','/optimize+','/r:System.Numerics.dll','Assets/Scripts/ArenaRules.cs','Assets/Scripts/CampusField.cs','Assets/Scripts/WalkSurface.cs','Assets/Scripts/SquadWire.cs','Assets/Scripts/SquadMatch.cs','Assets/Scripts/SquadHost.cs','Assets/Scripts/SquadLink.cs','Tests/MotionMath.cs')
    & $Compiler @common /main:SquadCloudTest /out:Logs/SquadCloudTest.exe Tests/SquadCloudTest.cs Tests/SquadTest.cs
    if($LASTEXITCODE){throw 'Cloud test compile failed'}
    & .\Logs\SquadCloudTest.exe
    if($LASTEXITCODE){throw 'Cloud test failed'}
} finally { Pop-Location }
