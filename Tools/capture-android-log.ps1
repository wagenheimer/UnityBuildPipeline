#Requires -Version 5.1
<#
.SYNOPSIS
    Roda o jogo Android instalado e coleta o log de warm-up de shader (ShaderCompileMonitor).

.DESCRIPTION
    Automatiza o roteiro de medicao do shader warm-up:
      1. confere aparelho conectado;
      2. limpa o logcat e comeca a capturar;
      3. forca a parada do app e abre de novo;
      4. espera N segundos (voce joga o roteiro nesse tempo);
      5. puxa o Player.log do aparelho;
      6. resume as linhas [ShaderCompile] dos dois arquivos.

    IMPORTANTE: rode uma vez descartando a primeira sessao depois de instalar (build novo paga
    cache frio). A segunda sessao e' a que vale.

.EXAMPLE
    .\capture-android-log.ps1 -PackageName com.greensaucegames.stormtale2 -Seconds 120
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageName,

    [string]$OutDir = (Join-Path (Get-Location) "Docs/device-logs"),

    [int]$Seconds = 90,

    [switch]$NoLaunch,

    [string]$Adb = "adb"
)

$ErrorActionPreference = "Stop"

function Assert-Adb {
    try {
        $null = & $Adb version 2>&1
    }
    catch {
        throw "adb nao encontrado em '$Adb'. Ajuste -Adb ou coloque o platform-tools no PATH."
    }

    $devices = (& $Adb devices) | Select-Object -Skip 1 | Where-Object { $_ -match "\sdevice$" }
    if (-not $devices) {
        throw "Nenhum aparelho conectado. Rode 'adb devices' e autorize o dispositivo."
    }

    Write-Host "Aparelho(s):" -ForegroundColor Cyan
    $devices | ForEach-Object { Write-Host "  $_" }
}

function Get-CompileSummary([string]$path, [string]$label) {
    if (-not (Test-Path $path)) {
        Write-Host "[$label] arquivo nao encontrado: $path" -ForegroundColor Yellow
        return
    }

    $lines = Select-String -Path $path -Pattern "\[ShaderCompile\]" -ErrorAction SilentlyContinue
    if (-not $lines) {
        Write-Host "[$label] nenhuma linha [ShaderCompile]." -ForegroundColor Yellow
        return
    }

    Write-Host ""
    Write-Host "=== $label ($($lines.Count) linhas) ===" -ForegroundColor Cyan

    $lines | Where-Object { $_.Line -match "loading '.*' fim|resumo da sessao" } |
        ForEach-Object { Write-Host "  $($_.Line.Trim())" -ForegroundColor Green }

    $inLoad = $lines | Where-Object { $_.Line -match "where|load:" } | Measure-Object
    $gameplay = $lines | Where-Object { $_.Line -match "compiles=(?!0)" -and $_.Line -notmatch "load:" } | Measure-Object
    Write-Host "  frames com compilacao em gameplay: $($gameplay.Count)"

    $spikes = $lines | Where-Object { $_.Line -match "dt=(\d+(\.\d+)?)ms" } |
        ForEach-Object { [double]($Matches[1]) } |
        Sort-Object -Descending |
        Select-Object -First 5

    if ($spikes) {
        Write-Host "  piores frames: $($spikes -join ', ') ms"
    }
}

Assert-Adb

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
$logcatPath = Join-Path $OutDir "logcat_$stamp.txt"
$playerPath = Join-Path $OutDir "Player_$stamp.log"

Write-Host "Limpando logcat..." -ForegroundColor Cyan
& $Adb logcat -c | Out-Null

$job = Start-Job -ScriptBlock {
    param($adb, $out)
    & $adb logcat -v time | Out-File -FilePath $out -Encoding utf8
} -ArgumentList $Adb, $logcatPath

if (-not $NoLaunch) {
    Write-Host "Reiniciando $PackageName..." -ForegroundColor Cyan
    & $Adb shell am force-stop $PackageName | Out-Null
    Start-Sleep -Seconds 2
    & $Adb shell monkey -p $PackageName -c android.intent.category.LAUNCHER 1 2>&1 | Out-Null
}

Write-Host ""
Write-Host "Capture rodando por $Seconds s. Jogue o roteiro agora:" -ForegroundColor Yellow
Write-Host "  preloading -> mainmenu -> village -> level -> hoscene1 -> puzzle1 -> mainmenu"
Write-Host ""

Start-Sleep -Seconds $Seconds

Stop-Job $job
Remove-Job $job -Force

Write-Host "Puxando Player.log..." -ForegroundColor Cyan
$remote = "/storage/emulated/0/Android/data/$PackageName/files/Player.log"
& $Adb pull $remote $playerPath 2>&1 | Out-Null

Get-CompileSummary $logcatPath "logcat"
Get-CompileSummary $playerPath "Player.log"

Write-Host ""
Write-Host "Arquivos:" -ForegroundColor Cyan
Write-Host "  $logcatPath"
Write-Host "  $playerPath"
Write-Host ""
Write-Host "Para o relatorio final, mande os dois. As linhas que importam sao:" -ForegroundColor Cyan
Write-Host "  [ShaderCompile] loading '<cena>' fim ... compiles=N compileMs=M"
Write-Host "  Uploaded shader variant to the GPU driver: <shader>, pass: <pass>, keywords ..., time: X ms"
