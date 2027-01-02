@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
set "GIT_BASH="

if exist "%ProgramFiles%\Git\bin\bash.exe" (
    set "GIT_BASH=%ProgramFiles%\Git\bin\bash.exe"
) else if exist "%ProgramFiles(x86)%\Git\bin\bash.exe" (
    set "GIT_BASH=%ProgramFiles(x86)%\Git\bin\bash.exe"
) else if exist "%LocalAppData%\Programs\Git\bin\bash.exe" (
    set "GIT_BASH=%LocalAppData%\Programs\Git\bin\bash.exe"
) else (
    for /f "delims=" %%G in ('where git 2^>nul') do (
        if exist "%%~dpG..\bin\bash.exe" (
            set "GIT_BASH=%%~dpG..\bin\bash.exe"
            goto :found
        )
    )
)

:found
if not defined GIT_BASH (
    echo Error: Git Bash was not found. Install Git for Windows or run ./dev.sh from a bash shell.
    exit /b 1
)

"%GIT_BASH%" "%SCRIPT_DIR%dev.sh" %*
exit /b %ERRORLEVEL%
