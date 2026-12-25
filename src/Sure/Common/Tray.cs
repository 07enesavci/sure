using System;
using System.Drawing;
using System.Windows.Forms;

namespace Common
{
    /// <summary>Saatin yanındaki simge ve menüsü.</summary>
    public sealed class Tray : IDisposable
    {
        private readonly NotifyIcon _icon;
        private readonly ContextMenuStrip _menu;

        public Tray(string title, Icon icon, Action open)
        {
            _menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            _icon = new NotifyIcon { Icon = icon, Text = title, ContextMenuStrip = _menu, Visible = true };
            _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) open(); };
            Paint();
            Theme.Changed += Paint;
        }

        public string Text { set => _icon.Text = value.Length > 63 ? value.Substring(0, 62) + "…" : value; }

        public ToolStripMenuItem Add(string text, Action click)
        {
            var item = new ToolStripMenuItem(text, null, (_, __) => click());
            _menu.Items.Add(item);
            Paint();
            return item;
        }

        public void AddLine() => _menu.Items.Add(new ToolStripSeparator());

        public void OnOpening(Action action) => _menu.Opening += (_, __) => action();

        public void Tell(string title, string text) => _icon.ShowBalloonTip(4000, title, text, ToolTipIcon.None);

        private void Paint()
        {
            _menu.Renderer = new ToolStripProfessionalRenderer(new Colors()) { RoundedEdges = false };
            var ink = Theme.IsDark ? Color.FromArgb(241, 242, 244) : Color.FromArgb(26, 28, 32);
            _menu.ForeColor = ink;
            foreach (ToolStripItem item in _menu.Items) item.ForeColor = ink;
        }

        public void Dispose()
        {
            Theme.Changed -= Paint;
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
        }

        private sealed class Colors : ProfessionalColorTable
        {
            private static Color B => Theme.IsDark ? Color.FromArgb(32, 34, 38) : Color.White;
            private static Color H => Theme.IsDark ? Color.FromArgb(52, 55, 61) : Color.FromArgb(232, 233, 237);
            private static Color L => Theme.IsDark ? Color.FromArgb(62, 66, 73) : Color.FromArgb(214, 216, 222);
            public override Color ToolStripDropDownBackground => B;
            public override Color ImageMarginGradientBegin => B;
            public override Color ImageMarginGradientMiddle => B;
            public override Color ImageMarginGradientEnd => B;
            public override Color MenuBorder => L;
            public override Color MenuItemBorder => H;
            public override Color MenuItemSelected => H;
            public override Color MenuItemSelectedGradientBegin => H;
            public override Color MenuItemSelectedGradientEnd => H;
            public override Color SeparatorDark => L;
            public override Color SeparatorLight => L;
            public override Color CheckBackground => H;
            public override Color CheckSelectedBackground => H;
        }
    }
}
