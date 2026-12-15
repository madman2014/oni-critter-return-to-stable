param([Parameter(Mandatory=$true)][string]$ManagedDir)
$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs=@('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','Assembly-CSharp.dll','Assembly-CSharp-firstpass.dll','0Harmony.dll','UnityEngine.dll','UnityEngine.CoreModule.dll')|ForEach-Object {"/reference:$(Join-Path $ManagedDir $_)"}
New-Item -ItemType Directory -Force "$PSScriptRoot\build"|Out-Null
& $csc (@('/nologo','/noconfig','/target:library','/optimize+','/nostdlib+','/langversion:5','/codepage:65001',"/out:$PSScriptRoot\build\CritterReturn.dll")+$refs+@("$PSScriptRoot\src\CritterReturn.cs","$PSScriptRoot\src\FullBuffPolicy.cs"))
if($LASTEXITCODE -ne 0){throw 'Compile failed'}
