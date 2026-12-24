$f="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /target:winexe /codepage:65001 /out:FishHUD.exe /r:"$f\WPF\PresentationCore.dll" /r:"$f\WPF\PresentationFramework.dll" /r:"$f\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.Windows.Forms.dll /unsafe /r:"$f\System.Runtime.dll" /r:"$f\System.Threading.Tasks.dll" /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$f\System.Runtime.InteropServices.WindowsRuntime.dll" /r:C:\Windows\System32\WinMetadata\Windows.Foundation.winmd /r:C:\Windows\System32\WinMetadata\Windows.Globalization.winmd /r:C:\Windows\System32\WinMetadata\Windows.Media.winmd /r:C:\Windows\System32\WinMetadata\Windows.Graphics.winmd /r:C:\Windows\System32\WinMetadata\Windows.Storage.winmd Fish.cs Listings.cs /resource:listingDigits.json Buyer.cs /resource:buyerMasks.json /resource:prices.csv Assist.cs Journals.cs Capture.cs Themes.cs Scan.cs Market.cs Update.cs /r:System.Web.Extensions.dll Shared.cs Site.cs Profile.cs Driver.cs Garage.cs DigitNet.cs /resource:digits.bin Gauges.cs /resource:gauges.bin Fuel.cs /resource:cargo.bin Cargo.cs Trips.cs Reader.cs /resource:food.png /resource:water.png
if ($LASTEXITCODE) {throw "Build failed"}
$test=Start-Process .\FishHUD.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode) {throw "Test failed"}

# Configure HUD_SIGN_CERT with the thumbprint of a trusted code-signing certificate.
# Signing must precede both the update hash and the release archive.
if ($env:HUD_SIGN_CERT) {
    $thumb = $env:HUD_SIGN_CERT.Replace(' ', '')
    if ($thumb -notmatch '^[A-Fa-f0-9]{40}$') { throw 'Invalid HUD_SIGN_CERT thumbprint' }
    $tool = (Get-Command signtool.exe -ErrorAction Stop).Source
    & $tool sign /sha1 $thumb /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 FishHUD.exe
    if ($LASTEXITCODE) { throw 'Authenticode signing failed' }
    $signature = Get-AuthenticodeSignature -FilePath .\FishHUD.exe
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $thumb -or !$signature.TimeStamperCertificate) {
        throw 'Publisher or timestamp verification failed'
    }
} else {
    Write-Warning 'Unsigned build. Configure HUD_SIGN_CERT and SignTool for Authenticode.'
}

$version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path .\FishHUD.exe).Path).Version
$short=$version.ToString(3)
[void][IO.Directory]::CreateDirectory((Join-Path $PWD 'updates'))
Copy-Item FishHUD.exe "updates/FishHUD-$short.exe"
$sha=(Get-FileHash FishHUD.exe -Algorithm SHA256).Hash
Set-Content update.txt "$version $sha" -Encoding ascii
Compress-Archive -LiteralPath .\FishHUD.exe,.\prices.csv -DestinationPath FishHUD.zip -Force



