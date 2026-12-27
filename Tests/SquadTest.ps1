param([string]$Compiler='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command csc.exe).Source}
    $csc=$Compiler
    $common=@('/nologo','/langversion:9','/optimize+','/r:System.Numerics.dll','Assets/Scripts/ArenaRules.cs','Assets/Scripts/CampusField.cs','Assets/Scripts/WalkSurface.cs','Assets/Scripts/SquadWire.cs','Assets/Scripts/SquadMatch.cs','Assets/Scripts/SquadHost.cs','Assets/Scripts/SquadLink.cs','Tests/MotionMath.cs')
    & $csc @common /out:Logs/SquadTest.exe Tests/SquadTest.cs
    if($LASTEXITCODE){throw 'Compile failed'}
    & $csc @common /main:SquadPeer /out:Logs/SquadPeer.exe Tests/SquadPeer.cs Tests/SquadTest.cs
    if($LASTEXITCODE){throw 'Peer compile failed'}
    & .\Logs\SquadTest.exe
    if($LASTEXITCODE){throw 'Multiplayer regression failed'}
} finally { Pop-Location }
