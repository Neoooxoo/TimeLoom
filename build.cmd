@echo off
cd /d "%~dp0"
setlocal
set "outputFile=TimeLoop.exe"
if /i "%~1"=="portable" set "outputFile=..\TimeLoop.exe"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:TimeLoop.ico /resource:TimeLoop.ico,TimeLoop.ico /out:"%outputFile%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll App.cs Editor.cs Playback.cs Timeline.cs Style.cs Tour.cs
exit /b %errorlevel%
