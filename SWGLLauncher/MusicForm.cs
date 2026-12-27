using System.Runtime.InteropServices;

namespace SWGLLauncher
{
    /// <summary>
    /// Choix de la musique du launcher : celle par defaut ou un morceau du mod, avec
    /// recherche. Selectionner un morceau le fait ecouter.
    /// </summary>
    internal sealed class MusicForm : Form
    {
        private const int WM_NCHITTEST = 0x0084;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;

        private const string DefaultLabel = "Default music";

        private readonly List<Choice> _choices;
        private readonly Color _accent;
        private readonly int _cornerRadius;
        private readonly TextBox _search;
        private readonly ListBox _list;

        // Laisse passer les selections intermediaires quand on parcourt la liste au clavier.
        private readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 200 };

        private bool _filling;

        private sealed record Choice(string Key, string Label);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string? appName, string? idList);

        /// <param name="tracks">Morceaux du mod.</param>
        /// <param name="selectedKey">Morceau actuel, vide pour la musique par defaut.</param>
        /// <param name="preview">Appele pour faire ecouter le morceau selectionne.</param>
        public MusicForm(
            Color accent,
            float scale,
            IReadOnlyCollection<ModTrack> tracks,
            string selectedKey,
            Action<string> preview)
        {
            _accent = accent;
            _choices = [new Choice(string.Empty, DefaultLabel), .. tracks.Select(track => new Choice(track.Key, track.Label))];

            // Morceau disparu du mod : c'est la musique par defaut qui joue.
            SelectedKey = _choices.Any(choice => choice.Key == selectedKey) ? selectedKey : string.Empty;

            int Scaled(int amount) => (int)Math.Round(amount * scale);

            _cornerRadius = Scaled(RoundedWindow.DesignRadius);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(18, 18, 22);
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            ClientSize = new Size(Scaled(460), Scaled(460));
            Text = "Music";

            int left = Scaled(24);
            int width = ClientSize.Width - (left * 2);

            var titleLabel = new Label
            {
                Text = "Music",
                Font = new Font("Segoe UI Semibold", 11f),
                ForeColor = accent,
                AutoSize = true,
                Location = new Point(left, Scaled(22)),
            };

            var hintLabel = new Label
            {
                Text = tracks.Count > 0
                    ? "Select a track to listen to it. Type to search."
                    : "No music found in the mod files: update the mod first.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(190, 200, 200, 205),
                AutoSize = true,
                Location = new Point(left, Scaled(50)),
            };

            _search = new TextBox
            {
                BackColor = Color.FromArgb(28, 28, 32),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                ForeColor = accent,
                Location = new Point(left, Scaled(78)),
                Width = width,
            };

            int listTop = Scaled(114);
            int buttonTop = ClientSize.Height - Scaled(52);

            _list = new ListBox
            {
                BackColor = Color.FromArgb(28, 28, 32),
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(210, 210, 215),
                IntegralHeight = false,
                ItemHeight = Scaled(22),
                Location = new Point(left, listTop),
                Size = new Size(width, buttonTop - Scaled(16) - listTop),
            };

            var cancel = new FlatButton
            {
                Text = "Cancel",
                AccentColor = accent,
                Size = new Size(Scaled(84), Scaled(28)),
                Location = new Point(left + width - Scaled(84), buttonTop),
            };

            var ok = new FlatButton
            {
                Text = "OK",
                AccentColor = accent,
                Primary = true,
                Size = new Size(Scaled(84), Scaled(28)),
                Location = new Point(cancel.Left - Scaled(92), buttonTop),
            };

            ok.Click += (_, _) => Finish(DialogResult.OK);
            cancel.Click += (_, _) => Finish(DialogResult.Cancel);
            _search.TextChanged += (_, _) => FillList();
            _list.DrawItem += List_DrawItem;
            _list.SelectedIndexChanged += List_SelectedIndexChanged;
            _list.MouseDoubleClick += (_, e) =>
            {
                if (_list.IndexFromPoint(e.Location) != ListBox.NoMatches)
                {
                    Finish(DialogResult.OK);
                }
            };

            _previewTimer.Tick += (_, _) =>
            {
                _previewTimer.Stop();
                preview(SelectedKey);
            };

            KeyDown += (_, e) =>
            {
                if (e.KeyCode is Keys.Enter or Keys.Return)
                {
                    e.SuppressKeyPress = true;
                    Finish(DialogResult.OK);
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    Finish(DialogResult.Cancel);
                }
            };

            Controls.AddRange([titleLabel, hintLabel, _search, _list, ok, cancel]);
            FillList();
            ActiveControl = _search;
        }

        /// <summary>Morceau choisi ; vide pour la musique par defaut.</summary>
        public string SelectedKey { get; private set; }

        /// <summary>Applique la recherche : chaque mot saisi doit figurer dans le nom.</summary>
        private void FillList()
        {
            string[] words = _search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Choice[] matches = [.. _choices.Where(choice =>
                words.All(word => choice.Label.Contains(word, StringComparison.OrdinalIgnoreCase)))];

            // Filtrer ne change pas le morceau choisi, meme s'il n'est plus visible.
            _filling = true;
            _list.BeginUpdate();
            _list.Items.Clear();
            _list.Items.AddRange(matches);
            _list.SelectedIndex = Array.FindIndex(matches, choice => choice.Key == SelectedKey);
            _list.EndUpdate();
            _filling = false;
        }

        private void List_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_filling || _list.SelectedItem is not Choice choice || choice.Key == SelectedKey)
            {
                return;
            }

            SelectedKey = choice.Key;
            _previewTimer.Stop();
            _previewTimer.Start();
        }

        private void List_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
            {
                return;
            }

            bool selected = (e.State & DrawItemState.Selected) != 0;

            using (var background = new SolidBrush(selected ? _accent : _list.BackColor))
            {
                e.Graphics.FillRectangle(background, e.Bounds);
            }

            TextRenderer.DrawText(
                e.Graphics, ((Choice)_list.Items[e.Index]).Label, _list.Font,
                Rectangle.Inflate(e.Bounds, -6, 0),
                selected ? Color.FromArgb(16, 16, 16) : _list.ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void Finish(DialogResult result)
        {
            _previewTimer.Stop();
            DialogResult = result;
            Close();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RoundedWindow.Apply(this, _cornerRadius);
            _ = SetWindowTheme(_list.Handle, "DarkMode_Explorer", null);

            // Le morceau actuel, visible des l'ouverture.
            _list.TopIndex = Math.Max(0, _list.SelectedIndex - 5);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _previewTimer.Dispose();
            }

            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RoundedWindow.DrawBorder(e.Graphics, this, Color.FromArgb(120, _accent), _cornerRadius);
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
