@echo off
setlocal EnableExtensions
set "ROOT=%~dp0..\..\.."
set "DB=%~1"
if not defined DB set "DB=D:\Games\MDPro4\Data\locales\en-US\cards.cdb"
if not exist "%DB%" (echo ERROR: cards.cdb not found: "%DB%" & exit /b 2)
if not exist "%ROOT%\bin\Debug\WindBot.exe" (echo ERROR: Build WindBot Debug first. & exit /b 2)
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo ERROR: .NET Framework compiler not found. & exit /b 2)
"%CSC%" /nologo /target:exe /platform:x64 /r:System.Core.dll /r:"%ROOT%\bin\Debug\WindBot.exe" /out:"%ROOT%\bin\Debug\ToonFtkChecks.exe" "%~dp0ToonFtkChecks.cs"
if errorlevel 1 exit /b 1
for %%I in ("%DB%") do set "DB=%%~fI"
for %%I in ("%ROOT%\Decks\AI_Toon.ydk") do set "DECK=%%~fI"
pushd "%ROOT%\bin\Debug"
ToonFtkChecks.exe "%DB%" "%DECK%"
set "RC=%ERRORLEVEL%"
popd
exit /b %RC%
