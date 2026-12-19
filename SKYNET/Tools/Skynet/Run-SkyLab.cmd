@echo off
setlocal
pushd "%~dp0..\..\.." || exit /b 1
if not defined MDPRO4_ROOT set "MDPRO4_ROOT=D:\Games\MDPro4"
set "seed=1%RANDOM%123"
set "out=Artifacts\sky-lab-%RANDOM%-%RANDOM%"
echo Output folder "%CD%\%out%"
if not exist "SKYNET\bin\Release\SKYNET.exe" goto missing
if not exist "WindBot\bin\Debug\WindBot.exe" goto missing
if not exist "%MDPRO4_ROOT%\Data\script.zip" goto missing
if /i "%~1"=="--check" goto checked
python -u SKYNET\Tools\Skynet\sky_lab.py run --output "%out%" --rounds 15 --eval-rounds 10 --workers 6 --order-seed %seed% --data "%MDPRO4_ROOT%\Data" --server "%MDPRO4_ROOT%\MDPro4_Data\Plugins\x86_64\ygoserver.dll"
if errorlevel 1 goto failed
echo Review "%out%\evaluation\summary.json" and decisions.csv before using any model.
echo Drag "%out%\candidate.json" onto Play-SkyLab.cmd for an explicit trial.
popd
pause
exit /b 0
:checked
python SKYNET\Tools\Skynet\sky_lab.py --help
if errorlevel 1 goto failed
popd
exit /b 0
:missing
echo Check SKYNET Release, WindBot Debug, MDPRO4_ROOT and the setup in SKYNET\README.md.
:failed
popd
if /i not "%~1"=="--check" pause
exit /b 1
