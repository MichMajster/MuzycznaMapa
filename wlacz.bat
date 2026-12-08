@echo off
setlocal

set "FRONTEND_DIR=muzyczna-mapa"
set "BACKEND_DIR=MuzycznaMapa.API"

start "Frontend (muzyczna-mapa)" cmd /k "cd /d "%~dp0%FRONTEND_DIR%" && npm run dev"
start "Backend (MuzycznaMapa.API)" cmd /k "cd /d "%~dp0%BACKEND_DIR%" && dotnet run"