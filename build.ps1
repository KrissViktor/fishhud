$f="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /target:winexe /codepage:65001 /out:FishHUD.exe /r:"$f\WPF\PresentationCore.dll" /r:"$f\WPF\PresentationFramework.dll" /r:"$f\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.Windows.Forms.dll /unsafe /r:"$f\System.Runtime.dll" /r:"$f\System.Threading.Tasks.dll" /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$f\System.Runtime.InteropServices.WindowsRuntime.dll" /r:C:\Windows\System32\WinMetadata\Windows.Foundation.winmd /r:C:\Windows\System32\WinMetadata\Windows.Globalization.winmd /r:C:\Windows\System32\WinMetadata\Windows.Media.winmd /r:C:\Windows\System32\WinMetadata\Windows.Graphics.winmd /r:C:\Windows\System32\WinMetadata\Windows.Storage.winmd Fish.cs Scan.cs Market.cs Update.cs /r:System.Web.Extensions.dll Shared.cs Site.cs Profile.cs Driver.cs Garage.cs Fuel.cs Trips.cs Reader.cs /resource:food.png /resource:water.png
if ($LASTEXITCODE) {throw "Build failed"}
$test=Start-Process .\FishHUD.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode) {throw "Test failed"}













$version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path .\FishHUD.exe).Path).Version
$short=$version.ToString(3)
[void][IO.Directory]::CreateDirectory((Join-Path $PWD 'updates'))
Copy-Item FishHUD.exe "updates/FishHUD-$short.exe"
$sha=(Get-FileHash FishHUD.exe -Algorithm SHA256).Hash
Set-Content update.txt "$version $sha" -Encoding ascii
Compress-Archive -LiteralPath .\FishHUD.exe,.\prices.csv -DestinationPath FishHUD.zip -Force



