USE CosmeticsStoreDB;
GO
SET NOCOUNT ON;
SET XACT_ABORT OFF;
DECLARE @results TABLE(TestID varchar(8), TestName nvarchar(150), Expected nvarchar(200), Actual nvarchar(200), Result varchar(8));
DECLARE @n int,@id int,@before int,@after int;
SELECT @n=COUNT(*) FROM sys.foreign_keys WHERE is_disabled=0 AND is_not_trusted=0;
INSERT @results VALUES('SQL01','Relational integrity','10 trusted enabled foreign keys',CONCAT(@n,' trusted enabled FKs'),IIF(@n=10,'PASS','FAIL'));
BEGIN TRAN;
BEGIN TRY
 UPDATE dbo.PRODUCT SET Price=-1 WHERE ProductID=1;
 INSERT @results VALUES('SQL02','Negative price','CHECK constraint rejection','Unexpected acceptance','FAIL');
END TRY BEGIN CATCH
 SELECT @n=ERROR_NUMBER();
 ROLLBACK;
 INSERT @results VALUES('SQL02','Negative price','Error 547',CONCAT('Error ',@n),IIF(@n=547,'PASS','FAIL'));
END CATCH;
IF @@TRANCOUNT>0 ROLLBACK;
BEGIN TRAN;
BEGIN TRY
 UPDATE dbo.PRODUCT SET StockQuantity=-1 WHERE ProductID=1;
END TRY BEGIN CATCH
 SELECT @n=ERROR_NUMBER();ROLLBACK;
 INSERT @results VALUES('SQL03','Negative stock','Error 547',CONCAT('Error ',@n),IIF(@n=547,'PASS','FAIL'));
END CATCH;
IF @@TRANCOUNT>0 BEGIN ROLLBACK;INSERT @results VALUES('SQL03','Negative stock','Rejection','Accepted','FAIL'); END;
BEGIN TRAN;
BEGIN TRY
 INSERT dbo.ORDER_DETAIL VALUES(1,5,0,100,50);
END TRY BEGIN CATCH
 SELECT @n=ERROR_NUMBER();ROLLBACK;
 INSERT @results VALUES('SQL04','Zero order quantity','Error 547',CONCAT('Error ',@n),IIF(@n=547,'PASS','FAIL'));
END CATCH;
IF @@TRANCOUNT>0 BEGIN ROLLBACK;INSERT @results VALUES('SQL04','Zero order quantity','Rejection','Accepted','FAIL'); END;
BEGIN TRAN;
BEGIN TRY
 INSERT dbo.PRODUCT(ProductName,Price,CostPrice,CategoryID,BrandID) VALUES('Bad FK',1,1,999999,1);
END TRY BEGIN CATCH
 SELECT @n=ERROR_NUMBER();ROLLBACK;
 INSERT @results VALUES('SQL05','Missing category FK','Error 547',CONCAT('Error ',@n),IIF(@n=547,'PASS','FAIL'));
END CATCH;
IF @@TRANCOUNT>0 BEGIN ROLLBACK;INSERT @results VALUES('SQL05','Missing category FK','Rejection','Accepted','FAIL'); END;
BEGIN TRAN;
BEGIN TRY
 DELETE dbo.PRODUCT WHERE ProductID=1;
END TRY BEGIN CATCH
 SELECT @n=ERROR_NUMBER();ROLLBACK;
 INSERT @results VALUES('SQL06','Preserve sold product','Error 547',CONCAT('Error ',@n),IIF(@n=547,'PASS','FAIL'));
END CATCH;
IF @@TRANCOUNT>0 BEGIN ROLLBACK;INSERT @results VALUES('SQL06','Preserve sold product','Rejection','Accepted','FAIL'); END;
BEGIN TRAN;
INSERT dbo.PRODUCT(ProductName,Price,CostPrice,CategoryID,BrandID) VALUES('SQL CRUD QA',100,50,1,1);
SET @id=SCOPE_IDENTITY();
UPDATE dbo.PRODUCT SET Price=120 WHERE ProductID=@id;
SELECT @n=COUNT(*) FROM dbo.PRODUCT WHERE ProductID=@id AND Price=120;
DELETE dbo.PRODUCT WHERE ProductID=@id;
SELECT @after=COUNT(*) FROM dbo.PRODUCT WHERE ProductID=@id;
ROLLBACK;
INSERT @results VALUES('SQL07','CRUD persistence in transaction','Inserted, updated=120, deleted',CONCAT('Updated rows=',@n,'; rows after delete=',@after),IIF(@n=1 AND @after=0,'PASS','FAIL'));
SELECT @n=COUNT(*) FROM (SELECT o.OrderID FROM dbo.[ORDER] o JOIN dbo.ORDER_DETAIL d ON o.OrderID=d.OrderID GROUP BY o.OrderID,o.TotalAmount HAVING o.TotalAmount<>SUM(d.Quantity*d.UnitPrice)) x;
INSERT @results VALUES('SQL08','Order total reconciliation','0 mismatches',CONCAT(@n,' mismatches'),IIF(@n=0,'PASS','FAIL'));
DECLARE @revenue decimal(18,2),@profit decimal(18,2),@import int;
SELECT @revenue=SUM(TotalAmount) FROM dbo.[ORDER] WHERE Status='Completed';
SELECT @profit=SUM(GrossProfit) FROM dbo.v_SaleLines WHERE Status='Completed';
SELECT @import=SUM(Quantity) FROM dbo.INVENTORY_RECEIPT_DETAIL;
INSERT @results VALUES('SQL09','Revenue, gross profit and receipts','1439000 revenue; 562000 gross; 300 imported',CONCAT(@revenue,' / ',@profit,' / ',@import),IIF(@revenue=1439000 AND @profit=562000 AND @import=300,'PASS','FAIL'));
BEGIN TRAN;
SELECT @before=StockQuantity FROM dbo.PRODUCT WHERE ProductID=1;
UPDATE dbo.PRODUCT SET StockQuantity=StockQuantity-(@before+1) WHERE ProductID=1 AND StockQuantity>=@before+1;
SET @n=@@ROWCOUNT;
SELECT @after=StockQuantity FROM dbo.PRODUCT WHERE ProductID=1;
ROLLBACK;
INSERT @results VALUES('SQL10','Conditional oversell protection','0 updated; stock unchanged',CONCAT('Updated=',@n,'; before=',@before,'; after=',@after),IIF(@n=0 AND @before=@after,'PASS','FAIL'));
BEGIN TRAN;
SELECT @before=StockQuantity FROM dbo.PRODUCT WHERE ProductID=1;
UPDATE dbo.PRODUCT SET StockQuantity=StockQuantity-1 WHERE ProductID=1;
ROLLBACK;
SELECT @after=StockQuantity FROM dbo.PRODUCT WHERE ProductID=1;
INSERT @results VALUES('SQL11','Rollback restores stock','Stock unchanged after rollback',CONCAT('Before=',@before,'; after=',@after),IIF(@before=@after,'PASS','FAIL'));
EXECUTE AS USER='CourseworkSales';
BEGIN TRY
 SELECT @n=COUNT(*) FROM dbo.EMPLOYEE;
 REVERT;
 INSERT @results VALUES('SQL12','SQL sales role restriction','Permission denied','Accepted','FAIL');
END TRY BEGIN CATCH
 SELECT @n=ERROR_NUMBER();REVERT;
 INSERT @results VALUES('SQL12','SQL sales role restriction','Error 229',CONCAT('Error ',@n),IIF(@n=229,'PASS','FAIL'));
END CATCH;
SELECT * FROM @results ORDER BY TestID;
SELECT COUNT(*) Executed,SUM(IIF(Result='PASS',1,0)) Passed,SUM(IIF(Result='FAIL',1,0)) Failed FROM @results;
IF EXISTS(SELECT 1 FROM @results WHERE Result='FAIL') THROW 50002,'One or more SQL checks failed. Inspect results.',1;
GO
