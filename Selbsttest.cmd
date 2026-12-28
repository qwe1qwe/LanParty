@echo off
rem Startet das gebaute Spiel im Selbsttest: alle Menues und alle 16 Minispiele mit 31 Bots, etwa 8 Minuten.
rem Bericht und Bildschirmfotos landen in Build\Selbsttest.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\Build.ps1" -NurSelbsttest %*
pause
