@echo off
setlocal
set "mode=%~1"
if not defined mode set "mode=run"
if not defined MDPRO4_ROOT set "MDPRO4_ROOT=D:\Games\MDPro4"
pushd "%~dp0..\..\..\.." || exit /b 1
if /i "%mode%"=="run-2h" echo SkyStriker2026 - Auto-pause after 2 hours. Active duels will finish first.
if /i "%mode%"=="run" echo SkyStriker2026 training - Ctrl+C pauses after the active duels finish.
python -u "WindBot\Tools\Executors\SkyStriker2026\sky2026_train.py" "%mode%"
set "result=%ERRORLEVEL%"
popd
if not "%result%"=="0" pause
exit /b %result%
