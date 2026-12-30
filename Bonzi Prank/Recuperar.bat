@echo off
setlocal EnableExtensions
title Recuperacao - BonziPrank

set "DIR=%~dp0"
set "EXE=%DIR%BonziPrank.exe"
if not exist "%EXE%" if exist "%DIR%Ratinho 3.exe" set "EXE=%DIR%Ratinho 3.exe"
if exist "%DIR%estado.ini" (
  for /f "usebackq tokens=1,* delims==" %%A in ("%DIR%estado.ini") do (
    if /i "%%A"=="exe" if exist "%%B" set "EXE=%%B"
  )
)
set "EXE_NAME=BonziPrank.exe"
for %%F in ("%EXE%") do set "EXE_NAME=%%~nxF"

echo ==========================================
echo   RECUPERACAO - BonziPrank
echo ==========================================
echo.

if exist "%EXE%" (
  echo A pedir ao programa para parar e restaurar tudo...
  start "" /wait /b "%EXE%" --parar
  if errorlevel 1 (
    echo O programa nao respondeu. A fechar a forca e a repor o estado...
    taskkill /f /im "%EXE_NAME%" >nul 2>&1
    taskkill /f /im BonziPrank.exe >nul 2>&1
    taskkill /f /im "Ratinho 3.exe" >nul 2>&1
    ping -n 2 127.0.0.1 >nul
    start "" /wait /b "%EXE%" --restaurar
  )
) else (
  taskkill /f /im BonziPrank.exe >nul 2>&1
  taskkill /f /im "Ratinho 3.exe" >nul 2>&1
  if exist "%DIR%estado.ini" (
    for /f "usebackq tokens=1,* delims==" %%A in ("%DIR%estado.ini") do (
      if /i "%%A"=="explorer_hidden_orig" (
        if /i "%%B"=="ABSENT" (
          reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" /v Hidden /f >nul 2>&1
        ) else (
          reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" /v Hidden /t REG_DWORD /d %%B /f >nul 2>&1
        )
      )
      for /f "tokens=1,* delims=|" %%C in ("%%B") do (
        if exist "%%D" attrib -h "%%D" >nul 2>&1
      )
    )
  )
)

echo A remover autostart do registo...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v BonziPrank /f >nul 2>&1

del /f /q "%TEMP%\BonziPrank_bg.png" >nul 2>&1
del /f /q "%TEMP%\BonziPrank_orig_wp.*" >nul 2>&1
del /f /q "%DIR%estado.ini" >nul 2>&1

echo.
echo Feito. Pastas ocultadas, papel de parede e autostart foram repostos.
pause
