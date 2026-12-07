@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
 echo .NET 8 SDK is required only to build from source.
 echo For an end-user EXE, use the GitHub Actions instructions in README_RU.txt.
 pause
 exit /b 1
)
dotnet publish DesktopWeatherFX.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "%~dp0publish"
if errorlevel 1 ( echo Build failed. & pause & exit /b 1 )
echo Built: publish\DesktopWeatherFX.exe
pause
