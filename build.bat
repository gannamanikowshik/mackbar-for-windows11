@echo off
setlocal
cd /d "%~dp0"
if not exist "MacBar.cs" (
    echo MacBar.cs was not found in this folder.
  echo Extract the whole zip first, then run build.bat from the extracted folder.
  pause
  exit /b 1
)
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
taskkill /f /im MacBar.exe >nul 2>&1
"%CSC%" /nologo /optimize /target:winexe /out:MacBar.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll MacBar.cs
if errorlevel 1 (echo. & echo Build failed. Send me the error text above. & pause & exit /b 1)
mkdir "%LOCALAPPDATA%\MacBar" 2>nul
copy /y MacBar.exe "%LOCALAPPDATA%\MacBar\MacBar.exe" >nul
copy /y Inter-*.ttf "%LOCALAPPDATA%\MacBar\" >nul
rem --- start with Windows: Run key + switch it ON in Startup apps + remove Windows' startup delay
reg add HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v MacBar /t REG_SZ /d "\"%LOCALAPPDATA%\MacBar\MacBar.exe\"" /f >nul
reg add HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run /v MacBar /t REG_BINARY /d 020000000000000000000000 /f >nul
reg add HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize /v StartupDelayInMSec /t REG_DWORD /d 0 /f >nul
rem --- extra safety net: a scheduled task (sign-in, unlock, and every 5 minutes if not running)
echo.
echo Setting up reliable start-up. If Windows asks for permission once, please choose Yes.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0InstallTask.ps1"
start "" "%LOCALAPPDATA%\MacBar\MacBar.exe"
echo.
echo MacBar installed. It will start by itself every time you sign in.
echo Right-click the top bar or a dock icon for options.
timeout /t 5 >nul
