@echo off
cd /d "%~dp0"
where node >nul 2>&1
if errorlevel 1 (
 echo Install Node.js 22 or newer for the optional server. The built-in local workshop works without Node.
 pause
 exit /b 1
)
echo Open http://127.0.0.1:43822 or browse in Aura Discover. Press Ctrl+C to stop.
node server.mjs
