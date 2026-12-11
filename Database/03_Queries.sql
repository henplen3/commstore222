USE CosmeticsStoreDB;
GO
-- Catalogue: three-table JOIN.
SELECT ProductID,ProductName,CategoryName,BrandName,Price,StockQuantity FROM dbo.v_ProductCatalogue;
-- Customer history: one row per order line; preserve sale-time prices.
SELECT c.FullName,o.OrderID,o.OrderDate,p.ProductName,d.Quantity,d.UnitPrice,d.Quantity*d.UnitPrice LineTotal
FROM dbo.CUSTOMER c JOIN dbo.[ORDER] o ON c.CustomerID=o.CustomerID
JOIN dbo.ORDER_DETAIL d ON o.OrderID=d.OrderID JOIN dbo.PRODUCT p ON d.ProductID=p.ProductID;
-- Reconcile header totals against line totals. Expected zero mismatches.
SELECT o.OrderID,o.TotalAmount,SUM(d.Quantity*d.UnitPrice) DetailTotal
FROM dbo.[ORDER] o JOIN dbo.ORDER_DETAIL d ON o.OrderID=d.OrderID
GROUP BY o.OrderID,o.TotalAmount HAVING o.TotalAmount<>SUM(d.Quantity*d.UnitPrice);
-- Revenue by day/month/year. Completed counter sales only.
SELECT CONVERT(date,OrderDate) SaleDay,COUNT(*) Orders,SUM(TotalAmount) Revenue
FROM dbo.[ORDER] WHERE Status='Completed' GROUP BY CONVERT(date,OrderDate);
SELECT CONVERT(char(7),OrderDate,23) SaleMonth,SUM(TotalAmount) Revenue
FROM dbo.[ORDER] WHERE Status='Completed' GROUP BY CONVERT(char(7),OrderDate,23);
SELECT YEAR(OrderDate) SaleYear,SUM(TotalAmount) Revenue
FROM dbo.[ORDER] WHERE Status='Completed' GROUP BY YEAR(OrderDate);
-- Gross product margin excludes overheads and is not net profit.
SELECT ProductID,ProductName,SUM(Quantity) Sold,SUM(Revenue) Revenue,SUM(GrossProfit) GrossProfit
FROM dbo.v_SaleLines WHERE Status='Completed' GROUP BY ProductID,ProductName;
SELECT EmployeeID,Employee,SUM(Revenue) Revenue,SUM(GrossProfit) GrossProfit
FROM dbo.v_SaleLines WHERE Status='Completed' GROUP BY EmployeeID,Employee;
-- Imported quantity is measured from receipts, never inferred from stock balance.
SELECT p.ProductID,p.ProductName,SUM(d.Quantity) ImportedUnits,SUM(d.Quantity*d.UnitCost) PurchaseCost
FROM dbo.PRODUCT p JOIN dbo.INVENTORY_RECEIPT_DETAIL d ON p.ProductID=d.ProductID
JOIN dbo.INVENTORY_RECEIPT r ON d.ReceiptID=r.ReceiptID GROUP BY p.ProductID,p.ProductName;
-- Integrity and performance evidence.
DBCC CHECKDB(N'CosmeticsStoreDB') WITH NO_INFOMSGS;
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
SELECT ProductID,ProductName,Price FROM dbo.PRODUCT WHERE ProductName LIKE N'Cocoon%';
SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;
GO
