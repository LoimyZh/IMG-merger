$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$writer = New-Object System.Resources.ResourceWriter "$PSScriptRoot\PhotoPair-1S.g.resources"
try {
    foreach ($file in Get-ChildItem fonts -File) {
        $writer.AddResource("fonts/" + $file.Name.ToLowerInvariant(), $file.OpenRead(), $true)
    }
} finally { $writer.Close() }
& "$fx\csc.exe" /resource:PhotoPair-1S.g.resources,PhotoPair-1S.g.resources /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:PhotoPair-1S.exe /resource:Main.xaml,Main.xaml /lib:"$fx\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll Photo.cs Main.cs Printer.cs Library.cs
if ($LASTEXITCODE) { throw "Compile failed" }
Remove-Item -LiteralPath "$PSScriptRoot\PhotoPair-1S.g.resources"





