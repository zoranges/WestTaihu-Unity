param([string]$Compiler='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command csc.exe).Source}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    & $Compiler /nologo /langversion:9 /optimize+ /out:Logs/SoundTest.exe Assets/Scripts/CampusSound.cs Tests/SoundTest.cs
    if($LASTEXITCODE){throw 'Sound test compilation failed'}
    & .\Logs\SoundTest.exe | Tee-Object -FilePath Logs/SoundTest.txt
    if($LASTEXITCODE){throw 'Sound test failed'}
} finally {Pop-Location}
