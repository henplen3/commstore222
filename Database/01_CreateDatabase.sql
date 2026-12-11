/* Cosmetics Store: shared schema for Unit 04 Parts 1 and 2.
   Run against .\SQLEXPRESS with Windows Authentication. Never drops a database. */
USE master;
GO
IF DB_ID(N'CosmeticsStoreDB') IS NOT NULL
    THROW 50000, 'CosmeticsStoreDB already exists. Use the existing database or choose a separate name; this script does not overwrite it.', 1;
GO
CREATE DATABASE CosmeticsStoreDB;
GO
ALTER DATABASE CosmeticsStoreDB SET RECOVERY SIMPLE;
GO
USE CosmeticsStoreDB;
GO
CREATE TABLE dbo.CATEGORY(CategoryID int IDENTITY PRIMARY KEY, CategoryName nvarchar(100) NOT NULL UNIQUE, Description nvarchar(500));
CREATE TABLE dbo.BRAND(BrandID int IDENTITY PRIMARY KEY, BrandName nvarchar(100) NOT NULL UNIQUE, Country nvarchar(100));
CREATE TABLE dbo.EMPLOYEE(
 EmployeeID int IDENTITY PRIMARY KEY, FullName nvarchar(150) NOT NULL,
 Position nvarchar(100) NOT NULL, Role varchar(10) NOT NULL CHECK(Role IN('Admin','Sales','Warehouse')),
 Username varchar(60) NOT NULL UNIQUE, PasswordHash varchar(300) NOT NULL,
 MustChangePassword bit NOT NULL DEFAULT 1, IsActive bit NOT NULL DEFAULT 1, CreatedAt datetime2 NOT NULL DEFAULT SYSDATETIME());
CREATE TABLE dbo.CUSTOMER(CustomerID int IDENTITY PRIMARY KEY, FullName nvarchar(150) NOT NULL,
 Email varchar(150) NULL, PhoneNumber varchar(20) NOT NULL UNIQUE, Address nvarchar(300) NULL);
CREATE TABLE dbo.PRODUCT(ProductID int IDENTITY PRIMARY KEY, ProductName nvarchar(200) NOT NULL,
 Price decimal(18,2) NOT NULL CHECK(Price>=0), CostPrice decimal(18,2) NOT NULL CHECK(CostPrice>=0),
 StockQuantity int NOT NULL DEFAULT 0 CHECK(StockQuantity>=0), Description nvarchar(500), ProductImage nvarchar(400),
 CategoryID int NOT NULL REFERENCES dbo.CATEGORY(CategoryID), BrandID int NOT NULL REFERENCES dbo.BRAND(BrandID));
CREATE TABLE dbo.[ORDER](OrderID int IDENTITY PRIMARY KEY, CustomerID int NOT NULL REFERENCES dbo.CUSTOMER(CustomerID),
 EmployeeID int NOT NULL REFERENCES dbo.EMPLOYEE(EmployeeID), OrderDate datetime2 NOT NULL DEFAULT SYSDATETIME(),
 TotalAmount decimal(18,2) NOT NULL CHECK(TotalAmount>=0), Status varchar(12) NOT NULL CHECK(Status IN('Completed','Cancelled')));
CREATE TABLE dbo.ORDER_DETAIL(OrderID int NOT NULL REFERENCES dbo.[ORDER](OrderID), ProductID int NOT NULL REFERENCES dbo.PRODUCT(ProductID),
 Quantity int NOT NULL CHECK(Quantity>0), UnitPrice decimal(18,2) NOT NULL CHECK(UnitPrice>=0),
 UnitCostAtSale decimal(18,2) NOT NULL CHECK(UnitCostAtSale>=0), PRIMARY KEY(OrderID,ProductID));
CREATE TABLE dbo.INVENTORY_RECEIPT(ReceiptID int IDENTITY PRIMARY KEY, EmployeeID int NOT NULL REFERENCES dbo.EMPLOYEE(EmployeeID),
 ReceiptDate datetime2 NOT NULL DEFAULT SYSDATETIME(), Note nvarchar(300));
CREATE TABLE dbo.INVENTORY_RECEIPT_DETAIL(ReceiptID int NOT NULL REFERENCES dbo.INVENTORY_RECEIPT(ReceiptID),
 ProductID int NOT NULL REFERENCES dbo.PRODUCT(ProductID), Quantity int NOT NULL CHECK(Quantity>0),
 UnitCost decimal(18,2) NOT NULL CHECK(UnitCost>=0), PRIMARY KEY(ReceiptID,ProductID));
CREATE TABLE dbo.AUDIT_LOG(AuditID int IDENTITY PRIMARY KEY, EmployeeID int NULL REFERENCES dbo.EMPLOYEE(EmployeeID),
 Action nvarchar(80) NOT NULL, Details nvarchar(400) NOT NULL, CreatedAt datetime2 NOT NULL DEFAULT SYSDATETIME());
CREATE INDEX IX_Product_Name ON dbo.PRODUCT(ProductName) INCLUDE(Price,StockQuantity);
CREATE INDEX IX_Product_Category ON dbo.PRODUCT(CategoryID);
CREATE INDEX IX_Product_Brand ON dbo.PRODUCT(BrandID);
CREATE INDEX IX_Order_Date ON dbo.[ORDER](OrderDate) INCLUDE(Status,TotalAmount,EmployeeID,CustomerID);
CREATE INDEX IX_Order_Customer ON dbo.[ORDER](CustomerID);
CREATE INDEX IX_Order_Employee ON dbo.[ORDER](EmployeeID);
CREATE INDEX IX_Detail_Product ON dbo.ORDER_DETAIL(ProductID);
CREATE INDEX IX_Receipt_Date ON dbo.INVENTORY_RECEIPT(ReceiptDate);
CREATE INDEX IX_ReceiptDetail_Product ON dbo.INVENTORY_RECEIPT_DETAIL(ProductID);
GO
INSERT dbo.CATEGORY(CategoryName,Description) VALUES
 (N'Skincare',N'Daily skin care'),(N'Makeup',N'Colour cosmetics'),(N'Cleansing',N'Cleansers and makeup removal');
INSERT dbo.BRAND(BrandName,Country) VALUES(N'Cocoon',N'Vietnam'),(N'Maybelline',N'USA'),(N'La Roche-Posay',N'France');
INSERT dbo.PRODUCT(ProductName,Price,CostPrice,CategoryID,BrandID,Description) VALUES
 (N'Cocoon Winter Melon Toner 140ml',175000,105000,1,1,N'Oil control toner'),
 (N'Maybelline SuperStay Lipstick',229000,140000,2,2,N'Long lasting lipstick'),
 (N'La Roche-Posay Cleanser 200ml',365000,230000,3,3,N'Gentle facial cleanser'),
 (N'Cocoon Coffee Body Scrub 200ml',165000,99000,1,1,N'Coffee body polish'),
 (N'Maybelline Fit Me Foundation',258000,155000,2,2,N'Foundation'),
 (N'Cocoon Rose Cleansing Water 500ml',265000,160000,3,1,N'Makeup remover');
INSERT dbo.CUSTOMER(FullName,Email,PhoneNumber,Address) VALUES
 (N'Khach Demo 01','demo01@example.test','0900000001',N'Demo address 01'),
 (N'Khach Demo 02','demo02@example.test','0900000002',N'Demo address 02'),
 (N'Khach Demo 03','demo03@example.test','0900000003',N'Demo address 03');
GO
CREATE VIEW dbo.v_ProductCatalogue AS
SELECT p.ProductID,p.ProductName,p.Price,p.CostPrice,p.StockQuantity,p.Description,p.ProductImage,
 p.CategoryID,c.CategoryName,p.BrandID,b.BrandName
FROM dbo.PRODUCT p JOIN dbo.CATEGORY c ON p.CategoryID=c.CategoryID JOIN dbo.BRAND b ON p.BrandID=b.BrandID;
GO
CREATE VIEW dbo.v_SaleLines AS
SELECT o.OrderID,o.OrderDate,o.Status,o.CustomerID,o.EmployeeID,e.FullName Employee,p.ProductID,p.ProductName,
 d.Quantity,d.UnitPrice,d.UnitCostAtSale,d.Quantity*d.UnitPrice Revenue,
 d.Quantity*(d.UnitPrice-d.UnitCostAtSale) GrossProfit
FROM dbo.[ORDER] o JOIN dbo.ORDER_DETAIL d ON o.OrderID=d.OrderID
 JOIN dbo.PRODUCT p ON p.ProductID=d.ProductID JOIN dbo.EMPLOYEE e ON e.EmployeeID=o.EmployeeID;
GO
CREATE ROLE CosmeticsSales;
CREATE ROLE CosmeticsWarehouse;
CREATE ROLE CosmeticsAdmin;
GRANT SELECT ON dbo.v_ProductCatalogue TO CosmeticsSales, CosmeticsWarehouse;
GRANT SELECT,INSERT,UPDATE,DELETE ON dbo.CUSTOMER TO CosmeticsSales;
DENY SELECT,INSERT,UPDATE,DELETE ON dbo.EMPLOYEE TO CosmeticsSales, CosmeticsWarehouse;
DENY SELECT ON dbo.v_SaleLines TO CosmeticsSales, CosmeticsWarehouse;
GRANT CONTROL ON DATABASE::CosmeticsStoreDB TO CosmeticsAdmin;
CREATE USER CourseworkSales WITHOUT LOGIN;
CREATE USER CourseworkWarehouse WITHOUT LOGIN;
ALTER ROLE CosmeticsSales ADD MEMBER CourseworkSales;
ALTER ROLE CosmeticsWarehouse ADD MEMBER CourseworkWarehouse;
GO
