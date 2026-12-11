param(
 [string]$Server = '.\SQLEXPRESS',
 [string]$Database = 'CosmeticsStoreDB',
 [string]$BackupDirectory = (Join-Path $PSScriptRoot 'Backups'),
 [switch]$CheckIntegrity
)
# Invoke with an authorised Windows SQL identity. No schedule is installed by this script.
$ErrorActionPreference = 'Stop'
if ($Database -notmatch '^[A-Za-z0-9_]+$') { throw 'Invalid database name.' }
New-Item -ItemType Directory -Force -Path $BackupDirectory | Out-Null
$backupRoot = [IO.Path]::GetFullPath($BackupDirectory)
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$backupFile = Join-Path $backupRoot ($Database + '_' + $stamp + '.bak')
$quotedBackup = $backupFile.Replace("'", "''")
$sql = "BACKUP DATABASE [$Database] TO DISK=N'$quotedBackup' WITH COPY_ONLY,CHECKSUM; RESTORE VERIFYONLY FROM DISK=N'$quotedBackup' WITH CHECKSUM;"
if ($CheckIntegrity) { $sql += " DBCC CHECKDB(N'$Database') WITH NO_INFOMSGS;" }
$logFile = Join-Path $backupRoot ($Database + '_' + $stamp + '.log')
& sqlcmd -S $Server -E -C -b -Q $sql -o $logFile
if ($LASTEXITCODE -ne 0) { throw "Backup or validation failed. Inspect $logFile" }
Write-Output "Verified backup: $backupFile"
# Keep off-device copies and review retention separately. No existing backups are deleted.
