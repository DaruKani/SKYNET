@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "launcher=%~dp0RoomLauncher"
set "builder="
for /f "delims=" %%I in ('where msbuild.exe 2^>nul') do if not defined builder set "builder=%%I"
if defined builder goto :build
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%vswhere%" for /f "usebackq delims=" %%I in (`"%vswhere%" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do if not defined builder set "builder=%%I"
if not defined builder (
    echo Install Visual Studio Build Tools with .NET desktop build tools and the .NET Framework 4.8 targeting pack.
    goto :failure
)

:build
"%builder%" "%launcher%\RoomLauncher.csproj" /p:Configuration=Release /p:Platform=AnyCPU /p:UseSharedCompilation=false /nologo /v:minimal
if errorlevel 1 goto :failure
if /i "%~1"=="--build-only" exit /b 0
start "" "%launcher%\bin\Release\WindBotRoom.exe"
exit /b 0

:failure
if /i not "%~1"=="--build-only" pause
exit /b 1
