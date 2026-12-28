@echo off
rem Baut das Spiel nach Build\LanParty\LanParty.exe. Doppelklick genuegt, der Unity-Editor muss dafuer geschlossen sein.
rem Mit "Build.cmd -Selbsttest" laeuft danach der Selbsttest (Bericht und Bilder in Build\Selbsttest).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\Build.ps1" %*
if errorlevel 1 pause
