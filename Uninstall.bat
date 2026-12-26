@echo off
taskkill /f /im MacBar.exe >nul 2>&1
reg delete HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v MacBar /f >nul 2>&1
reg delete HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run /v MacBar /f >nul 2>&1
reg delete HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder /v MacBar.lnk /f >nul 2>&1
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\MacBar.lnk" >nul 2>&1
schtasks /delete /tn MacBar /f >nul 2>&1
powershell -NoProfile -Command "try{Unregister-ScheduledTask -TaskName MacBar -Confirm:$false -ErrorAction Stop}catch{}"
rem put the Windows taskbar back (visible, auto-hide off) and restart Explorer
powershell -NoProfile -Command "$p='HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3'; try{$v=(Get-ItemProperty -Path $p).Settings; $v[8]=2; Set-ItemProperty -Path $p -Name Settings -Value $v}catch{}; Stop-Process -Name explorer -Force"
timeout /t 2 >nul
tasklist | find /i "explorer.exe" >nul || start explorer.exe
rmdir /s /q "%LOCALAPPDATA%\MacBar" >nul 2>&1
echo MacBar removed. Your normal taskbar is back.
echo If the start-up task is still listed in Task Scheduler, delete "MacBar" there.
timeout /t 4 >nul
