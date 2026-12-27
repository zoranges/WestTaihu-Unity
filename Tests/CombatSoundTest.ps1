param([string]$Compiler='D:\GameDev\Tools\VS2022\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $Compiler)){$Compiler=(Get-Command csc.exe).Source}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force Logs | Out-Null
    & $Compiler /nologo /langversion:9 /optimize+ /main:CombatSoundTest /out:Logs/CombatSoundTest.exe Assets/Scripts/CampusSound.cs Assets/Scripts/CombatSound.cs Tests/SoundTest.cs Tests/CombatSoundTest.cs
    if($LASTEXITCODE){throw 'Combat audio test compilation failed'}
    & .\Logs\CombatSoundTest.exe | Tee-Object -FilePath Logs/CombatSoundTest.txt
    if($LASTEXITCODE){throw 'Combat audio test failed'}
} finally {Pop-Location}
