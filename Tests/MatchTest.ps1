param([string]$Compiler='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command csc.exe).Source}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    $stops=(Get-Content -LiteralPath Assets/Campus/places.json -Raw -Encoding utf8 | ConvertFrom-Json).stops
    $stops | ForEach-Object {
        [string]::Format([System.Globalization.CultureInfo]::InvariantCulture,'{0} {1} {2} {3}', $_.startX,$_.startY,$_.startZ,$_.yaw)
    } | Set-Content -LiteralPath Logs/battle-stops.txt -Encoding ascii
    & $Compiler /nologo /langversion:9 /optimize+ /r:System.Numerics.dll /out:Logs/MatchTest.exe Assets/Scripts/ArenaRules.cs Assets/Scripts/WalkSurface.cs Assets/Scripts/CampusField.cs Tests/MotionMath.cs Tests/MatchTest.cs
    if($LASTEXITCODE){throw 'Match test compilation failed'}
    & .\Logs\MatchTest.exe | Tee-Object -FilePath Logs/MatchTest.txt
    if($LASTEXITCODE){throw 'Match rules failed'}
} finally {Pop-Location}
