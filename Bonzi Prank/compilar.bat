@echo off
setlocal
rem Compila o BonziPrank com o csc do .NET Framework (sem SDK, sem internet).
set "FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=C:\Windows\Microsoft.NET\Framework\v4.0.30319"
set "CSC=%FW%\csc.exe"
if not exist "%CSC%" (
  echo [erro] csc.exe do .NET Framework nao encontrado.
  exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32manifest:"%~dp0app.manifest" ^
  /resource:"%~dp0assets\bonzi.jpg",bonzi.jpg ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:"%FW%\WPF\System.Speech.dll" ^
  /out:"%~dp0BonziPrank.exe" ^
  /recurse:"%~dp0src\*.cs"
if errorlevel 1 (
  echo [erro] compilacao falhou.
  exit /b 1
)
echo OK: %~dp0BonziPrank.exe
