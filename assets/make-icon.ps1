# app.ico 를 그린다 (노란 메모지에 체크 표시)
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($n in 16,20,24,32,40,48,64,256) {
  $b = New-Object Drawing.Bitmap $n,$n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.ScaleTransform($n/32,$n/32)
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $p.AddArc(2,2,10,10,180,90); $p.AddArc(20,2,10,10,270,90); $p.AddArc(20,20,10,10,0,90); $p.AddArc(2,20,10,10,90,90); $p.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#FFE08A'))),$p)
  $g.SetClip($p); $g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#F5C542'))),0,0,32,9); $g.ResetClip()
  $pen = New-Object Drawing.Pen ([Drawing.ColorTranslator]::FromHtml('#8A5E00')),3.6; $pen.StartCap='Round'; $pen.EndCap='Round'; $pen.LineJoin='Round'
  $g.DrawLines($pen,[Drawing.PointF[]]@((New-Object Drawing.PointF 9.5,19),(New-Object Drawing.PointF 14.2,23.5),(New-Object Drawing.PointF 22.8,14)))
  $m = New-Object IO.MemoryStream; $b.Save($m,'Png'); ,@($n,$m.ToArray())
}
$fs = [IO.File]::Create("$PSScriptRoot\app.ico"); $w = New-Object IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count); $off = 6 + 16*$pngs.Count
foreach ($x in $pngs) { $s = [byte]($x[0] % 256); $w.Write($s); $w.Write($s); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$x[1].Length); $w.Write([uint32]$off); $off += $x[1].Length }
foreach ($x in $pngs) { $w.Write([byte[]]$x[1]) }
$w.Close()
