@echo off
setlocal
rem Build Heat Soundtrack.exe with the C# compiler of .NET Framework 4.8 (built into Windows 10/11 - nothing to install).
rem Usage:  build.cmd "<Frosty Mod Manager folder>" ["<folder with the EA encoder files>"]
rem Result: out\Heat Soundtrack\  (same layout as the release zip)

set "FMM=%~1"
set "ENC=%~2"
if "%FMM%"=="" (
  echo Usage: build.cmd "path\to\Frosty Mod Manager" ["path\to\encoder files"]
  exit /b 1
)
if not exist "%FMM%\FrostySdk.dll" (
  echo FrostySdk.dll not found in "%FMM%" - point to HarGabt's Frosty Mod Manager folder.
  exit /b 1
)
set "NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "WPF=%NET%\WPF"
set "HERE=%~dp0"
set "OUT=%HERE%out\Heat Soundtrack"
mkdir "%OUT%\app\frosty\Profiles" "%OUT%\app\frosty\ThirdParty" "%OUT%\app\web" "%OUT%\app\encoder" 2>nul

rem -optimize- : with -optimize+ some antivirus engines (BitDefender family) flag the exe as a false positive; behavior is the same
"%NET%\csc.exe" -nologo -optimize- -platform:x64 -target:winexe -win32icon:"%HERE%res\app.ico" ^
  -out:"%OUT%\HeatSoundtrack.exe" ^
  -r:"%FMM%\FrostySdk.dll" -r:"%FMM%\FrostyCore.dll" ^
  -r:Microsoft.CSharp.dll -r:System.Web.Extensions.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Management.dll ^
  -r:"%WPF%\PresentationCore.dll" -r:"%WPF%\PresentationFramework.dll" -r:"%WPF%\WindowsBase.dll" -r:System.Xaml.dll ^
  "%HERE%src\*.cs"
if errorlevel 1 exit /b 1
rem The assembly is built as HeatSoundtrack.exe and then renamed: with the internal name "Heat Soundtrack"
rem several antivirus engines flag 1.0.1 by heuristics (VirusTotal 12/69), with this name it is 3/69. Same code.
move /y "%OUT%\HeatSoundtrack.exe" "%OUT%\Heat Soundtrack.exe" >nul

rem Frosty Toolsuite libraries (GPL v3) - to read the game and write the mod
for %%f in (FrostySdk.dll FrostyCore.dll FrostyHash.dll FrostyModSupport.dll FrostyControls.dll) do copy /y "%FMM%\%%f" "%OUT%\app\frosty\" >nul
copy /y "%FMM%\Profiles\NFSHEATSDK.dll" "%OUT%\app\frosty\Profiles\" >nul
xcopy /y /e /q "%FMM%\ThirdParty" "%OUT%\app\frosty\ThirdParty\" >nul
rem the window (HTML/JS/CSS) and docs (README.txt + README\ in 13 more languages + THIRD-PARTY.txt)
xcopy /y /e /q "%HERE%web" "%OUT%\app\web\" >nul
del /q "%OUT%\app\web\dialog-demo.html" 2>nul
xcopy /y /e /q "%HERE%docs" "%OUT%\" >nul
rem EA audio encoder (optional here): Tool.exe + libmp3lame.dll
if not "%ENC%"=="" for %%f in (Tool.exe libmp3lame.dll) do copy /y "%ENC%\%%f" "%OUT%\app\encoder\" >nul
rem libatrac9.dll: our own empty stub (stub\, no Sony code). Do not take the file of this name from the Frosty plugin.
where gcc >nul 2>nul
if errorlevel 1 goto nogcc
pushd "%HERE%stub"
windres libatrac9.rc -O coff -o version.o
gcc -shared -Os -s -nostdlib -e DllMain -Wl,--no-insert-timestamp -o "%OUT%\app\encoder\libatrac9.dll" libatrac9.c libatrac9.def version.o
del version.o
popd
goto stubdone
:nogcc
echo libatrac9.dll: gcc is not on PATH - copy app\encoder\libatrac9.dll from the release zip
:stubdone
rem Microsoft Visual C++ runtime: a clean Windows has no VCRUNTIME140.dll - FrostyHash, libzstd, zlibwapi need it,
rem the game's Oodle (oo2core_9_win64.dll) needs VCRUNTIME140_1.dll. The program loads app\frosty first (SetDllDirectory in App.cs).
for %%f in (vcruntime140.dll vcruntime140_1.dll) do if exist "%WINDIR%\System32\%%f" copy /y "%WINDIR%\System32\%%f" "%OUT%\app\frosty\" >nul
rem Not built here (copy from the release zip if you need it): app\yt-dlp.exe (songs from YouTube / YT Music).
rem There is no VC_redist installer in the zip: if the runtime still fails to load, the program opens Microsoft's download.

echo Built: %OUT%
