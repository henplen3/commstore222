using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace CosmeticsStore
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if (args.Contains("--seed"))
                {
                    Seed();
                    return;
                }
                if (args.Contains("--test"))
                {
                    IntegrationTests.Run(args.Contains("--evidence"));
                    return;
                }
                Application.Run(new LoginForm());
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"), e.ToString()); if (!args.Contains("--test")) MessageBox.Show(e.Message, "Cosmetics Store"); Environment.ExitCode = 1; }
        }
        public static void Seed()
        {
            if (Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM dbo.EMPLOYEE")) > 0)
                return;
            foreach (var role in new[] { "Admin", "Sales", "Warehouse" })
                Db.Execute("INSERT dbo.EMPLOYEE(FullName,Position,Role,Username,PasswordHash,MustChangePassword) VALUES(@n,@p,@r,@u,@h,1)", Db.P("@n", role + " Demo"), Db.P("@p", role + " staff"), Db.P("@r", role), Db.P("@u", role.ToLowerInvariant()), Db.P("@h", Passwords.Hash("Welcome@7407")));
            // Build demonstration history through the same service used by the UI.
            var s = new StoreService();
            s.Login("admin", "Welcome@7407");
            s.ChangePassword("Welcome@7407", "Admin@7407!");
            var t = s.Products();
            foreach (DataRow r in t.Rows)
                s.Receive((int)r["ProductID"], 50, (decimal)r["CostPrice"], "Opening stock demonstration");
            s.Sell(1, new[] { new CartLine { ProductID = 1, Quantity = 2, ExpectedPrice = 175000 }, new CartLine { ProductID = 2, Quantity = 1, ExpectedPrice = 229000 } });
            s.Sell(2, new[] { new CartLine { ProductID = 3, Quantity = 1, ExpectedPrice = 365000 }, new CartLine { ProductID = 4, Quantity = 3, ExpectedPrice = 165000 } });
            // Require the administrator to set a personal password on the first interactive login.
            Db.Execute("UPDATE dbo.EMPLOYEE SET PasswordHash=@h,MustChangePassword=1 WHERE Username='admin'", Db.P("@h", Passwords.Hash("Welcome@7407")));
        }
    }
    public class LoginForm : Form
    {
        TextBox user = new TextBox(), password = new TextBox(); Label status = new Label(); public StoreService Service = new StoreService();
        public LoginForm()
        {
            Text = "Cosmetics Store | Staff sign in";
            ClientSize = new System.Drawing.Size(860, 520);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new System.Drawing.Font("Segoe UI", 11);
            BackColor = System.Drawing.Color.White;
            var brand = new Panel { Dock = DockStyle.Left, Width = 335, BackColor = Theme.Dark };
            Controls.Add(brand);
            brand.Controls.Add(new Label { Text = "COCO\nCOSMETICS", ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font("Segoe UI", 29, System.Drawing.FontStyle.Bold), Location = new System.Drawing.Point(32, 90), Size = new System.Drawing.Size(280, 130) });
            brand.Controls.Add(new Label { Text = "SALES & INVENTORY\n\nOne catalogue. Accurate stock.\nClear responsibility.\n\nUnit 04  |  Hoang Ngoc Hien", ForeColor = System.Drawing.Color.FromArgb(231, 215, 224), Location = new System.Drawing.Point(36, 265), Size = new System.Drawing.Size(280, 180) });
            Controls.Add(new Label { Text = "Welcome back", Font = new System.Drawing.Font("Segoe UI", 24, System.Drawing.FontStyle.Bold), Location = new System.Drawing.Point(385, 62), AutoSize = true });
            Controls.Add(new Label { Text = "Sign in with your employee account", Location = new System.Drawing.Point(389, 120), AutoSize = true });
            Controls.Add(new Label { Text = "Username", Location = new System.Drawing.Point(389, 171), AutoSize = true });
            user.SetBounds(389, 199, 410, 30);
            Controls.Add(user);
            Controls.Add(new Label { Text = "Password", Location = new System.Drawing.Point(389, 247), AutoSize = true });
            password.SetBounds(389, 275, 410, 30);
            password.UseSystemPasswordChar = true;
            Controls.Add(password);
            var show = new CheckBox { Text = "Show password", Location = new System.Drawing.Point(389, 316), AutoSize = true };
            show.CheckedChanged += (o, e) => password.UseSystemPasswordChar = !show.Checked;
            Controls.Add(show);
            var login = Theme.Button("Sign in", () => Attempt());
            login.SetBounds(389, 361, 410, 44);
            Controls.Add(login);
            status.SetBounds(389, 420, 420, 75);
            status.ForeColor = Theme.Danger;
            Controls.Add(status);
            AcceptButton = login;
        }
        void Attempt()
        {
            try
            {
                Service.Login(user.Text, password.Text);
                if (Service.Session.MustChange)
                {
                    using (var change = new PasswordForm(Service, true))
                    if (change.ShowDialog(this) != DialogResult.OK)
                    {
                        Service.Logout();
                        return;
                    }
                }
                Hide();
                using (var main = new MainForm(Service))
                    main.ShowDialog();
                Service.Logout();
                password.Clear();
                Show();
            }
            catch (Exception e) { status.Text = e.Message; password.Clear(); }
        }
        internal void EvidenceAttempt(string u, string p)
        {
            user.Text = u;
            password.Text = p;
            try
            {
                Service.Login(u, p);
                status.Text = Service.Session.MustChange ? "First sign in: password change required." : "Signed in as " + Service.Session.Role;
                status.ForeColor = Theme.Dark;
            }
            catch (Exception e) { status.Text = e.Message; password.Clear(); }
        }
    }
    public class PasswordForm : Form
    {
        public PasswordForm(StoreService s, bool first)
        {
            Text = first ? "First login | Change temporary password" : "Change password";
            ClientSize = new System.Drawing.Size(480, 360);
            StartPosition = FormStartPosition.CenterParent;
            Font = new System.Drawing.Font("Segoe UI", 10);
            BackColor = System.Drawing.Color.White;
            var labels = new[] { "Current password", "New password", "Confirm new password" };
            var fields = new TextBox[3];
            for (int i = 0; i < 3; i++)
            {
                Controls.Add(new Label { Text = labels[i], Location = new System.Drawing.Point(30, 24 + i * 72), AutoSize = true });
                fields[i] = new TextBox { UseSystemPasswordChar = true, Location = new System.Drawing.Point(30, 48 + i * 72), Width = 420 };
                Controls.Add(fields[i]);
            }
            Controls.Add(new Label { Text = "10+ characters, upper/lowercase, number and symbol.", Location = new System.Drawing.Point(30, 242), AutoSize = true });
            var b = Theme.Button("Save new password", () => { try { if (fields[1].Text != fields[2].Text) throw new ArgumentException("Confirmation does not match."); s.ChangePassword(fields[0].Text, fields[1].Text); DialogResult = DialogResult.OK; Close(); } catch (Exception e) { MessageBox.Show(e.Message, "Password validation"); } });
            b.SetBounds(30, 285, 420, 42);
            Controls.Add(b);
            AcceptButton = b;
        }
    }
}
