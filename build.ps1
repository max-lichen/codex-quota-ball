$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    Add-Type -AssemblyName System.Drawing
    $image = [Drawing.Bitmap]::new(64,64)
    $g = [Drawing.Graphics]::FromImage($image)
    $g.SmoothingMode = 'AntiAlias'
    $ink = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#FAFAFA'))
    $stroke = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#101010'), 6)
    $g.FillEllipse($ink, 0,0,63,63)
    $g.DrawArc($stroke, 7,7,49,49,-90,300)
    $g.FillEllipse([Drawing.Brushes]::Black,23,23,18,18)
    $ico = [Drawing.Icon]::FromHandle($image.GetHicon())
    $stream = [IO.File]::Create((Join-Path $PSScriptRoot 'orb.ico'))
    try { $ico.Save($stream) } finally {
        $stream.Dispose()
        $ico.Dispose()
        $stroke.Dispose()
        $ink.Dispose()
        $g.Dispose()
        $image.Dispose()
    }
    & "$fx\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:CodexQuota.exe /win32icon:orb.ico /resource:Orb.xaml,Orb.xaml "/lib:$fx\WPF" /reference:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll Orb.cs Quota.cs Motion.cs Charge.cs Ink.cs Tail.cs Test.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
} finally { Pop-Location }
