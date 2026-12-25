# 사용법: powershell -ExecutionPolicy Bypass -File build.ps1 [-Test]
param([switch]$Test, [string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = if ($Test) { "$root\build\test" } else { "$root\build" }
if ($OutDir) { $out = $OutDir }
New-Item -ItemType Directory -Force $out | Out-Null
$common = @('/nologo','/nostdlib','/langversion:latest','/optimize+','/debug-','/deterministic','/highentropyva+','/unsafe','/utf8output','/codepage:65001','/nowarn:1701,1702')
$common += "/define:$(if ($Test) {'TESTHOOKS'} else {'RELEASE'})"
$common += 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','System.Xml','System.Web.Extensions' | ForEach-Object { "/r:`"$fx\$_.dll`"" }
$common += 'WindowsBase','PresentationCore','PresentationFramework','UIAutomationProvider','UIAutomationTypes','UIAutomationClient' | ForEach-Object { "/r:`"$fx\WPF\$_.dll`"" }

$jobs = @()
function Start-Build($name, $options, $files) {
  $exe = "$out\$name.exe"
  $newest = ($files + "$root\build.ps1" | Get-Item | Sort-Object LastWriteTime)[-1].LastWriteTime
  if ((Test-Path $exe) -and (Get-Item $exe).LastWriteTime -gt $newest) { return }
  $rsp = "$out\$name.rsp"
  [IO.File]::WriteAllLines($rsp, [string[]](@($common) + $options + "/out:`"$exe`"" + @($files | Where-Object { $_ -like '*.cs' } | ForEach-Object { "`"$_`"" })))
  $p = Start-Process $csc "/noconfig @`"$rsp`"" -NoNewWindow -PassThru -RedirectStandardOutput "$out\$name.log"
  $null = $p.Handle
  $script:jobs += [pscustomobject]@{ Name = $name; P = $p }
}

$assets = "$root\src\Styles.xaml", "$root\assets\app.ico", "$root\src\app.manifest"
Start-Build 'TodoMemo' @('/target:winexe', "/win32manifest:`"$root\src\app.manifest`"", "/win32icon:`"$root\assets\app.ico`"", "/res:`"$root\src\Styles.xaml`",Styles.xaml", "/res:`"$root\assets\app.ico`",app.ico") (@(Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName) + $assets)
if ($Test) {
  Start-Build 'UiDriver' @("/target:exe", "/win32manifest:`"$root\src\app.manifest`"") @("$root\tests\UiDriver.cs")
  if (Test-Path "$root\tests\ModelTests.cs") { Start-Build 'ModelTests' @("/target:exe", "/win32manifest:`"$root\src\app.manifest`"") @('tests\ModelTests.cs','src\Model.cs','src\Clock.cs','src\Holidays.cs','src\Storage.cs' | ForEach-Object { "$root\$_" }) }
}
function Wait-Builds {
  $bad = $false
  foreach ($j in $script:jobs) { $j.P.WaitForExit(); Get-Content "$out\$($j.Name).log" -Encoding UTF8; if ($j.P.ExitCode) { $bad = $true }; Remove-Item "$out\$($j.Name).rsp", "$out\$($j.Name).log" }
  if ($bad) { throw 'compile failed' }
}
Wait-Builds
if (-not $Test) {
  # 설치 파일: 앱을 품은 exe 하나
  $script:jobs = @()
  Start-Build 'TodoMemo-Setup-1.2.2' @('/target:winexe', "/win32manifest:`"$root\setup\setup.manifest`"", "/win32icon:`"$root\assets\app.ico`"", "/res:`"$out\TodoMemo.exe`",TodoMemo.exe") @("$root\setup\Setup.cs", "$root\setup\setup.manifest", "$out\TodoMemo.exe")
  Wait-Builds
  Get-FileHash "$out\TodoMemo-Setup-1.2.2.exe" | Format-List Hash, Path
}
Write-Host "built: $($jobs.Name -join ', ')"
