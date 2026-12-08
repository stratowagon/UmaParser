@echo off
setlocal
cd /d "%~dp0"
set "PORT=5290"

if /I "%~1"=="noBuild" goto serve

echo Publishing UmaParser.Web Release...
dotnet publish UmaParser.Web\UmaParser.Web.csproj -c Release -o publish\web
if errorlevel 1 (
  echo.
  echo Publish failed.
  echo If the error mentions wasm-tools, install the matching workload and run this again.
  echo   Newer SDK:  dotnet workload install wasm-tools-net8
  echo   .NET 8 SDK: dotnet workload install wasm-tools
  exit /b 1
)

:serve
if not exist "publish\web\wwwroot\index.html" (
  echo publish\web\wwwroot was not found. Run serve-web.cmd without noBuild.
  exit /b 1
)

set "SERVE=%USERPROFILE%\.dotnet\tools\dotnet-serve.exe"
if not exist "%SERVE%" (
  where dotnet-serve >nul 2>&1
  if errorlevel 1 (
    echo Installing dotnet-serve...
    dotnet tool install --global dotnet-serve
    if errorlevel 1 (
      echo.
      echo dotnet-serve was not found. Install it, then open a new terminal and run:
      echo   dotnet tool install --global dotnet-serve
      echo   serve-web.cmd noBuild
      exit /b 1
    )
  )
)

start "" http://localhost:%PORT%
if exist "%SERVE%" (
  "%SERVE%" --directory "%~dp0publish\web\wwwroot" --port %PORT%
) else (
  dotnet-serve --directory "%~dp0publish\web\wwwroot" --port %PORT%
)
exit /b %errorlevel%
