using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace CosmeticsStore
{
    public static class IntegrationTests
    {
        static DataTable results; static string output; static bool evidence; static StoreService admin; static int passed, failed;
        public static void Run(bool capture)
        {
            // Always use a separate database; no tests run against the coursework deliverable database.
            var builder = new System.Data.SqlClient.SqlConnectionStringBuilder(Db.ConnectionString);
            builder.InitialCatalog = Environment.GetEnvironmentVariable("COSMETICS_TEST_DATABASE") ?? "CosmeticsStoreDB_Test";
            Db.ConnectionString = builder.ConnectionString;
            if (Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM dbo.EMPLOYEE")) != 0)
                throw new InvalidOperationException("Use a fresh CosmeticsStoreDB_Test. Existing test data is preserved.");
            output = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Evidence"));
            Directory.CreateDirectory(output);
            evidence = capture;
            results = new DataTable();
            foreach (var col in new[] { "ID", "Requirement", "Input and procedure", "Expected result", "Actual result", "Status", "Evidence" })
                results.Columns.Add(col);
            Program.Seed();
            admin = new StoreService();
            int product = 0, customer = 0, employee = 0, order = 0;
            var now = DateTime.Today;
            Test("TC01", "UR01 / SR02", "Valid admin and temporary password", "Authenticated; first-change flag true", () => { admin.Login("admin", "Welcome@7407"); Assert(admin.Session.MustChange, "First-change flag true"); return "Admin authenticated; MustChangePassword=True"; }, () => { var f = new LoginForm(); f.EvidenceAttempt("admin", "Welcome@7407"); return f; });
            Test("TC02", "UR01", "admin / Wrong@7407", "Login rejected; session absent", () => { var s = new StoreService(); Reject(() => s.Login("admin", "Wrong@7407")); Assert(s.Session == null, "No session"); return "Invalid login rejected; Session=null"; }, () => { var f = new LoginForm(); f.EvidenceAttempt("admin", "Wrong@7407"); return f; });
            Test("TC03", "UR01", "Blank username and password", "Required-field rejection", () => { Reject(() => new StoreService().Login("", "")); return "Enter username and password"; }, () => { var f = new LoginForm(); f.EvidenceAttempt("", ""); return f; });
            Test("TC04", "SR02", "Attempt product access before initial password change", "Access blocked", () => { Reject(() => admin.Products()); return "Change the temporary password before continuing"; }, () => new PasswordForm(admin, true));
            Test("TC05", "UR01 / SR02", "Change Welcome@7407 to TestAdmin@7407!; retry old password", "New accepted; old rejected", () => { admin.ChangePassword("Welcome@7407", "TestAdmin@7407!"); Reject(() => new StoreService().Login("admin", "Welcome@7407")); var s = new StoreService(); s.Login("admin", "TestAdmin@7407!"); Assert(!s.Session.MustChange, "Password flag cleared"); return "New login accepted, old rejected, flag=False"; });
            Test("TC06", "UR02", "Add QA Serum, price 150000, category 1 / brand 1", "Row persisted with zero opening stock", () => { product = admin.SaveProduct(0, "QA Serum", 150000, "Integration test", 1, 1, ""); var r = admin.Products(product.ToString()).Rows[0]; Assert((decimal)r["Price"] == 150000 && (int)r["StockQuantity"] == 0, "Stored price / stock"); return "ProductID=" + product + "; Price=150000; Stock=0"; }, () => Screen("Products"));
            Test("TC07", "UR02 / SR03", "Empty name; then negative price; invalid FK category", "All invalid saves rejected", () => { Reject(() => admin.SaveProduct(0, "", 1, "", 1, 1, "")); Reject(() => admin.SaveProduct(0, "Invalid", -1, "", 1, 1, "")); Reject(() => admin.SaveProduct(0, "Invalid", 1, "", 9999, 1, "")); return "Name, price and foreign-key validation all rejected invalid input"; });
            Test("TC08", "UR02", "Change QA Serum selling price 150000 to 160000", "Updated row visible after query", () => { admin.SaveProduct(product, "QA Serum", 160000, "Edited", 1, 1, ""); Assert((decimal)admin.Products(product.ToString()).Rows[0]["Price"] == 160000, "Updated price"); return "Persisted price=160000 after reload"; }, () => Screen("Products"));
            Test("TC09", "UR02", "Search QA Serum and price 160000..160000; then absent name", "One exact boundary result; then zero", () => { Assert(admin.Products("QA Serum", 160000, 160000).Rows.Count == 1, "Price boundary"); Assert(admin.Products("DOES_NOT_EXIST_7407").Rows.Count == 0, "No matches"); return "Exact price search=1 row; absent name=0 rows"; }, () => { var f = Screen("Products"); f.EvidenceSearch("QA Serum"); return f; });
            Test("TC10", "UR02", "Delete an unused disposable product; delete sold product 1", "Unused deleted; sold record protected", () => { int p = admin.SaveProduct(0, "Disposable", 1, "", 1, 1, ""); admin.DeleteProduct(p); Assert(admin.Products(p.ToString()).Rows.Count == 0, "Deleted"); Reject(() => admin.DeleteProduct(1)); return "Unused row removed; product 1 FK rejection retained history"; });
            Test("TC11", "UR02", "Import valid PNG; invalid text renamed JPG; >5MB PNG", "Preview path saved; malformed/oversize rejected", () => { var source = Path.Combine(output, "sample-product.png"); using (var b = new Bitmap(240, 180)) using (var g = Graphics.FromImage(b)) { g.Clear(Color.MistyRose); g.FillRectangle(Brushes.White, 90, 40, 60, 100); g.DrawString("QA SERUM", new Font("Segoe UI", 13), Brushes.DarkSlateGray, 55, 145); b.Save(source, ImageFormat.Png); } var img = admin.ImportImage(source); admin.SaveProduct(product, "QA Serum", 160000, "Image validation", 1, 1, img); var bad = Path.Combine(output, "invalid.jpg"); File.WriteAllText(bad, "not an image"); Reject(() => admin.ImportImage(bad)); var large = Path.Combine(output, "oversize.png"); using (var fs = File.Create(large)) fs.SetLength(5 * 1024 * 1024 + 1); Reject(() => admin.ImportImage(large)); return "Valid PNG stored; invalid bytes and 5MB+1 rejected"; });
            Test("TC12", "UR03", "Create/edit/search customer 0909999999; invalid email and duplicate phone", "Valid changes persist; invalid/duplicate rejected", () => { customer = admin.SaveCustomer(0, "QA Customer", "qa@example.test", "0909999999", "Demo"); admin.SaveCustomer(customer, "QA Customer Edited", "qa@example.test", "0909999999", "Updated"); Assert(admin.Customers("0909999999").Rows.Count == 1, "Customer found"); Reject(() => admin.SaveCustomer(0, "Bad", "bad-email", "0909999998", "")); Reject(() => admin.SaveCustomer(0, "Duplicate", "", "0909999999", "")); return "CustomerID=" + customer + " edited; duplicate phone and invalid email rejected"; }, () => Screen("Customers"));
            Test("TC13", "UR04 / UR06", "Receive 8 QA Serum at unit cost 90000", "Stock=8; receipt detail=8 and cost=90000", () => { int receipt = admin.Receive(product, 8, 90000, "TC13 receipt"); var r = admin.Products(product.ToString()).Rows[0]; Assert((int)r["StockQuantity"] == 8 && (decimal)r["CostPrice"] == 90000, "Receipt balance"); Assert(Convert.ToInt32(Db.Scalar("SELECT Quantity FROM dbo.INVENTORY_RECEIPT_DETAIL WHERE ReceiptID=@r", Db.P("@r", receipt))) == 8, "Receipt detail"); return "ReceiptID=" + receipt + "; Qty=8; Stock=8; WeightedCost=90000"; }, () => Screen("Stock intake"));
            Test("TC14", "UR05 / SR03", "Sell 2 QA Serum at 160000 to QA customer", "Total=320000; stock=6; detail persisted", () => { order = admin.Sell(customer, new[] { new CartLine { ProductID = product, Quantity = 2, ExpectedPrice = 160000 } }); Assert(Stock(product) == 6, "Stock after sale"); Assert(Convert.ToDecimal(Db.Scalar("SELECT TotalAmount FROM dbo.[ORDER] WHERE OrderID=@o", Db.P("@o", order))) == 320000, "Order total"); return "OrderID=" + order + "; Completed; Total=320000; Stock=6"; }, () => Screen("Sales / invoices"));
            Test("TC15", "UR05 / SR03", "Request 7 units with stock 6", "Order rejected; stock and order count unchanged", () => { int count = Count("[ORDER]"); Reject(() => admin.Sell(customer, new[] { new CartLine { ProductID = product, Quantity = 7, ExpectedPrice = 160000 } })); Assert(Stock(product) == 6 && Count("[ORDER]") == count, "No partial changes"); return "Insufficient stock rejected; Stock=6; no new order"; });
            Test("TC16", "SR03", "Two-line cart: valid product 1, then QA Serum quantity 7", "Header, detail and first stock update rolled back", () => { int a = Stock(1), b = Count("[ORDER]"), d = Count("ORDER_DETAIL"); Reject(() => admin.Sell(customer, new[] { new CartLine { ProductID = 1, Quantity = 1, ExpectedPrice = 175000 }, new CartLine { ProductID = product, Quantity = 7, ExpectedPrice = 160000 } })); Assert(Stock(1) == a && Stock(product) == 6 && Count("[ORDER]") == b && Count("ORDER_DETAIL") == d, "Full rollback"); return "First stock, second stock, order count and detail count unchanged"; });
            Test("TC17", "UR03", "Load QA customer purchase history and invoice", "One line; total 320000; delete protected", () => { var h = admin.History(customer); Assert(h.Rows.Count == 1 && (decimal)h.Rows[0]["LineTotal"] == 320000, "History total"); Assert(admin.Invoice(order).Rows.Count == 1, "Invoice lines"); Reject(() => admin.DeleteCustomer(customer)); return "History and invoice=320000; used customer FK-protected"; }, () => MainForm.DataForm("TC17 | Customer purchase history", admin.History(customer)));
            Test("TC18", "UR07", "Admin adds, edits, searches and deletes unused account", "Employee CRUD persists; temporary flag true", () => { employee = admin.SaveEmployee(0, "QA Employee", "Assistant", "Sales", "qaemployee", "Welcome@7407", true); admin.SaveEmployee(employee, "QA Employee Edited", "Senior", "Warehouse", "qaemployee", "", true); var r = admin.Employees("qaemployee").Rows[0]; Assert((string)r["Role"] == "Warehouse" && (bool)r["MustChangePassword"], "Role and flag"); admin.DeleteEmployee(employee); Assert(admin.Employees("qaemployee").Rows.Count == 0, "Deleted employee"); return "Created, role updated, searched and unused account deleted"; }, () => Screen("Employees"));
            Test("TC19", "UR01 / UR07", "Inactive account attempts login; duplicate username; self-demotion", "All rejected", () => { int i = admin.SaveEmployee(0, "Inactive Demo", "Tester", "Sales", "inactiveqa", "Welcome@7407", false); Reject(() => new StoreService().Login("inactiveqa", "Welcome@7407")); Reject(() => admin.SaveEmployee(0, "Duplicate", "Tester", "Sales", "admin", "Welcome@7407", true)); Reject(() => admin.SaveEmployee(admin.Session.Id, "Admin", "Admin", "Sales", "admin", "", true)); return "Inactive login, duplicate username and self-demotion rejected"; });
            var sales = new StoreService();
            var warehouse = new StoreService();
            Test("TC20", "UR07 / SR02", "Sales logs in, changes initial password, attempts employees, reports and intake", "Catalogue/customer allowed; admin/warehouse functions denied", () => { sales.Login("sales", "Welcome@7407"); sales.ChangePassword("Welcome@7407", "TestSales@7407!"); Assert(sales.Products().Rows.Count > 0 && sales.Customers().Rows.Count > 0, "Sales allowed"); Reject(() => sales.Employees()); Reject(() => sales.Report("Revenue by day", now, now)); Reject(() => sales.Receive(1, 1, 1, "")); return "Sales catalogue/customer allowed; employees/reports/intake denied"; }, () => new MainForm(sales));
            Test("TC21", "UR07 / SR02", "Warehouse changes initial password, attempts customers, sales, staff and reports", "Stock allowed; sales, customer, admin functions denied", () => { warehouse.Login("warehouse", "Welcome@7407"); warehouse.ChangePassword("Welcome@7407", "TestWarehouse@7407!"); Assert(warehouse.ReceiptHistory().Rows.Count > 0, "Intake allowed"); Reject(() => warehouse.Customers()); Reject(() => warehouse.Sell(1, new[] { new CartLine { ProductID = 1, Quantity = 1, ExpectedPrice = 175000 } })); Reject(() => warehouse.Employees()); Reject(() => warehouse.Report("Revenue by day", now, now)); return "Warehouse inventory allowed; customer, sale, employees, reports denied"; }, () => { var f = new MainForm(warehouse); f.OpenSection("Stock intake"); return f; });
            Test("TC22", "SR02", "Login username admin' OR 1=1-- and search injection string", "No authentication bypass or SQL execution", () => { var s = new StoreService(); Reject(() => s.Login("admin' OR 1=1--", "anything")); Assert(admin.Products("' OR 1=1--").Rows.Count == 0, "Literal search"); return "Login rejected; parameterised product search returned 0 rows"; });
            Test("TC23", "UR06", "Day/month/year report and independent SUM of completed headers", "All totals reconcile", () => { decimal expected = Convert.ToDecimal(Db.Scalar("SELECT SUM(TotalAmount) FROM dbo.[ORDER] WHERE Status='Completed'")); foreach (var kind in new[] { "Revenue by day", "Revenue by month", "Revenue by year" }) Assert(Sum(admin.Report(kind, now.AddYears(-1), now), "Revenue") == expected, kind); return "Day, month and year each reconcile to " + expected.ToString("0.00") + " VND"; }, () => Screen("Reports"));
            Test("TC24", "UR06", "Product and employee gross profit versus independent line calculation", "All sums agree; QA line profit=140000", () => { decimal expected = Convert.ToDecimal(Db.Scalar("SELECT SUM(d.Quantity*(d.UnitPrice-d.UnitCostAtSale)) FROM dbo.ORDER_DETAIL d JOIN dbo.[ORDER] o ON d.OrderID=o.OrderID WHERE o.Status='Completed'")); foreach (var kind in new[] { "Profit by product", "Profit by employee" }) Assert(Sum(admin.Report(kind, now.AddYears(-1), now), "GrossProfit") == expected, kind); Assert(Convert.ToDecimal(Db.Scalar("SELECT Quantity*(UnitPrice-UnitCostAtSale) FROM dbo.ORDER_DETAIL WHERE OrderID=@o", Db.P("@o", order))) == 140000, "QA profit"); return "Both reports reconcile; QA=(160000-90000)*2=140000 VND"; }, () => { var f = Screen("Reports"); f.EvidenceReport("Profit by product"); return f; });
            Test("TC25", "UR06", "Imported quantities for QA Serum; out-of-range report; reversed dates", "8 received; empty outside range; reversed dates rejected", () => { var t = admin.Report("Stock received", now.AddYears(-1), now); Assert(Convert.ToInt32(t.Select("ProductID=" + product)[0]["ImportedUnits"]) == 8, "Imported quantity"); Assert(admin.Report("Revenue by day", now.AddDays(1), now.AddDays(2)).Rows.Count == 0, "No future sales"); Reject(() => admin.Report("Revenue by day", now.AddDays(1), now)); return "Receipt report QA=8; future revenue=0 rows; reversed dates rejected"; }, () => { var f = Screen("Reports"); f.EvidenceReport("Stock received"); return f; });
            Test("TC26", "SR03", "Sell exactly remaining stock 6", "Accepted; balance=0", () => { admin.Sell(customer, new[] { new CartLine { ProductID = product, Quantity = 6, ExpectedPrice = 160000 } }); Assert(Stock(product) == 0, "Zero boundary"); return "Exact stock accepted; final stock=0"; });
            Test("TC27", "SR03", "Stale cart price; empty cart; zero quantity; duplicate product", "All rejected without partial writes", () => { int count = Count("[ORDER]"), stock = Stock(1); Reject(() => admin.Sell(1, new[] { new CartLine { ProductID = 1, Quantity = 1, ExpectedPrice = 1 } })); Reject(() => admin.Sell(1, new CartLine[0])); Reject(() => admin.Sell(1, new[] { new CartLine { ProductID = 1, Quantity = 0, ExpectedPrice = 175000 } })); Reject(() => admin.Sell(1, new[] { new CartLine { ProductID = 1, Quantity = 1, ExpectedPrice = 175000 }, new CartLine { ProductID = 1, Quantity = 1, ExpectedPrice = 175000 } })); Assert(Count("[ORDER]") == count && Stock(1) == stock, "Unchanged after invalid carts"); return "Four invalid cart branches rejected; stock and header count unchanged"; });
            Test("TC28", "SR03", "Direct negative stock, negative price, zero receipt quantity and missing customer FK", "SQL CHECK and FK constraints reject all", () => { Reject(() => Db.Execute("UPDATE dbo.PRODUCT SET StockQuantity=-1 WHERE ProductID=1")); Reject(() => Db.Execute("UPDATE dbo.PRODUCT SET Price=-1 WHERE ProductID=1")); Reject(() => admin.Receive(1, 0, 1, "")); Reject(() => admin.Sell(999999, new[] { new CartLine { ProductID = 1, Quantity = 1, ExpectedPrice = 175000 } })); return "Database constraints and receipt service rejected invalid input"; });
            Test("TC29", "SR02", "PBKDF2 salt uniqueness, wrong password, weak password", "Different salts; wrong/weak passwords rejected", () => { var a = Passwords.Hash("StrongPass@7407"); var b = Passwords.Hash("StrongPass@7407"); Assert(a != b && Passwords.Verify("StrongPass@7407", a) && !Passwords.Verify("wrong", a), "PBKDF2 checks"); Reject(() => Passwords.Hash("123")); return "Salted hashes differ; verification true/false as expected; weak password rejected"; });
            Test("TC30", "SR03", "Two concurrent sales each request 4 with only 5 in stock", "Exactly one succeeds; final stock=1", () => { admin.Receive(product, 5, 90000, "Concurrency fixture"); int success = 0, reject = 0; Action action = () => { try { sales.Sell(customer, new[] { new CartLine { ProductID = product, Quantity = 4, ExpectedPrice = 160000 } }); System.Threading.Interlocked.Increment(ref success); } catch (ArgumentException) { System.Threading.Interlocked.Increment(ref reject); } }; Task.WaitAll(Task.Run(action), Task.Run(action)); Assert(success == 1 && reject == 1 && Stock(product) == 1, "Concurrent conditional update"); return "Success=1; rejected=1; final stock=1"; });
            Test("TC31", "SR02", "EXECUTE AS CourseworkSales; read catalogue, then EMPLOYEE", "Catalogue allowed; EMPLOYEE and reports denied by SQL role", () => { using (var c = Db.Open()) { try { using (var cmd = new System.Data.SqlClient.SqlCommand("EXECUTE AS USER='CourseworkSales'; SELECT COUNT(*) FROM dbo.v_ProductCatalogue;", c)) Assert(Convert.ToInt32(cmd.ExecuteScalar()) > 0, "SQL catalogue read"); using (var cmd = new System.Data.SqlClient.SqlCommand("SELECT * FROM dbo.EMPLOYEE", c)) Reject(() => cmd.ExecuteScalar()); using (var cmd = new System.Data.SqlClient.SqlCommand("SELECT * FROM dbo.v_SaleLines", c)) Reject(() => cmd.ExecuteScalar()); } finally { using (var revert = new System.Data.SqlClient.SqlCommand("REVERT", c)) revert.ExecuteNonQuery(); } } return "SQL role read catalogue allowed; employee and sales statistics permission denied"; });
            Test("TC32", "UR06 / SR04", "Export product gross profit report to UTF8 CSV", "File exists and preserves report rows", () => { var t = admin.Report("Profit by product", now.AddYears(-1), now); var f = StoreService.ExportCsv(t, Path.Combine(output, "profit-export.csv")); Assert(File.ReadAllLines(f).Length == t.Rows.Count + 1, "CSV row count"); return "CSV rows=" + t.Rows.Count + " plus header; exported to profit-export.csv"; });
            Test("TC33", "SR05", "Five parameterised product searches; stopwatch includes SQL round trip", "Record actual timings, row count and limits", () => { var times = new List<double>(); for (int i = 0; i < 5; i++) { var sw = Stopwatch.StartNew(); var t = admin.Products("Cocoon"); sw.Stop(); times.Add(sw.Elapsed.TotalMilliseconds); } File.WriteAllText(Path.Combine(output, "performance.txt"), "Dataset products=" + Count("PRODUCT") + "; orders=" + Count("[ORDER]") + "\r\nSearch milliseconds=" + string.Join(", ", times.Select(x => x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))) + "\r\nMedian=" + times.OrderBy(x => x).ElementAt(2).ToString("F3") + "; Max=" + times.Max().ToString("F3") + "\r\nLocal small-data measurement; not a multi-user load benchmark."); return File.ReadAllText(Path.Combine(output, "performance.txt")); });
            MainForm cartEvidence = null;
            Test("TC34", "UR02 / UR05", "Select product ID 4 and click Add to cart; product ID 1 contains 140ml in its name", "Cart shows ID 4, Coffee Body Scrub, quantity 1 and exact price 165000", () =>
            {
                Assert((decimal)admin.ProductById(4)["Price"] == 165000, "Exact product lookup");
                cartEvidence = Screen("Sales / invoices");
                var line = cartEvidence.EvidenceAddToCart(4, 1);
                Assert(line.ProductID == 4 && line.Quantity == 1 && line.ExpectedPrice == 165000, "Actual Add to cart event uses exact key");
                return "Actual button event: ProductID=4; Quantity=1; UnitPrice=165000; Total=165000 VND";
            }, () => cartEvidence);
            StoreService.ExportCsv(results, Path.Combine(output, "test-results.csv"));
            File.WriteAllText(Path.Combine(output, "test-summary.txt"), "Database=" + builder.InitialCatalog + "\r\nExecuted=" + (passed + failed) + "\r\nPASS=" + passed + "\r\nFAIL=" + failed + "\r\nTimestamp=" + DateTimeOffset.Now.ToString("o"));
            if (evidence)
                Capture(MainForm.DataForm("Executed integration tests | " + passed + " PASS / " + failed + " FAIL", results), "test-register.png");
            if (failed > 0)
                throw new Exception(failed + " integration tests failed. Read Evidence/test-results.csv.");
        }
        static MainForm Screen(string section)
        {
            var f = new MainForm(admin);
            f.OpenSection(section);
            return f;
        }
        static void Test(string id, string requirement, string input, string expected, Func<string> run, Func<Form> view = null)
        {
            string actual, status;
            try
            {
                actual = run();
                status = "PASS";
                passed++;
            }
            catch (Exception e) { actual = e.ToString(); status = "FAIL"; failed++; }
            string file = id + ".png";
            results.Rows.Add(id, requirement, input, expected, actual, status, evidence ? file : "");
            if (evidence)
            {
                Form f;
                try
                {
                    f = view == null ? MainForm.DataForm(id + " | " + status, SingleResult(id, input, expected, actual, status)) : view();
                    var m = f as MainForm;
                    if (m != null)
                        m.SetStatus(id + " " + status + " | " + actual.Replace("\r\n", " "));
                    Capture(f, file);
                }
                catch (Exception e) { File.AppendAllText(Path.Combine(output, "capture-errors.txt"), id + ": " + e + "\r\n"); }
            }
        }
        static DataTable SingleResult(string id, string input, string expected, string actual, string status)
        {
            var t = new DataTable();
            t.Columns.Add("Check");
            t.Columns.Add("Observed result");
            t.Rows.Add("Case", id);
            t.Rows.Add("Procedure", input);
            t.Rows.Add("Expected", expected);
            t.Rows.Add("Actual", actual);
            t.Rows.Add("Result", status);
            return t;
        }
        static void Capture(Form f, string file)
        {
            using (f)
            {
                f.Show();
                Application.DoEvents();
                f.Refresh();
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                    b.Save(Path.Combine(output, file), ImageFormat.Png);
                }
                f.Close();
            }
        }
        static int Stock(int id) => Convert.ToInt32(Db.Scalar("SELECT StockQuantity FROM dbo.PRODUCT WHERE ProductID=@i", Db.P("@i", id)));
        static int Count(string table) => Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM dbo." + table));
        static decimal Sum(DataTable t, string column) => t.Rows.Cast<DataRow>().Sum(r => Convert.ToDecimal(r[column]));
        static void Assert(bool value, string message)
        {
            if (!value)
                throw new Exception("Assertion failed: " + message);
        }
        static void Reject(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException) { return; }
            catch (UnauthorizedAccessException) { return; }
            catch (System.Data.SqlClient.SqlException) { return; }
            catch (OutOfMemoryException) { return; }
            throw new Exception("Expected rejection did not occur.");
        }
    }
}
