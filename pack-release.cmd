@echo off
setlocal enableextensions

rem ===========================================================================
rem  pack-release.cmd
rem
rem  Bump VRageBundleVersion (third component) in the csproj, build Release,
rem  and pack ModdingToolkit.SE2.dll into dist\ModdingToolkit.SE2-v<version>.zip.
rem
rem  The DLL is self-contained: every game/engine reference is Private=false,
rem  so the plugin resolves them from the game's own bin at runtime.
rem
rem  Build config is Release for shipping. The project still REFERENCES the
rem  game's Debug DLLs and source generators (paths fixed in the csproj,
rem  independent of our build config).
rem ===========================================================================

set "ROOT=%~dp0"
set "PROJECT=%ROOT%src\ModdingToolkit.SE2\ModdingToolkit.SE2.csproj"
set "CONFIG=Release"
set "SE2_OUTDIR=%ROOT%src\ModdingToolkit.SE2\bin\%CONFIG%"
set "DLL=ModdingToolkit.SE2.dll"
set "DIST=%ROOT%dist"
set "STAGE=%DIST%\stage"

echo === Bumping version ===
set "VERSION="
for /f "usebackq delims=" %%V in (`powershell -NoProfile -ExecutionPolicy Bypass -Command "$p = '%PROJECT%'; $c = Get-Content -LiteralPath $p -Raw; $m = [regex]::Match($c, '<VRageBundleVersion>(\d+)\.(\d+)\.(\d+)\.(\d+)</VRageBundleVersion>'); if (-not $m.Success) { exit 1 }; $v = '{0}.{1}.{2}.{3}' -f $m.Groups[1].Value, $m.Groups[2].Value, ([int]$m.Groups[3].Value + 1), $m.Groups[4].Value; $c = $c.Replace($m.Value, '<VRageBundleVersion>' + $v + '</VRageBundleVersion>'); Set-Content -LiteralPath $p -Value $c -Encoding UTF8 -NoNewline; Write-Output $v"`) do set "VERSION=%%V"
if not defined VERSION (
  echo VERSION BUMP FAILED: VRageBundleVersion not found in %PROJECT%
  exit /b 1
)
echo New version: %VERSION%

set "ZIP=%DIST%\ModdingToolkit.SE2-v%VERSION%.zip"

echo === Building ModdingToolkit.SE2 (%CONFIG%) ===
dotnet build "%PROJECT%" -c %CONFIG% -nologo
if errorlevel 1 (
  echo BUILD FAILED.
  exit /b 1
)

echo === Staging release files ===
if not exist "%DIST%" mkdir "%DIST%"
if exist "%STAGE%" rmdir /s /q "%STAGE%"
mkdir "%STAGE%"

if not exist "%SE2_OUTDIR%\%DLL%" (
  echo MISSING build output: %SE2_OUTDIR%\%DLL%
  exit /b 1
)
copy /y "%SE2_OUTDIR%\%DLL%" "%STAGE%\" >nul
if errorlevel 1 (
  echo COPY FAILED: %SE2_OUTDIR%\%DLL%
  exit /b 1
)

echo === Creating %ZIP% ===
if exist "%ZIP%" del /q "%ZIP%"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path '%STAGE%\*' -DestinationPath '%ZIP%' -Force"
if errorlevel 1 (
  echo ZIP FAILED.
  exit /b 1
)

rmdir /s /q "%STAGE%"

echo.
echo Release artifact ready:
powershell -NoProfile -Command "Get-ChildItem -LiteralPath '%ZIP%' | Format-Table Name,Length,LastWriteTime -AutoSize; Add-Type -AssemblyName System.IO.Compression.FileSystem; [System.IO.Compression.ZipFile]::OpenRead('%ZIP%').Entries | ForEach-Object { '  {0}  ({1} bytes)' -f $_.FullName, $_.Length }"

endlocal
