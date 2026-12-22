param([Parameter(Mandatory=$true)][string]$Game)
$ErrorActionPreference="Stop"
$src=Join-Path $PSScriptRoot 'Source'
$dest=Join-Path $PSScriptRoot 'build'
$managed=Join-Path $Game 'Chill With You_Data\Managed'
$net=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $net 'csc.exe'
if(!(Test-Path -LiteralPath "$managed\Assembly-CSharp.dll")){throw "Game not found"}
New-Item -ItemType Directory -Path $dest -Force |Out-Null
$refs=@('mscorlib','System','System.Core','netstandard','Assembly-CSharp','UnityEngine','UnityEngine.CoreModule','UnityEngine.ImageConversionModule','UnityEngine.InputLegacyModule','UnityEngine.AnimationModule','UnityEngine.PhysicsModule','UnityEngine.AudioModule','UnityEngine.TextRenderingModule')|ForEach-Object{"/r:$managed\$_.dll"}
& $csc /nologo /noconfig /nostdlib /target:library /optimize+ /codepage:65001 "/out:$dest\ChillBP.dll" @refs "$src\ChillBP.cs"
if($LASTEXITCODE){throw "Plugin compile failed"}
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object{"/r:$net\WPF\$_.dll"}
$refs+=@('/r:System.Web.Extensions.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll',"/resource:$dest\ChillBP.dll,plugin")
$refs+=@('import.py','convert.py','validate.py','skeleton.py','Main.xaml')|ForEach-Object{"/resource:$src\$_,$_"}
$inputs=@('Setup.cs','Core.cs','Portrait.cs','Feedback.cs','Launcher.cs')|ForEach-Object{"$src\$_"}
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ "/out:$dest\ChillBP-Launcher.exe" @refs @inputs
if($LASTEXITCODE){throw "Launcher compile failed"}

