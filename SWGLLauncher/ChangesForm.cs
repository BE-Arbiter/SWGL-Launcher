using System.Runtime.InteropServices;

namespace SWGLLauncher
{
    /// <summary>
    /// Fenetre des changements en attente : fichiers a telecharger, avec leur taille, et
    /// fichiers a supprimer. Consultable depuis la barre d'etat avant de lancer la mise a jour.
    /// </summary>
    internal sealed class ChangesForm : Form
    {
        private const int WM_NCHITTEST = 0x0084;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;

        private static readonly Color PageBackColor = Color.FromArgb(18, 18, 22);
        private static readonly Color ListBackColor = Color.FromArgb(24, 24, 28);
        private static readonly Color TextColor = Color.FromArgb(210, 215, 220);

        private readonly Color _accent;
        private readonly Rectangle _titleBounds;
        private readonly Font _titleFont = new("Segoe UI Semibold", 11f);
        private readonly TextBox _list;
        private readonly int _cornerRadius;

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string? appName, string? idList);

        public ChangesForm(Color accent, float scale)
        {
            _accent = accent;

            int Scaled(int amount) => (int)Math.Round(amount * scale);

            _cornerRadius = Scaled(RoundedWindow.DesignRadius);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = PageBackColor;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(Scaled(640), Scaled(520));
            Text = "Pending changes";

            // Le titre est dessine sur la fenetre : le faire glisser la deplace.
            _titleBounds = new Rectangle(
                Scaled(24), Scaled(18), ClientSize.Width - Scaled(48), Scaled(26));

            int bottom = ClientSize.Height - Scaled(58);

            _list = new TextBox
            {
                Location = new Point(Scaled(24), Scaled(54)),
                Size = new Size(ClientSize.Width - Scaled(48), bottom - Scaled(54)),
                BackColor = ListBackColor,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.5f),
                ForeColor = TextColor,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                TabStop = false,
                WordWrap = false,
            };

            var close = new FlatButton
            {
                Text = "Close",
                AccentColor = accent,
                Primary = true,
                Size = new Size(Scaled(84), Scaled(28)),
                Location = new Point(ClientSize.Width - Scaled(24) - Scaled(84), bottom + Scaled(16)),
            };

            close.Click += (_, _) => Close();

            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Close();
                }
            };

            Controls.AddRange([_list, close]);
        }

        /// <summary>Affiche le plan en attente dans la fenetre.</summary>
        public void ShowChanges(string title, SyncPlan plan)
        {
            Text = title;
            _list.Text = BuildText(plan);
            _list.SelectionStart = 0;
            _list.SelectionLength = 0;
            _list.ScrollToCaret();
            Invalidate(_titleBounds);
        }

        private static string BuildText(SyncPlan plan)
        {
            var lines = new List<string>();

            if (plan.Download.Count > 0)
            {
                string files = plan.Download.Count == 1 ? "file" : "files";
                lines.Add($"To download — {plan.Download.Count} {files}, {SyncEngine.FormatSize(plan.TotalBytes)}");

                List<ManifestEntry> downloads = [.. plan.Download
                    .OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)];
                int width = downloads.Max(entry => entry.Path.Length);

                foreach (ManifestEntry entry in downloads)
                {
                    lines.Add($"  {entry.Path.PadRight(width + 2)}{SyncEngine.FormatSize(entry.Size)}");
                }
            }

            if (plan.Delete.Count > 0)
            {
                if (lines.Count > 0)
                {
                    lines.Add(string.Empty);
                }

                string files = plan.Delete.Count == 1 ? "file" : "files";
                lines.Add($"To remove — {plan.Delete.Count} {files}");

                foreach (string path in plan.Delete.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                {
                    lines.Add($"  {path}");
                }
            }

            return string.Join(Environment.NewLine, lines);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RoundedWindow.Apply(this, _cornerRadius);

            // Barre de defilement sombre, assortie au reste du launcher.
            _ = SetWindowTheme(_list.Handle, "DarkMode_Explorer", null);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            TextRenderer.DrawText(
                e.Graphics, Text, _titleFont, _titleBounds, _accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Filet d'accent le long du bord arrondi, puisque la fenetre n'a pas de bordure systeme.
            RoundedWindow.DrawBorder(e.Graphics, this, Color.FromArgb(120, _accent), _cornerRadius);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
            }

            base.Dispose(disposing);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WM_NCHITTEST && m.Result == HTCLIENT)
            {
                m.Result = HTCAPTION;
            }
        }
    }
}
