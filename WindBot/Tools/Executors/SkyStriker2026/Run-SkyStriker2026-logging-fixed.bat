@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "deck=SkyStriker2026"
set "dialog=Universal_3.EN"
set "logDir=%~dp0logs"
if not exist "%logDir%" mkdir "%logDir%"
if not exist "%logDir%" (
    echo ERROR: Cannot create "%logDir%".
    pause
    exit /b 1
)
set "stamp=%date%-%time%"
set "stamp=%stamp:/=-%"
set "stamp=%stamp:\=-%"
set "stamp=%stamp::=-%"
set "stamp=%stamp:.=-%"
set "stamp=%stamp:,=-%"
set "stamp=%stamp: =0%"
set "logPath=%logDir%\%deck%-%stamp%-%RANDOM%.log"
>"%logPath%" echo === SkyStriker2026 session ===
if errorlevel 1 (
    echo ERROR: Cannot write "%logPath%".
    pause
    exit /b 1
)
echo Log: "%logPath%"
set "windbot=%~dp0"
:findroot
if exist "%windbot%\WindBot.sln" goto :rootfound
for %%I in ("%windbot%\..") do set "parent=%%~fI"
for %%I in ("%windbot%") do set "windbot=%%~fI"
if /i "%parent%"=="%windbot%" goto :noroot
set "windbot=%parent%"
goto :findroot
:rootfound
for %%I in ("%windbot%") do set "windbot=%%~fI"
set "runtime=%windbot%\bin\Debug"
set "builder="
for /f "delims=" %%I in ('where msbuild.exe 2^>nul') do if not defined builder set "builder=%%I"
if defined builder goto :build
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%vswhere%" for /f "usebackq delims=" %%I in (`"%vswhere%" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do if not defined builder set "builder=%%I"
if not defined builder (
    call :error MSBuild not found. Install Visual Studio Build Tools.
    goto :failure
)
:build
set "teePython="
python -c "import sys" >nul 2>&1 && set "teePython=python"
if not defined teePython py -3 -c "import sys" >nul 2>&1 && set "teePython=py -3"
echo Building WindBot Debug...
call :logged "%builder%" "%windbot%\WindBot.sln" /p:Configuration=Debug "/p:Platform=Any CPU" /v:minimal
if errorlevel 1 goto :failure
if /i "%~1"=="--build-only" goto :success
set "serverHost=%~1"
if not defined serverHost set "serverHost=127.0.0.1"
set "port=%~2"
if not defined port set "port=7911"
set "database=%~3"
if not defined database set "database=%windbot%\..\DeckWorkshop\Data\standard\cards.cdb"
for %%I in ("%database%") do set "database=%%~fI"
if not exist "%database%" (
    echo ERROR: Cannot find database "%database%".
    >>"%logPath%" echo ERROR: Cannot find database "%database%".
    goto :failure
)
if not exist "%runtime%\WindBot.exe" (
    call :error WindBot.exe not found after build.
    goto :failure
)
pushd "%runtime%" || goto :failure
call :logged "%runtime%\WindBot.exe" "Name=%deck%" "Deck=%deck%" "Dialog=%dialog%" "DbPath=%database%" "Host=%serverHost%" "Port=%port%" "HostInfo=%~4" Debug=True
set "botExit=%ERRORLEVEL%"
popd
if not "%botExit%"=="0" goto :failure
:success
echo Log saved: "%logPath%"
if "%~1"=="" pause
exit /b 0
:noroot
call :error WindBot.sln not found. Place this BAT inside the WindBot directory tree.
:failure
echo FAILED. See "%logPath%"
>>"%logPath%" echo === FAILED ===
if "%~1"=="" pause
exit /b 1
:error
echo ERROR: %*
>>"%logPath%" echo ERROR: %*
exit /b 0
:logged
if defined teePython goto :tee
rem No Python: preserve all output to disk, display it when process exits.
%* >>"%logPath%" 2>&1
set "runExit=%ERRORLEVEL%"
type "%logPath%"
exit /b %runExit%
:tee
rem Copy merged stdout/stderr to the console and flush every line to disk.
%teePython% -u -c "import sys,subprocess; p=subprocess.Popen(sys.argv[2:],stdout=subprocess.PIPE,stderr=subprocess.STDOUT); f=open(sys.argv[1],'ab',buffering=0); exec('for line in iter(p.stdout.readline,bytes()):\n f.write(line)\n sys.stdout.buffer.write(line)\n sys.stdout.buffer.flush()'); f.close(); sys.exit(p.wait())" "%logPath%" %*
exit /b %ERRORLEVEL%
