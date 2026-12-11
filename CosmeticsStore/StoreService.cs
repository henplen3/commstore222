
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CosmeticsStore
{
    public sealed class Staff
    {
        public int Id; public string Name, Role; public bool MustChange;
    }
    public sealed class CartLine
    {
        public int ProductID, Quantity; public decimal ExpectedPrice;
    }
    public static class Db
    {
        public static string ConnectionString = ConfigurationManager.ConnectionStrings["CosmeticsStore"].ConnectionString;
        public static SqlConnection Open()
        {
            var c = new SqlConnection(ConnectionString);
            c.Open();
            return c;
        }
        public static SqlParameter P(string name, object value)
        {
            if (value is string)
                return new SqlParameter(name, SqlDbType.NVarChar, Math.Max(1, ((string)value).Length)) { Value = value };
            if (value is decimal)
                return new SqlParameter(name, SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = value };
            return new SqlParameter(name, value ?? DBNull.Value);
        }
        public static DataTable Query(string sql, params SqlParameter[] p)
        {
            using (var c = Open())
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.AddRange(p);
                var t = new DataTable();
                using (var a = new SqlDataAdapter(cmd))
                    a.Fill(t);
                return t;
            }
        }
        public static int Execute(string sql, params SqlParameter[] p)
        {
            using (var c = Open())
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.AddRange(p);
                return cmd.ExecuteNonQuery();
            }
        }
        public static object Scalar(string sql, params SqlParameter[] p)
        {
            using (var c = Open())
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.AddRange(p);
                return cmd.ExecuteScalar();
            }
        }
    }
    public static class Passwords
    {
        public static void Policy(string value)
        {
            if (value == null || value.Length < 10 || value.Length > 100 || !value.Any(char.IsUpper) || !value.Any(char.IsLower) || !value.Any(char.IsDigit) || value.All(char.IsLetterOrDigit))
                throw new ArgumentException("Password: 10-100 characters, upper/lowercase, digit and symbol required.");
        }
        public static string Hash(string value)
        {
            Policy(value);
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(salt);
            using (var k = new Rfc2898DeriveBytes(value, salt, 150000, HashAlgorithmName.SHA256))
                return "PBKDF2$150000$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(k.GetBytes(32));
        }
        public static bool Verify(string value, string hash)
        {
            try
            {
                var p = hash.Split('$');
                if (p.Length != 4 || p[0] != "PBKDF2" || p[1] != "150000")
                    return false;
                using (var k = new Rfc2898DeriveBytes(value, Convert.FromBase64String(p[2]), 150000, HashAlgorithmName.SHA256))
                {
                    var a = k.GetBytes(32);
                    var b = Convert.FromBase64String(p[3]);
                    int diff = a.Length ^ b.Length;
                    for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
                        diff |= a[i] ^ b[i];
                    return diff == 0;
                }
            }
            catch { return false; }
        }
    }
    public sealed class StoreService
    {
        public Staff Session
        {
            get; private set;
        }
        public DataRow ProductById(int id)
        {
            Guard();
            var rows = Db.Query("SELECT * FROM dbo.v_ProductCatalogue WHERE ProductID=@id", Db.P("@id", id));
            if (rows.Rows.Count != 1)
                throw new ArgumentException("Product no longer exists. Refresh the catalogue.");
            return rows.Rows[0];
        }
        public void Login(string username, string password)
        {
            Session = null;
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
                throw new ArgumentException("Enter username and password.");
            var t = Db.Query("SELECT EmployeeID,FullName,Role,PasswordHash,MustChangePassword FROM dbo.EMPLOYEE WHERE Username=@u AND IsActive=1", Db.P("@u", username.Trim()));
            if (t.Rows.Count != 1 || !Passwords.Verify(password, Convert.ToString(t.Rows[0]["PasswordHash"])))
                throw new UnauthorizedAccessException("Invalid username, password or inactive account.");
            var r = t.Rows[0];
            Session = new Staff { Id = (int)r["EmployeeID"], Name = (string)r["FullName"], Role = (string)r["Role"], MustChange = (bool)r["MustChangePassword"] };
            Audit("Login", "Staff signed in");
        }
        public void Logout()
        {
            Session = null;
        }
        void Guard(params string[] roles)
        {
            if (Session == null)
                throw new UnauthorizedAccessException("Sign in first.");
            var t = Db.Query("SELECT Role,MustChangePassword FROM dbo.EMPLOYEE WHERE EmployeeID=@i AND IsActive=1", Db.P("@i", Session.Id));
            if (t.Rows.Count != 1)
            {
                Session = null;
                throw new UnauthorizedAccessException("Account is inactive.");
            }
            Session.Role = (string)t.Rows[0][0];
            Session.MustChange = (bool)t.Rows[0][1];
            if (Session.MustChange)
                throw new UnauthorizedAccessException("Change the temporary password before continuing.");
            if (roles.Length > 0 && !roles.Contains(Session.Role))
                throw new UnauthorizedAccessException("Access denied for " + Session.Role + ".");
        }
        public void ChangePassword(string old, string value)
        {
            if (Session == null)
                throw new UnauthorizedAccessException("Sign in first.");
            var hash = Convert.ToString(Db.Scalar("SELECT PasswordHash FROM dbo.EMPLOYEE WHERE EmployeeID=@i AND IsActive=1", Db.P("@i", Session.Id)));
            if (!Passwords.Verify(old, hash))
                throw new ArgumentException("Current password is incorrect.");
            if (Passwords.Verify(value, hash))
                throw new ArgumentException("Choose a different password.");
            var next = Passwords.Hash(value);
            Db.Execute("UPDATE dbo.EMPLOYEE SET PasswordHash=@h,MustChangePassword=0 WHERE EmployeeID=@i", Db.P("@h", next), Db.P("@i", Session.Id));
            Session.MustChange = false;
            Audit("Password change", "Password changed; no credential recorded");
        }
        void Audit(string action, string details)
        {
            Db.Execute("INSERT dbo.AUDIT_LOG(EmployeeID,Action,Details) VALUES(@e,@a,@d)", Db.P("@e", Session == null ? (object)DBNull.Value : Session.Id), Db.P("@a", action), Db.P("@d", details));
        }
        public DataTable Products(string search = "", decimal min = 0, decimal max = 999999999)
        {
            Guard();
            return Db.Query("SELECT * FROM dbo.v_ProductCatalogue WHERE (@s='' OR ProductName LIKE '%'+@s+'%' OR CONVERT(varchar(12),ProductID)=@s) AND Price BETWEEN @min AND @max ORDER BY ProductID", Db.P("@s", search), Db.P("@min", min), Db.P("@max", max));
        }
        public DataTable Lookup(string name)
        {
            Guard();
            if (name != "CATEGORY" && name != "BRAND")
                throw new ArgumentException("Invalid lookup.");
            return Db.Query("SELECT * FROM dbo." + name);
        }
        public int SaveProduct(int id, string name, decimal price, string description, int category, int brand, string image)
        {
            Guard("Admin", "Sales");
            Required(name, 200, "Product name");
            Money(price);
            if ((description ?? "").Length > 500)
                throw new ArgumentException("Description: maximum 500 characters.");
            if (!string.IsNullOrEmpty(image) && (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, image)) || Path.IsPathRooted(image) || image.Contains("..")))
                throw new ArgumentException("Select a valid local image.");
            if (id == 0)
            {
                id = Convert.ToInt32(Db.Scalar("INSERT dbo.PRODUCT(ProductName,Price,CostPrice,Description,CategoryID,BrandID,ProductImage) OUTPUT INSERTED.ProductID VALUES(@n,@p,0,@d,@c,@b,@im)", Db.P("@n", name.Trim()), Db.P("@p", price), Db.P("@d", description ?? ""), Db.P("@c", category), Db.P("@b", brand), Db.P("@im", image ?? "")));
            }
            else if (Db.Execute("UPDATE dbo.PRODUCT SET ProductName=@n,Price=@p,Description=@d,CategoryID=@c,BrandID=@b,ProductImage=@im WHERE ProductID=@i", Db.P("@n", name.Trim()), Db.P("@p", price), Db.P("@d", description ?? ""), Db.P("@c", category), Db.P("@b", brand), Db.P("@im", image ?? ""), Db.P("@i", id)) != 1)
                throw new ArgumentException("Product no longer exists.");
            Audit("Save product", "ProductID=" + id);
            return id;
        }
        public void DeleteProduct(int id)
        {
            Guard("Admin", "Sales");
            if (Db.Execute("DELETE dbo.PRODUCT WHERE ProductID=@i", Db.P("@i", id)) != 1)
                throw new ArgumentException("Select an existing product.");
            Audit("Delete product", "ProductID=" + id);
        }
        public string ImportImage(string file)
        {
            Guard("Admin", "Sales");
            if (!File.Exists(file) || new FileInfo(file).Length > 5 * 1024 * 1024)
                throw new ArgumentException("Image must exist and be at most 5 MB.");
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!new[] { ".png", ".jpg", ".jpeg" }.Contains(ext))
                throw new ArgumentException("Use a PNG or JPEG image.");
            using (var pic = System.Drawing.Image.FromFile(file))
            {
                if (pic.Width > 10000 || pic.Height > 10000)
                    throw new ArgumentException("Image dimensions are too large.");
            }
            var relative = "ProductImages/" + Guid.NewGuid().ToString("N") + ext;
            Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProductImages"));
            File.Copy(file, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relative));
            return relative;
        }
        public DataTable Customers(string search = "")
        {
            Guard("Admin", "Sales");
            return Db.Query("SELECT * FROM dbo.CUSTOMER WHERE FullName LIKE '%'+@s+'%' OR PhoneNumber LIKE '%'+@s+'%' OR CONVERT(varchar,CustomerID)=@s ORDER BY CustomerID", Db.P("@s", search));
        }
        public int SaveCustomer(int id, string name, string email, string phone, string address)
        {
            Guard("Admin", "Sales");
            Required(name, 150, "Customer name");
            if (!Regex.IsMatch(phone ?? "", @"^0[0-9]{9}$"))
                throw new ArgumentException("Phone must contain 10 digits and start with 0.");
            if (!string.IsNullOrWhiteSpace(email) && (!Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") || email.Length > 150))
                throw new ArgumentException("Invalid email address.");
            if ((address ?? "").Length > 300)
                throw new ArgumentException("Address: maximum 300 characters.");
            var p = new[] { Db.P("@n", name.Trim()), Db.P("@e", email ?? ""), Db.P("@p", phone), Db.P("@a", address ?? "") };
            if (id == 0)
                id = Convert.ToInt32(Db.Scalar("INSERT dbo.CUSTOMER(FullName,Email,PhoneNumber,Address) OUTPUT INSERTED.CustomerID VALUES(@n,@e,@p,@a)", p));
            else
                Db.Execute("UPDATE dbo.CUSTOMER SET FullName=@n,Email=@e,PhoneNumber=@p,Address=@a WHERE CustomerID=" + id, p);
            Audit("Save customer", "CustomerID=" + id);
            return id;
        }
        public void DeleteCustomer(int id)
        {
            Guard("Admin", "Sales");
            Db.Execute("DELETE dbo.CUSTOMER WHERE CustomerID=@i", Db.P("@i", id));
            Audit("Delete customer", "CustomerID=" + id);
        }
        public DataTable History(int customer)
        {
            Guard("Admin", "Sales");
            return Db.Query("SELECT o.OrderID,o.OrderDate,o.Status,p.ProductName,d.Quantity,d.UnitPrice,d.Quantity*d.UnitPrice LineTotal FROM dbo.[ORDER] o JOIN dbo.ORDER_DETAIL d ON o.OrderID=d.OrderID JOIN dbo.PRODUCT p ON p.ProductID=d.ProductID WHERE o.CustomerID=@c ORDER BY o.OrderID DESC", Db.P("@c", customer));
        }
        public DataTable Employees(string search = "")
        {
            Guard("Admin");
            return Db.Query("SELECT EmployeeID,FullName,Position,Role,Username,MustChangePassword,IsActive,CreatedAt FROM dbo.EMPLOYEE WHERE FullName LIKE '%'+@s+'%' OR Username LIKE '%'+@s+'%' OR CONVERT(varchar,EmployeeID)=@s ORDER BY EmployeeID", Db.P("@s", search));
        }
        public int SaveEmployee(int id, string name, string position, string role, string username, string temporary, bool active)
        {
            Guard("Admin");
            Required(name, 150, "Employee name");
            Required(position, 100, "Position");
            if (!new[] { "Admin", "Sales", "Warehouse" }.Contains(role))
                throw new ArgumentException("Select a valid role.");
            if (!Regex.IsMatch(username ?? "", @"^[A-Za-z0-9_.]{3,60}$"))
                throw new ArgumentException("Username: 3-60 letters, digits, dot or underscore.");
            if (id == Session.Id && (!active || role != "Admin"))
                throw new ArgumentException("You cannot disable or demote your own admin account.");
            if (id == 0)
            {
                id = Convert.ToInt32(Db.Scalar("INSERT dbo.EMPLOYEE(FullName,Position,Role,Username,PasswordHash,IsActive) OUTPUT INSERTED.EmployeeID VALUES(@n,@p,@r,@u,@h,@a)", Db.P("@n", name.Trim()), Db.P("@p", position), Db.P("@r", role), Db.P("@u", username), Db.P("@h", Passwords.Hash(temporary)), Db.P("@a", active)));
            }
            else
            {
                Db.Execute("UPDATE dbo.EMPLOYEE SET FullName=@n,Position=@p,Role=@r,Username=@u,IsActive=@a WHERE EmployeeID=@i", Db.P("@n", name.Trim()), Db.P("@p", position), Db.P("@r", role), Db.P("@u", username), Db.P("@a", active), Db.P("@i", id));
                if (!string.IsNullOrEmpty(temporary))
                {
                    var h = Passwords.Hash(temporary);
                    Db.Execute("UPDATE dbo.EMPLOYEE SET PasswordHash=@h,MustChangePassword=1 WHERE EmployeeID=@i", Db.P("@h", h), Db.P("@i", id));
                }
            }
            Audit("Save employee", "EmployeeID=" + id + " Role=" + role);
            return id;
        }
        public void DeleteEmployee(int id)
        {
            Guard("Admin");
            if (id == Session.Id)
                throw new ArgumentException("You cannot delete your own account.");
            Db.Execute("DELETE dbo.EMPLOYEE WHERE EmployeeID=@i", Db.P("@i", id));
            Audit("Delete employee", "EmployeeID=" + id);
        }
        public int Receive(int product, int qty, decimal cost, string note)
        {
            Guard("Admin", "Warehouse");
            if (qty <= 0 || qty > 1000000)
                throw new ArgumentException("Receipt quantity: 1-1,000,000.");
            Money(cost);
            if ((note ?? "").Length > 300)
                throw new ArgumentException("Note too long.");
            using (var c = Db.Open())
            using (var tx = c.BeginTransaction())
            {
                try
                {
                    int id = Convert.ToInt32(Scalar(c, tx, "INSERT dbo.INVENTORY_RECEIPT(EmployeeID,Note) OUTPUT INSERTED.ReceiptID VALUES(@e,@n)", Db.P("@e", Session.Id), Db.P("@n", note ?? "")));
                    int count = Exec(c, tx, "UPDATE dbo.PRODUCT WITH(UPDLOCK) SET CostPrice=CAST((CostPrice*StockQuantity+@c*@q)/NULLIF(StockQuantity+@q,0) AS decimal(18,2)),StockQuantity=StockQuantity+@q WHERE ProductID=@p", Db.P("@c", cost), Db.P("@q", qty), Db.P("@p", product));
                    if (count != 1)
                        throw new ArgumentException("Product not found.");
                    Exec(c, tx, "INSERT dbo.INVENTORY_RECEIPT_DETAIL VALUES(@r,@p,@q,@c)", Db.P("@r", id), Db.P("@p", product), Db.P("@q", qty), Db.P("@c", cost));
                    Exec(c, tx, "INSERT dbo.AUDIT_LOG(EmployeeID,Action,Details) VALUES(@e,'Receipt',@d)", Db.P("@e", Session.Id), Db.P("@d", "ReceiptID=" + id));
                    tx.Commit();
                    return id;
                }
                catch { tx.Rollback(); throw; }
            }
        }
        public int Sell(int customer, IList<CartLine> cart)
        {
            Guard("Admin", "Sales");
            if (cart == null || cart.Count == 0 || cart.Any(x => x.Quantity <= 0 || x.Quantity > 1000000) || cart.GroupBy(x => x.ProductID).Any(g => g.Count() > 1))
                throw new ArgumentException("Cart requires unique products and positive quantities.");
            using (var c = Db.Open())
            using (var tx = c.BeginTransaction())
            {
                try
                {
                    int order = Convert.ToInt32(Scalar(c, tx, "INSERT dbo.[ORDER](CustomerID,EmployeeID,TotalAmount,Status) OUTPUT INSERTED.OrderID VALUES(@c,@e,0,'Completed')", Db.P("@c", customer), Db.P("@e", Session.Id)));
                    decimal total = 0;
                    foreach (var line in cart.OrderBy(x => x.ProductID))
                    {
                        decimal price, cost;
                        using (var cmd = new SqlCommand("UPDATE dbo.PRODUCT WITH(UPDLOCK) SET StockQuantity=StockQuantity-@q OUTPUT DELETED.Price,DELETED.CostPrice WHERE ProductID=@p AND StockQuantity>=@q", c, tx))
                        {
                            cmd.Parameters.AddRange(new[] { Db.P("@q", line.Quantity), Db.P("@p", line.ProductID) });
                            using (var r = cmd.ExecuteReader())
                            {
                                if (!r.Read())
                                    throw new ArgumentException("Insufficient stock. Entire order rolled back.");
                                price = r.GetDecimal(0);
                                cost = r.GetDecimal(1);
                            }
                        }
                        if (price != line.ExpectedPrice)
                            throw new ArgumentException("Product price changed. Refresh the cart.");
                        Exec(c, tx, "INSERT dbo.ORDER_DETAIL VALUES(@o,@p,@q,@v,@c)", Db.P("@o", order), Db.P("@p", line.ProductID), Db.P("@q", line.Quantity), Db.P("@v", price), Db.P("@c", cost));
                        total += price * line.Quantity;
                    }
                    Exec(c, tx, "UPDATE dbo.[ORDER] SET TotalAmount=@t WHERE OrderID=@o", Db.P("@t", total), Db.P("@o", order));
                    Exec(c, tx, "INSERT dbo.AUDIT_LOG(EmployeeID,Action,Details) VALUES(@e,'Sale completed',@d)", Db.P("@e", Session.Id), Db.P("@d", "OrderID=" + order));
                    tx.Commit();
                    return order;
                }
                catch { tx.Rollback(); throw; }
            }
        }
        public DataTable Orders()
        {
            Guard("Admin", "Sales");
            return Db.Query("SELECT o.OrderID,c.FullName Customer,e.FullName Employee,o.OrderDate,o.TotalAmount,o.Status FROM dbo.[ORDER] o JOIN dbo.CUSTOMER c ON o.CustomerID=c.CustomerID JOIN dbo.EMPLOYEE e ON o.EmployeeID=e.EmployeeID ORDER BY o.OrderID DESC");
        }
        public DataTable Invoice(int order)
        {
            Guard("Admin", "Sales");
            return Db.Query("SELECT o.OrderID,o.OrderDate,c.FullName Customer,c.PhoneNumber,e.FullName Employee,p.ProductName,d.Quantity,d.UnitPrice,d.Quantity*d.UnitPrice LineTotal,o.TotalAmount,o.Status FROM dbo.[ORDER] o JOIN dbo.CUSTOMER c ON o.CustomerID=c.CustomerID JOIN dbo.EMPLOYEE e ON o.EmployeeID=e.EmployeeID JOIN dbo.ORDER_DETAIL d ON o.OrderID=d.OrderID JOIN dbo.PRODUCT p ON p.ProductID=d.ProductID WHERE o.OrderID=@o", Db.P("@o", order));
        }
        public DataTable Report(string kind, DateTime from, DateTime to)
        {
            Guard("Admin");
            if (from.Date > to.Date || to.Year >= 9999)
                throw new ArgumentException("Invalid date range.");
            var p = new[] { Db.P("@f", from.Date), Db.P("@t", to.Date.AddDays(1)) };
            string sql;
            switch (kind)
            {
                case "Revenue by day":
                case "Revenue by month":
                case "Revenue by year":
                    var expression = kind.EndsWith("day") ? "CONVERT(char(10),OrderDate,23)" : kind.EndsWith("month") ? "CONVERT(char(7),OrderDate,23)" : "CONVERT(char(4),OrderDate,23)";
                    sql = "SELECT " + expression + " Period,COUNT(*) Orders,SUM(TotalAmount) Revenue FROM dbo.[ORDER] WHERE Status='Completed' AND OrderDate>=@f AND OrderDate<@t GROUP BY " + expression + " ORDER BY Period";
                    break;
                case "Profit by product":
                    sql = "SELECT ProductID,ProductName,SUM(Quantity) Units,SUM(Revenue) Revenue,SUM(GrossProfit) GrossProfit FROM dbo.v_SaleLines WHERE Status='Completed' AND OrderDate>=@f AND OrderDate<@t GROUP BY ProductID,ProductName ORDER BY GrossProfit DESC";
                    break;
                case "Profit by employee":
                    sql = "SELECT EmployeeID,Employee,SUM(Quantity) Units,SUM(Revenue) Revenue,SUM(GrossProfit) GrossProfit FROM dbo.v_SaleLines WHERE Status='Completed' AND OrderDate>=@f AND OrderDate<@t GROUP BY EmployeeID,Employee ORDER BY GrossProfit DESC";
                    break;
                case "Stock received":
                    sql = "SELECT p.ProductID,p.ProductName,SUM(d.Quantity) ImportedUnits,SUM(d.Quantity*d.UnitCost) PurchaseCost FROM dbo.INVENTORY_RECEIPT r JOIN dbo.INVENTORY_RECEIPT_DETAIL d ON r.ReceiptID=d.ReceiptID JOIN dbo.PRODUCT p ON p.ProductID=d.ProductID WHERE r.ReceiptDate>=@f AND r.ReceiptDate<@t GROUP BY p.ProductID,p.ProductName ORDER BY p.ProductID";
                    break;
                default:
                    throw new ArgumentException("Unknown report.");
            }
            return Db.Query(sql, p);
        }
        public DataTable ReceiptHistory()
        {
            Guard("Admin", "Warehouse");
            return Db.Query("SELECT r.ReceiptID,r.ReceiptDate,p.ProductID,p.ProductName,d.Quantity,d.UnitCost,e.FullName Employee,r.Note FROM dbo.INVENTORY_RECEIPT r JOIN dbo.INVENTORY_RECEIPT_DETAIL d ON r.ReceiptID=d.ReceiptID JOIN dbo.PRODUCT p ON p.ProductID=d.ProductID JOIN dbo.EMPLOYEE e ON r.EmployeeID=e.EmployeeID ORDER BY r.ReceiptID DESC");
        }
        public DataTable AuditTrail()
        {
            Guard("Admin");
            return Db.Query("SELECT TOP(200) a.AuditID,a.CreatedAt,e.FullName,a.Action,a.Details FROM dbo.AUDIT_LOG a LEFT JOIN dbo.EMPLOYEE e ON a.EmployeeID=e.EmployeeID ORDER BY AuditID DESC");
        }
        public static string ExportCsv(DataTable t, string file)
        {
            var s = new StringBuilder();
            Func<string, string> quote = v => "\"" + (v ?? "").Replace("\"", "\"\"") + "\"";
            s.AppendLine(string.Join(",", t.Columns.Cast<DataColumn>().Select(x => quote(x.ColumnName))));
            foreach (DataRow r in t.Rows)
                s.AppendLine(string.Join(",", r.ItemArray.Select(x => { var v = Convert.ToString(x, CultureInfo.InvariantCulture); if (v.Length > 0 && "=+-@".Contains(v[0])) v = "'" + v; return quote(v); })));
            File.WriteAllText(file, s.ToString(), new UTF8Encoding(true));
            return file;
        }
        static void Required(string v, int len, string label)
        {
            if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > len)
                throw new ArgumentException(label + ": 1-" + len + " characters required.");
        }
        static void Money(decimal v)
        {
            if (v < 0 || v > 999999999)
                throw new ArgumentException("Amount must be between 0 and 999,999,999 VND.");
        }
        static int Exec(SqlConnection c, SqlTransaction t, string sql, params SqlParameter[] p)
        {
            using (var cmd = new SqlCommand(sql, c, t))
            {
                cmd.Parameters.AddRange(p);
                return cmd.ExecuteNonQuery();
            }
        }
        static object Scalar(SqlConnection c, SqlTransaction t, string sql, params SqlParameter[] p)
        {
            using (var cmd = new SqlCommand(sql, c, t))
            {
                cmd.Parameters.AddRange(p);
                return cmd.ExecuteScalar();
            }
        }
    }
}
