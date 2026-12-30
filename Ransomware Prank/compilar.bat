@echo off
setlocal
rem Compila o RansomPrank com o csc do .NET Framework (sem SDK, sem internet).
rem   /target:winexe   -> corre sem janela de consola
rem   /win32manifest   -> pede sempre privilegios de administrador (UAC)
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [erro] csc.exe do .NET Framework nao encontrado.
  exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32manifest:"%~dp0app.manifest" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:"%~dp0RansomPrank.exe" ^
  /recurse:"%~dp0src\*.cs"
if errorlevel 1 (
  echo [erro] compilacao falhou.
  exit /b 1
)
echo OK: %~dp0RansomPrank.exe
