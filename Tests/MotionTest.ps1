param([string]$Compiler='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command csc.exe).Source}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    & $Compiler /nologo /langversion:9 /optimize+ /r:System.Numerics.dll /out:Logs/MotionTest.exe Assets/Scripts/StudentMotion.cs Tests/MotionMath.cs Tests/MotionTest.cs
    if($LASTEXITCODE){throw 'Motion test compilation failed'}
    & .\Logs\MotionTest.exe | Tee-Object -FilePath Logs/MotionTest.txt
    if($LASTEXITCODE){throw 'Motion test failed'}
} finally {Pop-Location}
