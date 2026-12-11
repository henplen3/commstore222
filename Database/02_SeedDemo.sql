USE CosmeticsStoreDB;
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS(SELECT 1 FROM dbo.EMPLOYEE) THROW 50000,'Seed already exists; nothing overwritten.',1;
INSERT dbo.EMPLOYEE(FullName,Position,Role,Username,PasswordHash) VALUES
(N'Admin Demo',N'Store manager','Admin','admin','PBKDF2$150000$Erv0UJqWmRbqj6m5EKDVKQ==$d4Rtk/p1iqK9RPpbdTXMIHp7zSxVKxZSaPel5iF0Qic='),
(N'Sales Demo',N'Sales assistant','Sales','sales','PBKDF2$150000$ci8vfex8yL2qhdo/rT1crQ==$cdD3+cc37qOYDhMuBtdgrvcICWEDclZuZ3wxwhHQo0s='),
(N'Warehouse Demo',N'Warehouse staff','Warehouse','warehouse','PBKDF2$150000$6BJujXJEyX7ZvIj8SzCi7A==$VA4OjAU/NGkO2VKVTw8Bzi7YF4N/X7+ILwDROqLw4ro=');
INSERT dbo.INVENTORY_RECEIPT(EmployeeID,Note) VALUES(1,N'Opening stock demonstration');
INSERT dbo.INVENTORY_RECEIPT_DETAIL(ReceiptID,ProductID,Quantity,UnitCost) SELECT 1,ProductID,50,CostPrice FROM dbo.PRODUCT;
UPDATE dbo.PRODUCT SET StockQuantity=50;
INSERT dbo.[ORDER](CustomerID,EmployeeID,TotalAmount,Status) VALUES(1,2,579000,'Completed'),(2,2,860000,'Completed');
INSERT dbo.ORDER_DETAIL VALUES(1,1,2,175000,105000),(1,2,1,229000,140000),(2,3,1,365000,230000),(2,4,3,165000,99000);
UPDATE dbo.PRODUCT SET StockQuantity=StockQuantity-(SELECT COALESCE(SUM(d.Quantity),0) FROM dbo.ORDER_DETAIL d WHERE d.ProductID=PRODUCT.ProductID);
INSERT dbo.AUDIT_LOG(EmployeeID,Action,Details) VALUES(1,'Initialise demo','Synthetic catalogue, customers, opening stock and paid counter sales');
COMMIT;
SELECT ProductID,ProductName,StockQuantity FROM dbo.PRODUCT;