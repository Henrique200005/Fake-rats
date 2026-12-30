@echo off
setlocal EnableExtensions
title Recuperacao - VerityAudio

rem ------------------------------------------------------------------
rem Recuperacao de emergencia. Pode ser corrido a qualquer momento,
rem quantas vezes for preciso. Nao apaga ficheiros pessoais.
rem ------------------------------------------------------------------

rem O programa corre como administrador. Para o parar e repor o registo
rem tambem precisamos de admin (senao o Windows recusa).
rem "HKU\S-1-5-19" so pode ser lido por administradores (nao depende de servicos).
reg query "HKU\S-1-5-19" >nul 2>&1
if errorlevel 1 (
  if /i not "%~1"=="elevado" (
    echo A pedir permissoes de administrador...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -ArgumentList 'elevado' -Verb RunAs"
    exit /b
  )
)

set "DIR=%~dp0"
set "EXE=%DIR%VerityAudio.exe"
set "FORCE=0"

echo ==========================================
echo   RECUPERACAO - VerityAudio
echo ==========================================
echo.

if exist "%EXE%" (
  echo A pedir ao programa para parar e restaurar tudo...
  start "" /wait /b "%EXE%" --parar
  if errorlevel 1 (
    echo O programa nao respondeu. A fechar a forca e a repor o estado...
    taskkill /f /im VerityAudio.exe >nul 2>&1
    ping -n 2 127.0.0.1 >nul
    start "" /wait /b "%EXE%" --parar
    if errorlevel 1 set "FORCE=1"
  )
) else (
  echo O VerityAudio.exe ja nao existe; a limpar o que ficou.
  set "FORCE=1"
)

rem ------------------------------------------------------------------
rem Limpeza garantida (segura de repetir)
rem ------------------------------------------------------------------
echo A remover o arranque automatico...
schtasks /Delete /TN VerityAudio /F >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v VerityAudio /f >nul 2>&1

if "%FORCE%"=="1" (
  echo A repor o Gestor de Tarefas...
  reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" /v DisableTaskMgr /f >nul 2>&1
  reg delete "HKLM\Software\Microsoft\Windows\CurrentVersion\Policies\System" /v DisableTaskMgr /f >nul 2>&1

  echo A repor o audio de todas as aplicacoes...
  if exist "%EXE%" (
    start "" /wait /b "%EXE%" --dessilenciar
  )
)

echo A apagar o som temporario...
del /f /q "%TEMP%\VerityAudio\*.mp3" >nul 2>&1
rmdir "%TEMP%\VerityAudio" >nul 2>&1
del /f /q "%DIR%estado.ini" >nul 2>&1

echo.
echo Feito. O audio, o Gestor de Tarefas e o arranque automatico
echo devem estar normais. Se alguma aplicacao continuar em silencio,
echo fecha-a e volta a abri-la (ou reinicia o PC).
echo.
pause
