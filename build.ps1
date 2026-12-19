param([string]$OutputName="WE-Lite.exe")
$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force -Path bin | Out-Null
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize /codepage:65001 /out:bin\$OutputName /resource:Main.xaml,Main.xaml /win32manifest:app.manifest /win32icon:assets\WE-Lite.ico /resource:assets\WE-Lite.ico,WE-Lite.ico /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:"$fw\WPF\WindowsBase.dll" /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\PresentationFramework.dll" /r:System.Xaml.dll *.cs
if($LASTEXITCODE){throw 'Compile failed'}
