@echo off
setlocal
set "COMPILER=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%COMPILER%" (
    echo The 64-bit .NET Framework C# compiler was not found.
    echo See README.md for build requirements.
    exit /b 1
)
"%COMPILER%" /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll /out:"%~dp0Wildlands-Startup-Fix.exe" "%~dp0Wildlands-Startup-Fix.cs"
if errorlevel 1 exit /b 1
echo Built: "%~dp0Wildlands-Startup-Fix.exe"
exit /b 0
