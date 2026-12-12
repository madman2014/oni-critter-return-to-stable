$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out=Join-Path $PSScriptRoot 'ReturnTests.exe'
& $csc /nologo /target:exe /langversion:5 /codepage:65001 "/out:$out" "$PSScriptRoot\..\src\CritterReturn.cs" "$PSScriptRoot\GameMocks.cs" "$PSScriptRoot\ReturnTests.cs"
if($LASTEXITCODE -ne 0){throw 'Test compilation failed'}
& $out
if($LASTEXITCODE -ne 0){throw 'Tests failed'}
