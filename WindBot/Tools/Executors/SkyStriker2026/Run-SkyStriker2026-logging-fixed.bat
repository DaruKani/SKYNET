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
for %%I in ("%~dp0..\..\..") do set "windbot=%%~fI"
if not exist "%windbot%\WindBot.sln" goto :noroot
set "runtime=%windbot%\bin\Debug"
set "teePython="
python -c "import sys" >nul 2>&1 && set "teePython=python"
if not defined teePython py -3 -c "import sys" >nul 2>&1 && set "teePython=py -3"
if not defined teePython (
    call :error Python 3 is required to verify the build and executor version.
    goto :failure
)
if /i "%~1"=="--verify-only" goto :arenaCheck
echo Rebuilding Debug and Release in this worktree...
call :logged %teePython% "%~dp0build_skystriker.py"
if errorlevel 1 goto :failure
if /i "%~1"=="--build-only" goto :arenaCheck
echo Direct duel uses Debug to retain detailed decision logging.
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
goto :success
:arenaCheck
set "arenaUrl=%~2"
if not defined arenaUrl set "arenaUrl=http://127.0.0.1:3000"
set "arenaAgent=%~3"
if not defined arenaAgent set "arenaAgent=current"
call :logged %teePython% "%~dp0build_skystriker.py" --verify-only --check-arena --arena-url "%arenaUrl%" --agent "%arenaAgent%"
if errorlevel 1 goto :failure
:success
echo Log saved: "%logPath%"
if "%~1"=="" pause
exit /b 0
:noroot
call :error WindBot.sln not found. Keep this BAT in WindBot\Tools\Executors\SkyStriker2026.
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
