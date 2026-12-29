@echo off
chcp 65001 >nul
echo Gerando MouseKeyboard.exe ...
set CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%windir%\Microsoft.NET\Framework\v4.0.30319\csc.exe
set ICONE=
if exist "%~dp0icon.ico" set ICONE=/win32icon:"%~dp0icon.ico"
"%CSC%" /nologo /codepage:65001 /target:winexe %ICONE% /out:"%~dp0MouseKeyboard.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "%~dp0MouseKeyboard.cs"
if exist "%~dp0MouseKeyboard.exe" (
  echo.
  echo Pronto! MouseKeyboard.exe foi criado nesta pasta.
) else (
  echo.
  echo Algo deu errado ao compilar.
)
pause
