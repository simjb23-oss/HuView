# 빌드: powershell -File build.ps1  (소스는 UTF-8 이라 /codepage:65001 필수) — HuView.exe, HuView3D.exe 를 만든다
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$refs = @("/r:$wpf\PresentationFramework.dll", "/r:$wpf\PresentationCore.dll", "/r:$wpf\WindowsBase.dll", "/r:$fw\System.Core.dll", "/r:$fw\System.Xaml.dll", "/r:$fw\System.Windows.Forms.dll", "/r:$fw\System.Drawing.dll", "/r:$fw\Microsoft.VisualBasic.dll")
$common = @("/nologo", "/codepage:65001", "/target:winexe", "/optimize+", "/win32icon:$PSScriptRoot\icon\huview.ico", "/resource:$PSScriptRoot\lang.tsv,lang.tsv")
& "$fw\csc.exe" @common "/out:$PSScriptRoot\HuView.exe" @refs "$PSScriptRoot\src\HuView.cs" "$PSScriptRoot\src\HuromAd.cs" "$PSScriptRoot\src\Lang.cs"
& "$fw\csc.exe" @common "/out:$PSScriptRoot\HuView3D.exe" @refs "$PSScriptRoot\src\HuView3D.cs" "$PSScriptRoot\src\HuromAd.cs" "$PSScriptRoot\src\Lang.cs"
