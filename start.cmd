@echo off
rem Starts all of PromptVCS in this one window: MCP server, Runner and web app.
rem Closing the window stops everything.
setlocal
cd /d "%~dp0"

curl -s -o nul http://localhost:3000/
if not errorlevel 1 goto running

dotnet build PromptVCS.slnx --nologo -v quiet
if errorlevel 1 exit /b 1

start "" /b dotnet run --no-build --project mcp-server

echo Waiting for the MCP server...
set tries=0
:wait
curl -s -o nul http://localhost:5279/
if not errorlevel 1 goto ready
set /a tries+=1
if %tries% geq 60 goto nomcp
ping -n 2 127.0.0.1 >nul
goto wait

:ready
start "" /b dotnet run --no-build --project PromptVcs.Runner
echo Web app: http://localhost:3000
dotnet run --no-build --project PromptVcs.Web
exit /b %errorlevel%

:running
echo PromptVCS is already running: http://localhost:3000
exit /b 0

:nomcp
echo The MCP server did not start. See the error above.
echo Check that SQL Server is running and that the server name in mcp-server\appsettings.json is correct.
exit /b 1
