@echo off
chcp 65001 >nul
title Installation de Nova
set "NOVA_SOURCE=%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$global:LASTEXITCODE=0; & ([scriptblock]::Create([IO.File]::ReadAllText($env:NOVA_SOURCE+'installer.ps1'))) -Source $env:NOVA_SOURCE %*; exit $global:LASTEXITCODE"
if "%~1"=="" pause
