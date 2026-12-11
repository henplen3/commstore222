$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$server = '.\SQLEXPRESS'
$testName = 'CosmeticsStoreDB_Test_' + (Get-Date -Format 'yyyyMMdd_HHmmss')
$schema = [IO.File]::ReadAllText((Join-Path $root 'Database\01_CreateDatabase.sql')).Replace('CosmeticsStoreDB',$testName)
$tempScript = Join-Path ([IO.Path]::GetTempPath()) ($testName+'.sql')
[IO.File]::WriteAllText($tempScript,$schema)
& sqlcmd -S $server -E -C -b -i $tempScript
if ($LASTEXITCODE -ne 0) { throw 'Test database creation failed.' }
$env:COSMETICS_TEST_DATABASE = $testName
$exe = Join-Path $root 'CosmeticsStore\bin\Release\CosmeticsStore.exe'
$testRun = Start-Process -FilePath $exe -ArgumentList '--test','--evidence' -PassThru -WindowStyle Hidden
$testRun.WaitForExit()
Get-Content -LiteralPath (Join-Path $root 'Evidence\test-summary.txt')
if ($testRun.ExitCode -ne 0) { throw 'Integration tests failed; inspect Evidence/test-results.csv.' }
Write-Output "Test data retained in $testName. The demonstration database was not modified."
