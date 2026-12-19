@echo off
setlocal
if not defined MDPRO4_ROOT set "MDPRO4_ROOT=D:\Games\MDPro4"
if "%~1"=="" goto missing
set "model=%~f1"
set "deck=%~dp0..\..\..\WindBot\Decks\AI_SkyStriker2026.ydk"
set "db=%MDPRO4_ROOT%\Data\locales\en-US\cards.cdb"
if not exist "%model%" goto missing
if not exist "%deck%" goto missing
if not exist "%db%" goto missing
if not exist "%~dp0..\..\bin\Release\SKYNET.exe" goto missing
echo Frozen SkyLab trial using "%model%"
if /i "%~2"=="--check" exit /b 0
pushd "%~dp0..\..\bin\Release" || exit /b 1
SKYNET.exe Agent=skynet Name=SkyLab Deck=SKYNET "DeckFile=%deck%" "DbPath=%db%" Host=127.0.0.1 Port=7911 Version=4962 PolicyTraining=false Chat=false "SkyModel=%model%"
set "result=%ERRORLEVEL%"
popd
if not "%result%"=="0" pause
exit /b %result%
:missing
echo Drag candidate.json onto Play-SkyLab.cmd. Check the Release build, deck and MDPRO4_ROOT.
if /i not "%~2"=="--check" pause
exit /b 1
