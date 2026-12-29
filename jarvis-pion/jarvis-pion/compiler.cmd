@echo off
cd /d "%~dp0"
set "N=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "M=%WINDIR%\System32\WinMetadata"
"%N%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:Jarvis.exe /r:"%N%\WPF\System.Speech.dll" /r:"%N%\WPF\UIAutomationClient.dll" /r:"%N%\WPF\UIAutomationTypes.dll" /r:"%N%\WPF\WindowsBase.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:"%M%\Windows.Foundation.winmd" /r:"%M%\Windows.Media.winmd" /r:"%M%\Windows.Devices.winmd" /r:"%M%\Windows.Storage.winmd" /r:"%N%\System.Runtime.dll" /r:"%N%\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%N%\System.Runtime.WindowsRuntime.dll" src\*.cs
pause
