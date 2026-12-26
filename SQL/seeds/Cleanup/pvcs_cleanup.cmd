@echo off
rem Deletes every generated site in mcp-server\site. This cannot be undone.
rem Database data is cleared separately by pvcs_cleanup.sql.
setlocal
set "SITES=%~dp0..\..\..\mcp-server\site"

if not exist "%SITES%\" goto done
for /d %%D in ("%SITES%\*") do rmdir /s /q "%%D"
del /f /q /a "%SITES%\*" >nul 2>&1
dir /b /a "%SITES%" | findstr "^" >nul && goto failed

:done
echo Generated sites deleted.
exit /b 0

:failed
echo Some files in mcp-server\site could not be deleted. Stop PromptVCS and run this again.
exit /b 1
