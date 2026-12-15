$ErrorActionPreference='Stop'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach($test in @('ReturnTests','FullBuffTests')){
$out=Join-Path $PSScriptRoot ($test+'.exe')
& $csc /nologo /target:exe /langversion:5 /codepage:65001 "/out:$out" "$PSScriptRoot\..\src\CritterReturn.cs" "$PSScriptRoot\..\src\FullBuffPolicy.cs" "$PSScriptRoot\GameMocks.cs" "$PSScriptRoot\$test.cs"
if($LASTEXITCODE -ne 0){throw 'Test compilation failed'}
& $out
if($LASTEXITCODE -ne 0){throw 'Tests failed'}
}