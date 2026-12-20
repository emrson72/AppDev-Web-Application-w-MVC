@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Please install the .NET 8 SDK first: https://dotnet.microsoft.com/download/dotnet/8.0 & pause & exit /b)
dotnet run
pause
