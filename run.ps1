$currentIdentity = [Security.Principal.WindowsIdentity]::GetCurrent()
$currentPrincipal = [Security.Principal.WindowsPrincipal]::new($currentIdentity)
if (-not $currentPrincipal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process -FilePath 'powershell.exe' -Verb RunAs -Wait -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    exit $LASTEXITCODE
}

Write-Host "[1/3] Finalizando processos anteriores do Hardware HUB..." -ForegroundColor Yellow
try {
    taskkill /F /IM HardwareHub.exe 2>$null
    Get-Process -Name HardwareHub -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
} catch {}
Start-Sleep -Milliseconds 600

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    if (Test-Path "$env:ProgramFiles\dotnet\dotnet.exe") {
        $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
    }
}

Write-Host "[2/3] Compilando versao mais recente com novas correcoes..." -ForegroundColor Yellow
$proj = "$PSScriptRoot\src\HardwareHub\HardwareHub.csproj"
if (-not (Test-Path $proj)) { $proj = "$PSScriptRoot\HardwareHub.csproj" }
dotnet build $proj -c Debug --nologo

$exe = "$PSScriptRoot\src\HardwareHub\bin\Debug\net10.0-windows\win-x64\HardwareHub.exe"
if (-not (Test-Path $exe)) {
    $exe = "$PSScriptRoot\bin\Debug\net10.0-windows\win-x64\HardwareHub.exe"
}

Write-Host "[3/3] Iniciando o Hardware HUB como Administrador..." -ForegroundColor Cyan
Start-Process $exe -Verb RunAs -WorkingDirectory (Split-Path $exe)
