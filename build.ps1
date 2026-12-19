$f="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /target:winexe /codepage:65001 /out:FishOver-v5.2.exe /r:"$f\WPF\PresentationCore.dll" /r:"$f\WPF\PresentationFramework.dll" /r:"$f\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /unsafe /r:"$f\System.Runtime.dll" /r:"$f\System.Threading.Tasks.dll" /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$f\System.Runtime.InteropServices.WindowsRuntime.dll" /r:C:\Windows\System32\WinMetadata\Windows.Foundation.winmd /r:C:\Windows\System32\WinMetadata\Windows.Globalization.winmd /r:C:\Windows\System32\WinMetadata\Windows.Media.winmd /r:C:\Windows\System32\WinMetadata\Windows.Graphics.winmd /r:C:\Windows\System32\WinMetadata\Windows.Storage.winmd Fish.cs Scan.cs Market.cs
if ($LASTEXITCODE) {throw "Build failed"}
$test=Start-Process .\FishOver-v5.2.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode) {throw "Test failed"}









