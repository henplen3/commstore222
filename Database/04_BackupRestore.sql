:ON ERROR EXIT
/* Run with an authorised Windows SQL administrator. Restores a NEW database only. */
USE master;
GO
DECLARE @backup nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))+N'\CosmeticsStoreDB_coursework.bak';
BACKUP DATABASE CosmeticsStoreDB TO DISK=@backup WITH COPY_ONLY,CHECKSUM,NAME=N'Cosmetics coursework verified full backup';
RESTORE VERIFYONLY FROM DISK=@backup WITH CHECKSUM;
SELECT @backup BackupFile;
IF DB_ID(N'CosmeticsStoreDB_RecoveryTest') IS NOT NULL
 THROW 50001,'RecoveryTest exists; preserve it and choose a new target name for another drill.',1;
DECLARE @data nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath'))+N'\CosmeticsStoreDB_RecoveryTest.mdf';
DECLARE @log nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultLogPath'))+N'\CosmeticsStoreDB_RecoveryTest_log.ldf';
RESTORE DATABASE CosmeticsStoreDB_RecoveryTest FROM DISK=@backup WITH
 MOVE N'CosmeticsStoreDB' TO @data, MOVE N'CosmeticsStoreDB_log' TO @log,RECOVERY;
DBCC CHECKDB(N'CosmeticsStoreDB_RecoveryTest') WITH NO_INFOMSGS;
SELECT 'PRODUCT' TableName,(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.PRODUCT) SourceRows,(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.PRODUCT) RestoredRows
UNION ALL SELECT 'CUSTOMER',(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.CUSTOMER),(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.CUSTOMER)
UNION ALL SELECT 'EMPLOYEE',(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.EMPLOYEE),(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.EMPLOYEE)
UNION ALL SELECT 'ORDER',(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.[ORDER]),(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.[ORDER])
UNION ALL SELECT 'ORDER_DETAIL',(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.ORDER_DETAIL),(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.ORDER_DETAIL)
UNION ALL SELECT 'INVENTORY_RECEIPT',(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.INVENTORY_RECEIPT),(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.INVENTORY_RECEIPT)
UNION ALL SELECT 'INVENTORY_RECEIPT_DETAIL',(SELECT COUNT(*) FROM CosmeticsStoreDB.dbo.INVENTORY_RECEIPT_DETAIL),(SELECT COUNT(*) FROM CosmeticsStoreDB_RecoveryTest.dbo.INVENTORY_RECEIPT_DETAIL);
GO
