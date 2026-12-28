<#
.SYNOPSIS
  Baut LAN PARTY ohne geöffneten Unity-Editor nach Build\LanParty\LanParty.exe.
.PARAMETER Unity
  Pfad zu Unity.exe, falls die passende Version nicht im Standardordner des Unity Hub liegt.
.PARAMETER Selbsttest
  Startet nach dem Build den Selbsttest des Spiels.
.PARAMETER NurSelbsttest
  Kein Build, nur den Selbsttest der vorhandenen EXE starten.
#>
param(
    [string]$Unity,
    [switch]$Selbsttest,
    [switch]$NurSelbsttest
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'Build\LanParty\LanParty.exe'

function Find-Unity {
    if ($Unity) {
        if (Test-Path $Unity) { return $Unity }
        throw "Unity.exe nicht gefunden: $Unity"
    }
    $line = Get-Content (Join-Path $root 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -match '^m_EditorVersion:\s*(\S+)' } | Select-Object -First 1
    $version = ($line -replace '^m_EditorVersion:\s*', '').Trim()

    $folders = @((Join-Path $env:ProgramFiles 'Unity\Hub\Editor'))
    $secondary = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path $secondary) {
        $path = (Get-Content $secondary -Raw).Trim().Trim('"').Replace('\\', '\')
        if ($path) { $folders += $path }
    }
    foreach ($folder in $folders) {
        $candidate = Join-Path $folder "$version\Editor\Unity.exe"
        if (Test-Path $candidate) { return $candidate }
    }
    throw "Unity $version ist nicht installiert (gesucht in: $($folders -join ', ')). Im Unity Hub nachinstallieren oder den Pfad mit -Unity angeben."
}

# Solange die EXE läuft, sind ihre Dateien gesperrt und der Build würde scheitern.
function Wait-SpielBeendet {
    $gemeldet = $false
    while (Get-Process -Name 'LanParty' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
        if (-not $gemeldet) {
            Write-Host 'LAN PARTY läuft noch. Sobald Spiel und Dedicated Server beendet sind, geht es hier von selbst weiter.' -ForegroundColor Yellow
            $gemeldet = $true
        }
        Start-Sleep -Seconds 1
    }
}

function Invoke-Build {
    $unityExe = Find-Unity
    Wait-SpielBeendet
    $lock = Join-Path $root 'Temp\UnityLockfile'
    if (Test-Path $lock) {
        try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Close() }
        catch { throw 'Das Projekt ist gerade im Unity-Editor geöffnet. Bitte den Editor schließen und noch einmal starten.' }
    }

    New-Item -ItemType Directory -Force (Join-Path $root 'Build') | Out-Null
    $log = Join-Path $root 'Build\build.log'
    Write-Host "Unity:   $unityExe"
    Write-Host "Projekt: $root"
    Write-Host 'Der erste Build importiert alles und dauert einige Minuten.'

    $arguments = "-batchmode -quit -projectPath `"$root`" -executeMethod LanParty.EditorTools.BuildTool.BuildWindows -logFile `"$log`""
    $process = Start-Process -FilePath $unityExe -ArgumentList $arguments -PassThru -WindowStyle Hidden
    $null = $process.Handle        # sonst bleibt ExitCode leer
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while (-not $process.WaitForExit(1000)) {
        Write-Progress -Activity 'LAN PARTY wird gebaut' -Status ('{0:mm\:ss} min' -f $watch.Elapsed)
    }
    Write-Progress -Activity 'LAN PARTY wird gebaut' -Completed

    if ($process.ExitCode -ne 0) {
        Write-Host ''
        Write-Host "Build fehlgeschlagen (Code $($process.ExitCode)). Auffällige Zeilen aus ${log}:" -ForegroundColor Red
        if (Test-Path $log) {
            Get-Content $log | Where-Object { $_ -match 'error CS\d+|Shader error|BuildFailedException|\[LAN PARTY\]|No valid Unity Editor license|Exception:' } |
                Select-Object -Unique -First 25 | ForEach-Object { Write-Host "  $_" }
        }
        exit 1
    }
    Write-Host ('Fertig nach {0:mm\:ss} min: {1}' -f $watch.Elapsed, $exe) -ForegroundColor Green
}

function Invoke-Selbsttest {
    if (-not (Test-Path $exe)) { throw 'Es gibt noch keinen Build. Zuerst Build.cmd starten.' }
    $folder = Join-Path $root 'Build\Selbsttest'
    New-Item -ItemType Directory -Force $folder | Out-Null
    Write-Host 'Selbsttest läuft, bitte das Spielfenster in Ruhe lassen …'
    $arguments = "-selftest `"$folder`" -logFile `"$folder\player.log`""
    $process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
    $null = $process.Handle
    $process.WaitForExit()
    Get-Content (Join-Path $folder 'bericht.txt') -Encoding UTF8
    if ($process.ExitCode -ne 0) { exit 1 }
}

try {
    if (-not $NurSelbsttest) { Invoke-Build }
    if ($Selbsttest -or $NurSelbsttest) { Invoke-Selbsttest }
    elseif (Test-Path $exe) { Start-Process explorer.exe "/select,`"$exe`"" }
}
catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
