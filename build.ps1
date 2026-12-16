# Compila o MC Launcher e coloca o .exe em dist\
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet build MC-Launcher.csproj -c Release -nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilacao.' }
New-Item -ItemType Directory -Force dist | Out-Null
Copy-Item 'bin\Release\net48\MC-Launcher.exe' 'dist\MC-Launcher.exe' -Force
Remove-Item 'dist\MC-Abridor.exe' -ErrorAction SilentlyContinue
Write-Host "Pronto: $(Resolve-Path dist\MC-Launcher.exe)"
