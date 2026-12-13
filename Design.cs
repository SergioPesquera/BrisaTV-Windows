// SPDX-License-Identifier: GPL-3.0-or-later
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
static class Theme
{
    public static Color Bg = Color.FromArgb(12, 18, 26), Panel = Color.FromArgb(19, 28, 40), Box = Color.FromArgb(30, 43, 59), Mint = Color.FromArgb(93, 232, 193), White = Color.FromArgb(240, 246, 250), Muted = Color.FromArgb(162, 181, 201), Selected = Color.FromArgb(23, 66, 67);
    public static Font Face(float size = 10, bool bold = false) => new("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
    public static Label Text(string s, float size = 10, bool bold = false, Color? color = null) => new() { Text = s, Font = Face(size, bold), ForeColor = color ?? White, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, BackColor = Color.Transparent };
    public static Button Btn(string s, Action fn, bool primary = false)
    {
        var b = new Button { Text = s, FlatStyle = FlatStyle.Flat, BackColor = primary ? Mint : Box, ForeColor = primary ? Bg : White, Font = Face(10, true), Cursor = Cursors.Hand, UseMnemonic = false, TabStop = true };
        b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = primary ? Color.Aquamarine : Selected;
        b.Click += (_, _) => fn(); return b;
    }
    public static void Dark(Form f)
    {
        f.BackColor = Bg; f.ForeColor = White; f.Font = Face(); f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        f.HandleCreated += (_, _) => { int v = 1; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); };
    }
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int id, ref int val, int length);
    public static void Add(this Control c, params Control[] children) => c.Controls.AddRange(children);
}
class Surface : Panel
{
    public Surface() { DoubleBuffered = true; }
}
class Lineup : Control
{
    readonly VScrollBar bar = new();
    readonly Font nameFont = Theme.Face(10, true), groupFont = Theme.Face(9), starFont = new("Segoe UI Symbol", 15);
    public List<Channel> Rows = new();
    public Channel Current;
    public HashSet<string> Stars = new();
    public Action<Channel> Play, Favorite;
    int hover = -1, index;
    int RowHeight => DeviceDpi * 61 / 96;
    int Page => Math.Max(1, Height / RowHeight);
    public Lineup()
    {
        DoubleBuffered = true; TabStop = true; BackColor = Theme.Panel; Cursor = Cursors.Hand;
        Controls.Add(bar); bar.Dock = DockStyle.Right; bar.ValueChanged += (_, _) => Invalidate();
        AccessibleName = "Canales y vídeos";
    }
    public void ShowRows(List<Channel> items)
    {
        Rows = items; index = 0; hover = -1; bar.Value = 0; ScaleBar(); Invalidate();
    }
    void ScaleBar()
    {
        bar.Maximum = Math.Max(0, Rows.Count - 1); bar.LargeChange = Page; bar.SmallChange = 1;
        bar.Visible = Rows.Count > Page; ScrollTo(bar.Value);
    }
    void ScrollTo(int n) => bar.Value = Math.Clamp(n, 0, Math.Max(0, Rows.Count - Page));
    protected override void OnResize(EventArgs e) { base.OnResize(e); ScaleBar(); Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e) => ScrollTo(bar.Value - Math.Sign(e.Delta) * 3);
    protected override void OnMouseMove(MouseEventArgs e) { var i = bar.Value + e.Y / RowHeight; if (i != hover) { hover = i; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) => Invalidate();
    protected override void OnLostFocus(EventArgs e) => Invalidate();
    int RightEdge => Width - (bar.Visible ? bar.Width : 0);
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus(); int i = bar.Value + e.Y / RowHeight; if (i < 0 || i >= Rows.Count) return;
        index = i;
        if (e.Button == MouseButtons.Right || e.X > RightEdge - RowHeight * 2 / 3) Favorite(Rows[i]); else Play(Rows[i]);
        Invalidate();
    }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown || base.IsInputKey(k);
    public void Step(int n, bool play)
    {
        if (Rows.Count == 0) return;
        if (play && Current != null && Rows.IndexOf(Current) is int ix && ix >= 0) index = ix;
        index = Math.Clamp(index + n, 0, Rows.Count - 1);
        if (index < bar.Value) ScrollTo(index); if (index >= bar.Value + Page) ScrollTo(index - Page + 1);
        Invalidate(); if (play) Play(Rows[index]);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Rows.Count == 0) return;
        switch (e.KeyCode)
        {
            case Keys.Up: Step(-1, false); break;
            case Keys.Down: Step(1, false); break;
            case Keys.PageDown: Step(Page, false); break;
            case Keys.PageUp: Step(-Page, false); break;
            case Keys.Home: Step(-Rows.Count, false); break;
            case Keys.End: Step(Rows.Count, false); break;
            case Keys.Enter: Play(Rows[index]); break;
            case Keys.F: Favorite(Rows[index]); break;
            default: base.OnKeyDown(e); return;
        }
        e.Handled = true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; int h = RowHeight, w = RightEdge, pad = h / 4;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        if (Rows.Count == 0) TextRenderer.DrawText(g, "Sin resultados", nameFont, new Rectangle(pad, 0, w - pad, h), Theme.Muted, flags);
        using var sel = new SolidBrush(Theme.Selected); using var over = new SolidBrush(Theme.Box); using var green = new SolidBrush(Theme.Mint);
        for (int i = bar.Value, y = 0; i < Rows.Count && y < Height; i++, y += h)
        {
            var row = Rows[i]; bool active = Current == row;
            if (active) g.FillRectangle(sel, 0, y, w, h); else if (i == hover || (Focused && index == i)) g.FillRectangle(over, 0, y, w, h);
            if (active) g.FillRectangle(green, 0, y + pad / 2, h / 15, h - pad);
            TextRenderer.DrawText(g, row.Name, nameFont, new Rectangle(pad, y + h / 10, w - h, h * 45 / 100), active ? Theme.Mint : Theme.White, flags);
            TextRenderer.DrawText(g, row.Group, groupFont, new Rectangle(pad, y + h / 2, w - h, h * 4 / 10), Theme.Muted, flags);
            bool fav = Stars.Contains(row.Key);
            TextRenderer.DrawText(g, fav ? "★" : "☆", starFont, new Rectangle(w - h * 2 / 3, y, h * 2 / 3, h), fav ? Theme.Mint : Theme.Muted, flags | TextFormatFlags.HorizontalCenter);
        }
    }
    protected override void Dispose(bool disposing) { if (disposing) { nameFont.Dispose(); groupFont.Dispose(); starFont.Dispose(); } base.Dispose(disposing); }
}
class DarkCombo : ComboBox
{
    public DarkCombo()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DrawItem += (_, e) =>
        {
            var active = (e.State & DrawItemState.Selected) != 0;
            using var brush = new SolidBrush(active ? Theme.Selected : Theme.Box);
            e.Graphics.FillRectangle(brush, e.Bounds);
            if (e.Index < 0) return;
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, active ? Theme.Mint : Theme.White, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        };
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ItemHeight = Font.Height + DeviceDpi * 6 / 96; }
}
