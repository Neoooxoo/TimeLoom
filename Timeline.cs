using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class Theme
{
    public static Color Bg = Hex("232A30"), Panel = Hex("2B343C"), Field = Hex("1C252B"),
        Line = Hex("424B53"), Mint = Hex("61ED68"), Text = Hex("EEF3F1"), Muted = Hex("B3C1BF"),
        Teal = Hex("68A18F");
    static Color Hex(string hex) { return ColorTranslator.FromHtml("#" + hex); }
    public static Font Regular = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font Bold = new Font("Segoe UI", 13, FontStyle.Bold, GraphicsUnit.Pixel);
    public static Font Small = new Font("Segoe UI", 11, FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font Title = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel);
    public static void Fill(Graphics g, Color color, int x, int y, int w, int h)
    {
        using (var b = new SolidBrush(color)) g.FillRectangle(b, x, y, w, h);
    }
    public static void Label(Graphics g, string text, Font font, Color color, int x, int y, int width)
    {
        TextRenderer.DrawText(g, text, font, new Rectangle(x,y,width,22), color,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
    static readonly Color[] Colors = { Mint, Hex("79C8E7"), Hex("FFBA77"), Hex("CAABFF"),
        Hex("FF899E"), Hex("65DAC6"), Hex("ECDB81"), Hex("8DA9FF") };
    public static Color Tint(Profile p, Marker marker)
    {
        if (marker.Kind == ActionType.Keyboard) return Hex("DDD1FB");
        if (marker.Follow) return Muted;
        int n = p.Rows.SelectMany(r => r.Events).Where(m => !m.Follow && m.Kind != ActionType.Keyboard)
            .Select(m => new Point(m.X,m.Y)).Distinct().ToList().IndexOf(new Point(marker.X, marker.Y));
        return Colors[Math.Max(0,n) % Colors.Length];
    }
}

class Timeline : Control
{
    public const int LeftPad = 158, TopPad = 42, HeightPerRow = 100;
    public int ScaleX = 108;
    public Editor Host;
    Cycle dragging;
    Marker moving, hover;
    bool sizing, changed;
    int offset, initialY;
    public Timeline(Editor host)
    {
        Host = host;
        DoubleBuffered = true;
        BackColor = Theme.Bg;
        TabStop = true;
    }
    int Pixels(int ms) { return (int)Math.Round(ms * ScaleX / 1000.0); }
    int Stamp(int x)
    {
        int step = (ModifierKeys & Keys.Shift) != 0 ? 1 : Host.Data.Snap;
        return Math.Max(0, (int)Math.Round((x - LeftPad) * 1000.0 / ScaleX / step) * step);
    }
    public void Fit()
    {
        int ms = Host.Data.Rows.Max(r => r.Length);
        Size = new Size(Math.Max(Parent.ClientSize.Width - 20, LeftPad + Pixels(ms) + 52),
            TopPad + HeightPerRow * Host.Data.Rows.Count + 12);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle clip = e.ClipRectangle;
        int gap = ScaleX >= 300 ? 200 : ScaleX >= 68 ? 1000 : 2000;
        int first = Math.Max(0,(int)((clip.Left - LeftPad - 80) * 1000.0 / ScaleX / gap));
        int last = (int)((clip.Right - LeftPad) * 1000.0 / ScaleX / gap) + 1;
        Theme.Label(g,"CYCLES",Theme.Bold,Theme.Muted,14,9,116);
        for (int i = first; i <= last; i++)
            Theme.Label(g,(i * gap / 1000.0).ToString("0.#") + "s",Theme.Small,Theme.Muted,LeftPad + Pixels(i * gap),9,68);

        for (int i = 0; i < Host.Data.Rows.Count; i++)
        {
            Cycle row = Host.Data.Rows[i];
            int y = TopPad + i * HeightPerRow, end = LeftPad + Pixels(row.Length);
            if (y + HeightPerRow < clip.Top || y > clip.Bottom) continue;
            bool selected = row == Host.Row;
            Color ink = row.Enabled ? Theme.Text : Theme.Muted;
            Theme.Fill(g, selected ? Color.FromArgb(51,72,70) : Theme.Panel, 0,y,LeftPad-3,90);
            if (selected) Theme.Fill(g,Theme.Mint,0,y,3,90);
            Theme.Label(g,row.Name,Theme.Bold,ink,15,y+14,120);
            Theme.Label(g,row.Enabled ? (row.Length/1000.0).ToString("0.###")+"s    ×"+row.Repeat : "Disabled",
                Theme.Regular,Theme.Muted,15,y+37,130);
            Theme.Label(g,"···",Theme.Bold,Theme.Muted,15,y+58,30);
            Theme.Fill(g,row.Enabled ? Theme.Field : Theme.Bg,LeftPad,y,end-LeftPad,90);
            for (int tick = first*5; tick <= last*5; tick++)
            {
                int x = LeftPad + Pixels(tick*gap/5);
                if (x > end) break;
                Theme.Fill(g,Theme.Line,x,y,1,tick%5==0 ? 90 : 10);
            }
            Theme.Fill(g,selected ? Theme.Teal : Theme.Line,end-2,y,4,90);
            foreach (Marker m in row.Events)
            {
                int x = LeftPad + Pixels(m.Time);
                Color color = row.Enabled ? Theme.Tint(Host.Data,m) : Theme.Muted;
                int width = Pixels(m.Length);
                if (width > 3) Theme.Fill(g,Color.FromArgb(60,color),x,y+18,width,54);
                if (m == Host.Selected || m == hover)
                {
                    Theme.Fill(g,Color.FromArgb(50,color),x-6,y,13,90);
                    Theme.Fill(g,Theme.Text,x-5,y+81,11,6);
                }
                Theme.Fill(g,color,x-2,y+2,4,77);
                Theme.Fill(g,color,x-4,y+1,8,7);
                if (m.Kind != ActionType.Left)
                    Theme.Label(g,m.Kind == ActionType.Keyboard ? m.Key.ToString() : m.Kind.ToString(),
                        Theme.Small,color,x+5,y+35,85);
            }
            if (row.Events.Count == 0 && end - LeftPad > 215)
                Theme.Label(g,"Double-click to add an action",Theme.Regular,Theme.Muted,LeftPad+18,y+33,210);
            if (Host.Runner != null && row == Host.Runner.Row)
                Theme.Fill(g,Theme.Text,LeftPad + Pixels(Host.Runner.Position),y,2,90);
        }
    }

    Cycle At(int y)
    {
        if (y < TopPad) return null;
        return Host.Data.Rows.ElementAtOrDefault((y-TopPad)/HeightPerRow);
    }
    Marker Hit(Cycle r, int x)
    {
        return r.Events.OrderBy(m => Math.Abs(LeftPad + Pixels(m.Time) - x))
            .FirstOrDefault(m => Math.Abs(LeftPad + Pixels(m.Time) - x) <= 6);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Host.Busy) return;
        Focus();
        var r = At(e.Y);
        if (r == null) return;
        var m = Hit(r,e.X);
        Host.Choose(r,m);
        if (e.Button == MouseButtons.Right || (e.X < LeftPad && (e.Y-TopPad)%HeightPerRow >= 60))
        {
            Host.MenuAt(this,e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        int end = LeftPad + Pixels(r.Length);
        if (e.Clicks == 2 && e.X >= LeftPad && e.X < end && m == null)
        {
            int time = Math.Min(r.Length-1,Stamp(e.X));
            BeginInvoke(new Action(() => Host.Add(time)));
            return;
        }
        sizing = Math.Abs(e.X-end) <= 5 && m == null;
        if (!sizing && m == null && e.X >= LeftPad) return;
        dragging = r;
        moving = m;
        offset = m == null ? 0 : e.X - LeftPad - Pixels(m.Time);
        initialY = e.Y;
        Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Host.Busy) return;
        var r = At(e.Y);
        if (dragging != null)
        {
            if (moving != null)
                moving.Time = Math.Min(dragging.Length - moving.Length - 1, Stamp(e.X-offset));
            else if (sizing)
                dragging.Length = Math.Min(3600000,Math.Max(dragging.MinimumLength(),Stamp(e.X)));
            else if (r != null && r != dragging && Math.Abs(e.Y-initialY)>6)
            {
                var rows = Host.Data.Rows;
                int dest = rows.IndexOf(r);
                rows.Remove(dragging);
                rows.Insert(dest,dragging);
            }
            else return;
            changed = true;
            Host.Preview(null);
            Invalidate();
            return;
        }
        var m = r == null ? null : Hit(r,e.X);
        Cursor = m != null || (r != null && Math.Abs(e.X-LeftPad-Pixels(r.Length)) <= 5)
            ? Cursors.SizeWE : e.X < LeftPad ? Cursors.SizeAll : Cursors.Cross;
        if (hover != m)
        {
            hover = m;
            Host.Preview(m);
            Invalidate();
        }
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        hover = null;
        Host.Preview(null);
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (Capture) return;
        dragging = null;
        moving = null;
        if (changed) Host.RefreshEditor(true);
        changed = false;
    }
}

class Overlay : Form
{
    public List<Tuple<Point,Color>> Spots = new List<Tuple<Point,Color>>();
    public string Status;
    public double Progress;
    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = TransparencyKey = Color.Magenta;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08080020;
            return cp;
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (Status != null)
        {
            Theme.Fill(g,Theme.Field,0,0,Width,Height);
            Theme.Label(g,Status,Theme.Bold,Theme.Text,12,6,Width-22);
            Theme.Fill(g,Theme.Line,0,Height-4,Width,4);
            Theme.Fill(g,Theme.Mint,0,Height-4,(int)(Width*Progress),4);
            return;
        }
        foreach (var spot in Spots)
        {
            int x = spot.Item1.X - Left, y = spot.Item1.Y - Top;
            using (var outline = new Pen(Theme.Field,6)) g.DrawEllipse(outline,x-16,y-16,32,32);
            using (var pen = new Pen(spot.Item2,3)) g.DrawEllipse(pen,x-16,y-16,32,32);
            Theme.Fill(g,spot.Item2,x-2,y-2,5,5);
            int tx = x+24+145 > Width ? x-169 : x+24;
            int ty = Math.Max(0,Math.Min(Height-24,y-12));
            Theme.Fill(g,Theme.Field,tx,ty,145,24);
            Theme.Label(g,spot.Item1.X+" , "+spot.Item1.Y,Theme.Bold,spot.Item2,tx+8,ty,135);
        }
    }
}

class Picker : Form
{
    public Point Result { get; private set; }
    public Picker()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen;
        TopMost = true;
        BackColor = Color.Black;
        Opacity = 0.13;
        Cursor = Cursors.Cross;
        KeyDown += (s,e) => {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            if (e.KeyCode == Keys.Enter) Pick();
        };
        bool pressed = false;
        MouseDown += (s,e) => pressed = true;
        MouseUp += (s,e) => {
            if (!pressed) return;
            if (e.Button == MouseButtons.Left) Pick();
            else DialogResult = DialogResult.Cancel;
        };
    }
    void Pick() { Result = Cursor.Position; DialogResult = DialogResult.OK; }
}
