using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace CosmeticsStore
{
    public static class Theme
    {
        public static Color Dark = Color.FromArgb(66, 37, 55), Accent = Color.FromArgb(154, 68, 106), Light = Color.FromArgb(248, 242, 245), Danger = Color.FromArgb(167, 33, 58);
        public static Button Button(string text, Action action)
        {
            var b = new Button { Text = text, AutoSize = false, Width = 140, Height = 36, BackColor = Accent, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new Padding(5) };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (o, e) => action();
            return b;
        }
    }
    public sealed class MainForm : Form
    {
        readonly StoreService service; readonly Panel workspace = new Panel(); readonly Label status = new Label(); readonly Label title = new Label();
        internal DataGridView Grid; DataTable current; TextBox search; Dictionary<string, Control> fields = new Dictionary<string, Control>(); int selected; string section; PictureBox preview; List<CartLine> cart = new List<CartLine>(); DataGridView cartGrid; Label cartTotal;
        public MainForm(StoreService s)
        {
            service = s;
            Text = "COCO Cosmetics | Sales and Inventory | " + s.Session.Role;
            ClientSize = new Size(1240, 790);
            MinimumSize = new Size(1256, 829);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Light;
            Font = new Font("Segoe UI", 10);
            var nav = new Panel { Dock = DockStyle.Left, Width = 200, BackColor = Theme.Dark };
            Controls.Add(nav);
            nav.Controls.Add(new Label { Text = "COCO\nCOSMETICS", Font = new Font("Segoe UI", 19, FontStyle.Bold), ForeColor = Color.White, Location = new Point(22, 28), Size = new Size(175, 100) });
            var entries = new List<string> { "Products" };
            if (s.Session.Role != "Warehouse")
                entries.AddRange(new[] { "Customers", "Sales / invoices" });
            if (s.Session.Role != "Sales")
                entries.Add("Stock intake");
            if (s.Session.Role == "Admin")
                entries.AddRange(new[] { "Employees", "Reports", "Audit log" });
            int y = 155;
            foreach (var entry in entries)
            {
                var n = entry;
                var b = Theme.Button(n, () => OpenSection(n));
                b.SetBounds(14, y, 172, 43);
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.BackColor = Theme.Dark;
                nav.Controls.Add(b);
                y += 49;
            }
            var pw = Theme.Button("Change password", () => { using (var f = new PasswordForm(service, false)) f.ShowDialog(this); });
            pw.SetBounds(14, 650, 172, 38);
            pw.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            nav.Controls.Add(pw);
            var logout = Theme.Button("Sign out", () => Close());
            logout.SetBounds(14, 700, 172, 38);
            logout.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            nav.Controls.Add(logout);
            var header = new Panel { Dock = DockStyle.Top, Height = 94, BackColor = Color.White };
            Controls.Add(header);
            header.BringToFront();
            title.SetBounds(24, 19, 600, 35);
            title.Font = new Font("Segoe UI", 21, FontStyle.Bold);
            header.Controls.Add(title);
            header.Controls.Add(new Label { Text = s.Session.Name + "  /  " + s.Session.Role + "     •     SQL Server Express", Location = new Point(26, 61), AutoSize = true, ForeColor = Color.DimGray });
            status.Dock = DockStyle.Bottom;
            status.Height = 36;
            status.Padding = new Padding(16, 8, 0, 0);
            status.BackColor = Color.White;
            status.Text = "Ready  |  All amounts in VND  |  Local demonstration data";
            Controls.Add(status);
            workspace.SetBounds(216, 108, 1005, 630);
            workspace.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            Controls.Add(workspace);
            workspace.BringToFront();
            OpenSection("Products");
        }
        void Safe(Action a)
        {
            try
            {
                a();
            }
            catch (Exception ex) { SetStatus(Friendly(ex), true); }
        }
        static string Friendly(Exception e)
        {
            var sql = e as System.Data.SqlClient.SqlException;
            if (sql != null)
            {
                if (sql.Number == 547)
                    return "Cannot delete or save: a required relationship or stock rule would be violated.";
                if (sql.Number == 2601 || sql.Number == 2627)
                    return "This username, phone number or record already exists.";
                return "Database operation failed (" + sql.Number + "). Check the selected record and connection.";
            }
            return e.Message;
        }
        internal void SetStatus(string text, bool error = false)
        {
            status.Text = text;
            status.ForeColor = error ? Theme.Danger : Theme.Dark;
        }
        internal void OpenSection(string name)
        {
            Safe(() => { section = name; workspace.Controls.Clear(); fields.Clear(); selected = 0; title.Text = name; Grid = null; preview = null; search = null; switch (name) { case "Products": Catalogue(); break; case "Customers": People(false); break; case "Employees": People(true); break; case "Stock intake": Intake(); break; case "Sales / invoices": Sales(); break; case "Reports": Reports(); break; case "Audit log": MakeGrid(8, 65, service.AuditTrail()); break; } SetStatus("Ready  |  " + name); });
        }
        TextBox TextField(string label, int x, int y, int width = 220)
        {
            var t = new TextBox { Width = width, Location = new Point(x, y + 25) };
            workspace.Controls.Add(new Label { Text = label, Location = new Point(x, y), AutoSize = true });
            workspace.Controls.Add(t);
            fields[label] = t;
            return t;
        }
        NumericUpDown Number(string label, int x, int y, int width = 145, bool money = true)
        {
            var n = new NumericUpDown { Width = width, Location = new Point(x, y + 25), Maximum = money ? 999999999 : 1000000, DecimalPlaces = money ? 2 : 0, ThousandsSeparator = true };
            workspace.Controls.Add(new Label { Text = label, Location = new Point(x, y), AutoSize = true });
            workspace.Controls.Add(n);
            fields[label] = n;
            return n;
        }
        ComboBox Combo(string label, int x, int y, int width, DataTable data, string display, string value)
        {
            var c = new ComboBox { Location = new Point(x, y + 25), Width = width, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = data, DisplayMember = display, ValueMember = value };
            workspace.Controls.Add(new Label { Text = label, Location = new Point(x, y), AutoSize = true });
            workspace.Controls.Add(c);
            fields[label] = c;
            return c;
        }
        Button ActionButton(string label, int x, int y, Action action, int w = 130)
        {
            var b = Theme.Button(label, () => Safe(action));
            b.SetBounds(x, y, w, 36);
            workspace.Controls.Add(b);
            return b;
        }
        void MakeGrid(int x, int y, DataTable data, int height = -1)
        {
            current = data;
            Grid = new DataGridView { Location = new Point(x, y), Size = new Size(workspace.Width - x - 8, height < 0 ? workspace.Height - y - 5 : height), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | (height < 0 ? AnchorStyles.Bottom : AnchorStyles.None), ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, DataSource = data, EnableHeadersVisualStyles = false };
            Grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Dark;
            Grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            Grid.ColumnHeadersHeight = 36;
            Grid.RowTemplate.Height = 30;
            Grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.Light;
            workspace.Controls.Add(Grid);
        }
        string T(string name) => fields[name].Text; int V(string name) => Convert.ToInt32(((ComboBox)fields[name]).SelectedValue); decimal N(string name) => ((NumericUpDown)fields[name]).Value;
        void Catalogue()
        {
            search = TextField("Search name or product ID", 8, 0, 240);
            var low = Number("Min price", 264, 0);
            var high = Number("Max price", 424, 0);
            high.Value = 999999999;
            ActionButton("Search", 592, 23, () => Reload());
            ActionButton("Refresh", 732, 23, () => { search.Clear(); low.Value = 0; high.Value = 999999999; Reload(); });
            TextField("Product name", 8, 76, 300);
            Number("Selling price", 328, 76);
            Combo("Category", 492, 76, 200, service.Lookup("CATEGORY"), "CategoryName", "CategoryID");
            Combo("Brand", 710, 76, 230, service.Lookup("BRAND"), "BrandName", "BrandID");
            TextField("Description", 8, 145, 465);
            var image = TextField("Image path", 492, 145, 300);
            image.ReadOnly = true;
            preview = new PictureBox { Location = new Point(816, 151), Size = new Size(128, 94), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            workspace.Controls.Add(preview);
            bool edit = service.Session.Role != "Warehouse";
            ActionButton("New", 8, 218, () => { selected = 0; fields["Product name"].Text = ""; fields["Description"].Text = ""; fields["Image path"].Text = ""; ((NumericUpDown)fields["Selling price"]).Value = 0; ShowImage(""); });
            ActionButton("Save", 145, 218, () => { selected = service.SaveProduct(selected, T("Product name"), N("Selling price"), T("Description"), V("Category"), V("Brand"), T("Image path")); Reload(); SetStatus("Product saved. ID=" + selected); }).Enabled = edit;
            ActionButton("Delete", 282, 218, () => { if (selected == 0) throw new ArgumentException("Select a product."); if (MessageBox.Show("Delete selected unused product?", "Confirm delete", MessageBoxButtons.YesNo) == DialogResult.Yes) { service.DeleteProduct(selected); selected = 0; Reload(); SetStatus("Product deleted."); } }).Enabled = edit;
            ActionButton("Choose image", 419, 218, () => { using (var d = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg" }) if (d.ShowDialog() == DialogResult.OK) { fields["Image path"].Text = service.ImportImage(d.FileName); ShowImage(T("Image path")); } }).Enabled = edit;
            ActionButton("Remove image", 556, 218, () => { fields["Image path"].Text = ""; ShowImage(""); }).Enabled = edit;
            MakeGrid(8, 275, service.Products());
            foreach (var col in new[] { "CostPrice", "Description", "ProductImage", "CategoryID", "BrandID" })
                Grid.Columns[col].Visible = false;
            Grid.CellClick += (o, e) => Safe(() => { if (e.RowIndex < 0) return; var r = ((DataRowView)Grid.Rows[e.RowIndex].DataBoundItem).Row; selected = (int)r["ProductID"]; fields["Product name"].Text = (string)r["ProductName"]; ((NumericUpDown)fields["Selling price"]).Value = (decimal)r["Price"]; fields["Description"].Text = Convert.ToString(r["Description"]); ((ComboBox)fields["Category"]).SelectedValue = r["CategoryID"]; ((ComboBox)fields["Brand"]).SelectedValue = r["BrandID"]; fields["Image path"].Text = Convert.ToString(r["ProductImage"]); ShowImage(T("Image path")); });
        }
        void ShowImage(string path)
        {
            if (preview.Image != null)
            {
                preview.Image.Dispose();
                preview.Image = null;
            }
            if (!string.IsNullOrEmpty(path))
            {
                var file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);
                if (File.Exists(file))
                using (var original = Image.FromFile(file))
                    preview.Image = new Bitmap(original);
            }
        }
        void People(bool employee)
        {
            search = TextField("Search name, code or " + (employee ? "username" : "phone"), 8, 0, 320);
            ActionButton("Search", 344, 24, () => Reload());
            TextField("Full name", 8, 77, 260);
            if (employee)
            {
                TextField("Position", 288, 77, 230);
                var roles = new DataTable();
                roles.Columns.Add("Role");
                foreach (var r in new[] { "Admin", "Sales", "Warehouse" })
                    roles.Rows.Add(r);
                Combo("Role", 538, 77, 180, roles, "Role", "Role");
                TextField("Username", 8, 147, 260);
                var temp = TextField("Temporary password", 288, 147, 280);
                temp.UseSystemPasswordChar = true;
                var active = new CheckBox { Text = "Active account", Checked = true, Location = new Point(600, 175), AutoSize = true };
                workspace.Controls.Add(active);
                fields["Active"] = active;
            }
            else
            {
                TextField("Email", 288, 77, 280);
                TextField("Phone", 590, 77, 230);
                TextField("Address", 8, 147, 810);
            }
            ActionButton("New", 8, 225, () => { selected = 0; foreach (var t in fields.Values.OfType<TextBox>().Where(t => t != search)) t.Clear(); SetStatus("New record. Complete required fields."); });
            ActionButton("Save", 145, 225, () => { selected = employee ? service.SaveEmployee(selected, T("Full name"), T("Position"), T("Role"), T("Username"), T("Temporary password"), ((CheckBox)fields["Active"]).Checked) : service.SaveCustomer(selected, T("Full name"), T("Email"), T("Phone"), T("Address")); Reload(); if (employee) fields["Temporary password"].Text = ""; SetStatus("Record saved. ID=" + selected); });
            ActionButton("Delete", 282, 225, () => { if (selected == 0) throw new ArgumentException("Select a record."); if (MessageBox.Show("Delete selected unused record?", "Confirm delete", MessageBoxButtons.YesNo) == DialogResult.Yes) { if (employee) service.DeleteEmployee(selected); else service.DeleteCustomer(selected); selected = 0; Reload(); SetStatus("Record deleted."); } });
            if (!employee)
                ActionButton("Purchase history", 419, 225, () => { if (selected == 0) throw new ArgumentException("Select a customer."); ShowData("Customer " + selected + " | Purchase history", service.History(selected)); }, 160);
            MakeGrid(8, 282, employee ? service.Employees() : service.Customers());
            Grid.CellClick += (o, e) => Safe(() => { if (e.RowIndex < 0) return; var r = ((DataRowView)Grid.Rows[e.RowIndex].DataBoundItem).Row; selected = (int)r[0]; fields["Full name"].Text = (string)r["FullName"]; if (employee) { fields["Position"].Text = (string)r["Position"]; fields["Role"].Text = (string)r["Role"]; fields["Username"].Text = (string)r["Username"]; fields["Temporary password"].Text = ""; ((CheckBox)fields["Active"]).Checked = (bool)r["IsActive"]; } else { fields["Email"].Text = Convert.ToString(r["Email"]); fields["Phone"].Text = (string)r["PhoneNumber"]; fields["Address"].Text = Convert.ToString(r["Address"]); } });
        }
        void Intake()
        {
            Combo("Product", 8, 5, 480, service.Products(), "ProductName", "ProductID");
            Number("Quantity", 510, 5, 150, false).Value = 1;
            Number("Unit cost", 680, 5, 210);
            TextField("Receipt note", 8, 83, 650);
            ActionButton("Record receipt", 680, 108, () => { int id = service.Receive(V("Product"), (int)N("Quantity"), N("Unit cost"), T("Receipt note")); Reload(); SetStatus("Receipt " + id + " saved. Stock and weighted average cost updated together."); }, 200);
            MakeGrid(8, 190, service.ReceiptHistory());
        }
        void Sales()
        {
            cart.Clear();
            Combo("Customer", 8, 0, 310, service.Customers(), "FullName", "CustomerID");
            Combo("Product", 340, 0, 390, service.Products(), "ProductName", "ProductID");
            Number("Quantity", 750, 0, 130, false).Value = 1;
            ActionButton("Add to cart", 8, 72, () => { int id = V("Product"); var row = service.ProductById(id); int q = (int)N("Quantity"); if (q < 1) throw new ArgumentException("Quantity must be positive."); var old = cart.FirstOrDefault(x => x.ProductID == id); if (old == null) cart.Add(new CartLine { ProductID = id, Quantity = q, ExpectedPrice = (decimal)row["Price"] }); else old.Quantity += q; RefreshCart(); });
            ActionButton("Remove line", 145, 72, () => { if (cartGrid.CurrentRow != null) { int id = Convert.ToInt32(cartGrid.CurrentRow.Cells[0].Value); cart.RemoveAll(x => x.ProductID == id); RefreshCart(); } });
            ActionButton("Complete sale", 282, 72, () => { int id = service.Sell(V("Customer"), cart); cart.Clear(); RefreshCart(); Reload(); SetStatus("Completed order " + id + ". Recorded as paid counter sale; invoice available below."); }, 170);
            ActionButton("View invoice", 462, 72, () => { if (Grid.CurrentRow == null) throw new ArgumentException("Select an order below."); int id = Convert.ToInt32(Grid.CurrentRow.Cells[0].Value); ShowInvoice(id); }, 160);
            cartTotal = new Label { Text = "Cart total: 0 VND", Location = new Point(646, 80), Size = new Size(320, 30), Font = new Font("Segoe UI", 13, FontStyle.Bold) };
            workspace.Controls.Add(cartTotal);
            cartGrid = new DataGridView { Location = new Point(8, 124), Size = new Size(workspace.Width - 16, 165), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
            workspace.Controls.Add(cartGrid);
            RefreshCart();
            workspace.Controls.Add(new Label { Text = "Completed counter sales / invoices", Location = new Point(8, 310), AutoSize = true });
            MakeGrid(8, 340, service.Orders());
        }
        void RefreshCart()
        {
            var t = new DataTable();
            t.Columns.Add("ProductID", typeof(int));
            t.Columns.Add("Product");
            t.Columns.Add("Quantity", typeof(int));
            t.Columns.Add("UnitPrice", typeof(decimal));
            t.Columns.Add("LineTotal", typeof(decimal));
            foreach (var l in cart)
            {
                var p = service.ProductById(l.ProductID);
                t.Rows.Add(l.ProductID, p["ProductName"], l.Quantity, l.ExpectedPrice, l.Quantity * l.ExpectedPrice);
            }
            cartGrid.DataSource = t;
            cartTotal.Text = "Cart total: " + cart.Sum(x => x.Quantity * x.ExpectedPrice).ToString("N0") + " VND";
        }
        internal void ShowInvoice(int id)
        {
            ShowData("Invoice #" + id + " | Completed counter sale", service.Invoice(id));
        }
        void Reports()
        {
            var kinds = new DataTable();
            kinds.Columns.Add("Report");
            foreach (var k in new[] { "Revenue by day", "Revenue by month", "Revenue by year", "Profit by product", "Profit by employee", "Stock received" })
                kinds.Rows.Add(k);
            Combo("Report", 8, 0, 280, kinds, "Report", "Report");
            var from = new DateTimePicker { Location = new Point(310, 25), Width = 170, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddYears(-1) };
            var to = new DateTimePicker { Location = new Point(500, 25), Width = 170, Format = DateTimePickerFormat.Short, Value = DateTime.Today };
            workspace.Controls.Add(new Label { Text = "From (inclusive)", Location = new Point(310, 0), AutoSize = true });
            workspace.Controls.Add(new Label { Text = "To (inclusive)", Location = new Point(500, 0), AutoSize = true });
            workspace.Controls.Add(from);
            workspace.Controls.Add(to);
            fields["From"] = from;
            fields["To"] = to;
            ActionButton("Run report", 694, 22, () => Reload());
            ActionButton("Export CSV", 834, 22, () => Export(), 140);
            workspace.Controls.Add(new Label { Text = "Completed orders only. Gross profit = revenue minus sale-time product cost; operating expenses excluded.", Location = new Point(8, 80), Size = new Size(950, 40) });
            MakeGrid(8, 135, service.Report("Revenue by day", from.Value, to.Value));
        }
        void Reload()
        {
            DataTable t = null;
            switch (section)
            {
                case "Products":
                    if (N("Min price") > N("Max price"))
                        throw new ArgumentException("Minimum price exceeds maximum.");
                    t = service.Products(search.Text, N("Min price"), N("Max price"));
                    break;
                case "Customers":
                    t = service.Customers(search.Text);
                    break;
                case "Employees":
                    t = service.Employees(search.Text);
                    break;
                case "Stock intake":
                    t = service.ReceiptHistory();
                    break;
                case "Sales / invoices":
                    t = service.Orders();
                    break;
                case "Reports":
                    t = service.Report(T("Report"), ((DateTimePicker)fields["From"]).Value, ((DateTimePicker)fields["To"]).Value);
                    break;
            }
            current = t;
            Grid.DataSource = t;
            SetStatus(t.Rows.Count + " records loaded from SQL Server.");
        }
        void Export()
        {
            using (var d = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "CosmeticsReport.csv" })
            if (d.ShowDialog() == DialogResult.OK)
            {
                StoreService.ExportCsv(current, d.FileName);
                SetStatus("Exported " + current.Rows.Count + " rows.");
            }
        }
        internal static Form DataForm(string title, DataTable data)
        {
            var f = new Form { Text = title, ClientSize = new Size(1120, 510), Font = new Font("Segoe UI", 10), StartPosition = FormStartPosition.CenterParent, BackColor = Color.White };
            f.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 18, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true });
            var grid = new DataGridView { DataSource = data, Location = new Point(18, 70), Size = new Size(1080, 350), ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, BackgroundColor = Color.White, RowHeadersVisible = false };
            f.Controls.Add(grid);
            var b = Theme.Button("Export CSV", () => { using (var d = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "CosmeticsExport.csv" }) if (d.ShowDialog() == DialogResult.OK) StoreService.ExportCsv(data, d.FileName); });
            b.SetBounds(18, 446, 160, 40);
            f.Controls.Add(b);
            return f;
        }
        void ShowData(string title, DataTable data)
        {
            using (var f = DataForm(title, data))
                f.ShowDialog(this);
        }
        internal void EvidenceSearch(string text)
        {
            search.Text = text;
            Reload();
        }
        internal void EvidenceReport(string kind)
        {
            Show();
            Application.DoEvents();
            var c = (ComboBox)fields["Report"];
            c.SelectedIndex = c.FindStringExact(kind);
            Reload();
        }
        internal CartLine EvidenceAddToCart(int productId, int quantity)
        {
            Show();
            Application.DoEvents();
            ((ComboBox)fields["Product"]).SelectedValue = productId;
            ((NumericUpDown)fields["Quantity"]).Value = quantity;
            workspace.Controls.OfType<Button>().Single(b => b.Text == "Add to cart").PerformClick();
            return cart.Single(line => line.ProductID == productId);
        }
    }
}
