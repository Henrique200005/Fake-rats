@echo off
setlocal
rem Compila o VerityAudio com o csc do .NET Framework (sem SDK, sem internet).
rem   /target:winexe  -> corre sem janela de consola
rem   /win32manifest  -> pede sempre privilegios de administrador (UAC)
rem   /resource       -> o som do Verity vai EMBUTIDO no exe
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [erro] csc.exe do .NET Framework nao encontrado.
  exit /b 1
)

if not exist "%~dp0assets\verity.mp3" (
  echo [erro] Falta o ficheiro "%~dp0assets\verity.mp3".
  exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32manifest:"%~dp0app.manifest" ^
  /resource:"%~dp0assets\verity.mp3",VerityAudio.Sound.mp3 ^
  /r:System.dll /r:System.Core.dll ^
  /out:"%~dp0VerityAudio.exe" ^
  /recurse:"%~dp0src\*.cs"
if errorlevel 1 (
  echo [erro] compilacao falhou.
  exit /b 1
)
echo OK: %~dp0VerityAudio.exe
