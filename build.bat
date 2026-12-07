@echo off
rem Compile Nopp.exe avec le compilateur C# fourni avec Windows (.NET Framework 4).
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Compilateur C# introuvable. Il faut le .NET Framework 4, present sur Windows 10 et 11.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:nopp.ico /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:Nopp.exe src\*.cs
if errorlevel 1 (
  echo Echec de la compilation.
  pause
  exit /b 1
)
echo Nopp.exe est pret.
pause
