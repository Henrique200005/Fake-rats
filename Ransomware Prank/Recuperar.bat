@echo off
setlocal EnableExtensions
title Recuperacao - RansomPrank

rem ------------------------------------------------------------------
rem Recuperacao de emergencia. Pode ser corrido a qualquer momento,
rem quantas vezes for preciso. Nao apaga ficheiros pessoais.
rem ------------------------------------------------------------------

rem O programa corre como administrador; para o parar e repor o registo
rem tambem precisamos de admin.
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
set "EXE=%DIR%RansomPrank.exe"
if not exist "%EXE%" if exist "%DIR%Ratinho 2.exe" set "EXE=%DIR%Ratinho 2.exe"
if exist "%DIR%estado.ini" (
  for /f "usebackq tokens=1,* delims==" %%A in ("%DIR%estado.ini") do (
    if /i "%%A"=="exe" if exist "%%B" set "EXE=%%B"
  )
)
set "EXE_NAME=RansomPrank.exe"
for %%F in ("%EXE%") do set "EXE_NAME=%%~nxF"
set "FORCE=0"

echo ==========================================
echo   RECUPERACAO - RansomPrank
echo ==========================================
echo.

if exist "%EXE%" (
  echo A pedir ao programa para parar e restaurar tudo...
  start "" /wait /b "%EXE%" --parar
  if errorlevel 1 (
    echo O programa nao respondeu. A fechar a forca e a repor o estado...
    taskkill /f /im "%EXE_NAME%" >nul 2>&1
    taskkill /f /im RansomPrank.exe >nul 2>&1
    taskkill /f /im "Ratinho 2.exe" >nul 2>&1
    ping -n 2 127.0.0.1 >nul
    start "" /wait /b "%EXE%" --restaurar
    if errorlevel 1 set "FORCE=1"
  )
) else (
  echo O executavel ja nao existe; a limpar o que ficou.
  taskkill /f /im RansomPrank.exe >nul 2>&1
  taskkill /f /im "Ratinho 2.exe" >nul 2>&1
  set "FORCE=1"
)

if "%FORCE%"=="1" (
  echo A repor o Gestor de Tarefas...
  reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" /v DisableTaskMgr /f >nul 2>&1
  reg delete "HKLM\Software\Microsoft\Windows\CurrentVersion\Policies\System" /v DisableTaskMgr /f >nul 2>&1

  echo A mostrar os icones do ambiente de trabalho sem reiniciar o Explorer...
  powershell -NoProfile -ExecutionPolicy Bypass -Command "$c = 'using System; using System.Runtime.InteropServices; public class DI { public delegate bool E(IntPtr h, IntPtr l); [DllImport(#user32.dll#, CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n); [DllImport(#user32.dll#, CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string n); [DllImport(#user32.dll#)] public static extern bool EnumWindows(E cb, IntPtr l); [DllImport(#user32.dll#)] public static extern bool EnumChildWindows(IntPtr p, E cb, IntPtr l); [DllImport(#user32.dll#)] public static extern bool ShowWindow(IntPtr h, int c); public static void S() { Action<IntPtr> f = p => { IntPtr dv = FindWindowEx(p, IntPtr.Zero, #SHELLDLL_DefView#, null); if (dv != IntPtr.Zero) { IntPtr lv = FindWindowEx(dv, IntPtr.Zero, #SysListView32#, null); if (lv != IntPtr.Zero) ShowWindow(lv, 5); } }; IntPtr pm = FindWindow(#Progman#, null); if (pm != IntPtr.Zero) { f(pm); EnumChildWindows(pm, (w, l) => { f(w); return true; }, IntPtr.Zero); } EnumWindows((w, l) => { f(w); return true; }, IntPtr.Zero); } }' -replace '#',[char]34; Add-Type -TypeDefinition $c; [DI]::S()" >nul 2>&1
)

del /f /q "%DIR%estado.ini" >nul 2>&1

echo.
echo Feito. Os icones do ambiente de trabalho e o Gestor de Tarefas
echo devem estar normais. Se o ecra ainda estiver tapado, fecha o
echo RansomPrank.exe pelo Gestor de Tarefas ou reinicia o PC.
echo.
pause
