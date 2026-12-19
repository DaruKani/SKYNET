@echo off
setlocal
if not defined MDPRO4_ROOT set "MDPRO4_ROOT=D:\Games\MDPro4"
pushd "%~dp0..\..\.." || exit /b 1
set "seed=1%RANDOM%123"
set "out=Artifacts\sky-routes-%RANDOM%-%RANDOM%"
set "server=%MDPRO4_ROOT%\MDPro4_Data\Plugins\x86_64\ygoserver.dll"
set "tools=SKYNET\Tools\Skynet"
if not exist "SKYNET\bin\Release\SKYNET.exe" goto missing
if not exist "SKYNET\bin\Debug\SKYNET.exe" goto missing
if not exist "WindBot\bin\Debug\WindBot.exe" goto missing
if not exist "%MDPRO4_ROOT%\Data\script.zip" goto missing
if not exist "%MDPRO4_ROOT%\Data\locales\en-US\cards.cdb" goto missing
if not exist "%server%" goto missing
if /i "%~1"=="--check" goto checked
echo Route training output "%CD%\%out%"
echo Checking Game8 reference lines before collecting new hands...
python -u "%tools%\sky_striker_checks.py" --routes --skynet SKYNET\bin\Debug\SKYNET.exe --windbot WindBot\bin\Debug\WindBot.exe --deck WindBot\Decks\AI_SkyStriker2026.ydk --data-root "%MDPRO4_ROOT%\Data" --server "%server%" --output "%out%-teacher"
if errorlevel 1 goto failed
python -u "%tools%\sky_routes.py" run --teacher "%out%-teacher" --output "%out%" --rounds 6 --budget 5 --eval-rounds 10 --workers 6 --order-seed %seed% --data "%MDPRO4_ROOT%\Data" --server "%server%" %*
if errorlevel 1 goto failed
echo Review "%out%\candidate.routes.csv" and "%out%\evaluation\summary.json".
echo Drag "%out%\candidate.json" onto Play-SkyLab.cmd for an explicit trial.
popd
pause
exit /b 0
:checked
python "%tools%\sky_routes.py" --help
if errorlevel 1 goto failed
popd
exit /b 0
:missing
echo Check both SKYNET builds, WindBot Debug, MDPRO4_ROOT and the setup in SKYNET\README.md.
:failed
popd
if /i not "%~1"=="--check" pause
exit /b 1
