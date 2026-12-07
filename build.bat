@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK is required only for building from source.
  echo For a ready EXE use the GitHub Actions workflow.
  pause
  exit /b 1
)
dotnet publish DesktopWeatherFX.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "%~dp0publish"
if errorlevel 1 ( echo Build failed. & pause & exit /b 1 )
echo Built: publish\DesktopWeatherFX.exe
pause
