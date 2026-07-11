@echo off
cd /d "%~dp0"
REM ============================================
REM  Build Script for Folder File Extractor (Lite)
REM  Uses the C# compiler built into Windows (.NET Framework 4.x)
REM ============================================

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4.x C# compiler not found.
    pause
    exit /b 1
)

if not exist Release mkdir Release

echo Building FolderFileExtractor.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 ^
    /out:Release\FolderFileExtractor.exe ^
    /win32icon:resources\icon.ico ^
    /win32manifest:app.manifest ^
    /r:System.dll /r:System.Core.dll ^
    /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
    src\*.cs

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [ERROR] Build failed.
    pause
    exit /b 1
)

echo.
echo ============================================
echo  Build Successful!
echo ============================================
for %%F in (Release\FolderFileExtractor.exe) do echo   %%F  (%%~zF bytes)
echo.
pause
