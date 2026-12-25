@echo off
cd /d "%~dp0"
"%WinDir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Threading.Tasks.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:NAudio.dll /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:%WinDir%\System32\WinMetadata\Windows.Foundation.winmd /r:%WinDir%\System32\WinMetadata\Windows.Media.winmd /target:winexe /platform:x64 /win32res:Aura.res /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.Web.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll Aura.cs Startup.cs Dock.cs Spotify.cs GamingTests.cs GameDetection.cs Idle.cs Updates.cs Video.cs NativeVideo.cs /r:%WinDir%\System32\WinMetadata\Windows.Storage.winmd /r:System.IO.Compression.dll /r:System.Security.dll



