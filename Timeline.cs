using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

class Timeline : Control
{
    public const int LeftPad=172, TopPad=34, HeightPerRow=64;
    public int ScaleX=120;
    public Editor Host;
    readonly Rail horizontal=new Rail(true);
    readonly Rail vertical=new Rail();
    Cycle dragging;
    Marker moving,hover;
    bool sizing,changed;
    int offset,initialY,pointer=-1,hoverRow=-1;
    public Timeline(Editor host)
    {
        Host=host;
        DoubleBuffered=true;
        BackColor=Theme.Bg;
        AccessibleName="Cycle timeline";
        TabStop=true;
        Controls.AddRange(new Control[]{horizontal,vertical});
        horizontal.ValueChanged += (s,e)=>Invalidate();
        vertical.ValueChanged += (s,e)=>Invalidate();
        Resize += (s,e)=>Fit();
    }
    int Pixels(int ms) { return (int)Math.Round(ms*(double)ScaleX/1000.0); }
    int X(int ms) { return LeftPad+8+Pixels(ms)-horizontal.Value; }
    int Stamp(int x)
    {
        int step=(ModifierKeys & Keys.Shift)!=0 ? 1 : Host.Data.Snap;
        return Math.Max(0,(int)Math.Round((x-LeftPad-8+horizontal.Value)*1000.0/ScaleX/step)*step);
    }
    static void SetRange(Rail bar,int extent,int page)
    {
        page=Math.Max(1,page);
        bar.Maximum=Math.Max(0,extent-1);
        bar.LargeChange=page;
        bar.Value=Math.Min(bar.Value,Math.Max(0,extent-page));
        bar.Visible=extent>page;
    }
    public void Fit()
    {
        if(Host==null || Host.Data.Rows.Count==0) return;
        int width=Pixels(Host.Data.Rows.Max(r=>r.Length))+12;
        int height=Host.Data.Rows.Count*HeightPerRow+46;
        int page=Width-LeftPad-8;
        if(height>Height-TopPad-(width>page ? horizontal.Height : 0)) page-=vertical.Width;
        SetRange(horizontal,width,page);
        SetRange(vertical,height,Height-TopPad-(width>page ? horizontal.Height : 0));
        Invalidate();
    }
    static void Scroll(Rail bar,int value)
    {
        bar.Value=Math.Max(0,Math.Min(bar.Maximum-bar.LargeChange+1,value));
    }
    public void Reveal(Cycle row,Marker marker)
    {
        int y=Host.Data.Rows.IndexOf(row)*HeightPerRow;
        if(y<vertical.Value) Scroll(vertical,y);
        else if(y+HeightPerRow>vertical.Value+vertical.LargeChange)
            Scroll(vertical,y+HeightPerRow-vertical.LargeChange);
        if(marker!=null && (X(marker.Time)<LeftPad || X(marker.Time)>Width-32))
            Scroll(horizontal,Pixels(marker.Time)-horizontal.LargeChange/2);
    }
    public void ResetView() { horizontal.Value=vertical.Value=0; }
    public void Zoom(bool more,int pivot)
    {
        pivot=Math.Max(0,pivot-LeftPad-8);
        double time=(horizontal.Value+pivot)/(double)ScaleX;
        ScaleX=Math.Max(30,Math.Min(16000,more ? ScaleX*3/2 : ScaleX*2/3));
        Fit();
        Scroll(horizontal,(int)(time*ScaleX)-pivot);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if((ModifierKeys & Keys.Control)!=0) Zoom(e.Delta>0,e.X);
        else
        {
            Rail bar=(ModifierKeys & Keys.Shift)!=0 || !vertical.Visible ? horizontal : vertical;
            Scroll(bar,bar.Value-e.Delta/2);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        int gap=ScaleX>=9000 ? 10 : ScaleX>=4500 ? 20 : ScaleX>=1600 ? 50 : ScaleX>=700 ? 100 : ScaleX>=350 ? 200 : ScaleX>=145 ? 500 : ScaleX>=65 ? 1000 : 2500;
        int first=(int)(horizontal.Value*1000.0/ScaleX/gap);
        int last=first+(int)(Width*1000.0/ScaleX/gap)+2;
        int minor=Host.Data.Snap;
        if(Pixels(minor)<8) minor*=Math.Max(1,(int)Math.Ceiling(8.0*1000/ScaleX/minor));
        int firstTick=(int)(horizontal.Value*1000.0/ScaleX/minor);
        Theme.Fill(g,Theme.Panel,0,0,Width,TopPad);
        Theme.Label(g,"Cycle",Theme.Small,Theme.Muted,16,5,90);
        Theme.Label(g,Host.Data.Rows.Count.ToString(),Theme.Numeric,Theme.Quiet,LeftPad-39,5,36,true);
        g.SetClip(new Rectangle(LeftPad-1,0,Math.Max(1,Width-LeftPad),Height));
        for(int i=first;i<=last;i++)
        {
            int x=X(i*gap);
            Theme.Label(g,(i*gap/1000.0).ToString("0.##")+"s",Theme.Numeric,Theme.Muted,x+4,1,65);
            Theme.Fill(g,Theme.Quiet,x,24,1,10);
        }
        for(int tick=firstTick;X(tick*minor)<Width;tick++)
            Theme.Fill(g,Theme.Line,X(tick*minor),TopPad-5,1,5);
        g.ResetClip();
        var state=g.Save();
        g.SetClip(new Rectangle(0,TopPad,Width,Math.Max(1,Height-TopPad)));
        for(int i=vertical.Value/HeightPerRow;i<Host.Data.Rows.Count;i++)
        {
            var row=Host.Data.Rows[i];
            int y=TopPad+i*HeightPerRow-vertical.Value, end=X(row.Length);
            if(y>=Height) break;
            bool selected=row==Host.Row;
            var ink=row.Enabled ? Theme.Text : Theme.Quiet;
            Theme.Fill(g,selected ? Theme.Active : hoverRow==i ? Theme.Hover : Theme.Panel,0,y,LeftPad-1,HeightPerRow-1);
            if(selected) Theme.Fill(g,Theme.Mint,0,y,2,HeightPerRow-1);
            for(int j=0;j<6;j++) Theme.Fill(g,Theme.Quiet,14+(j%2)*5,y+26+j/2*5,2,2);
            Theme.Label(g,row.Name,Theme.Bold,ink,33,y+8,105);
            Theme.Label(g,row.Enabled ? Theme.Seconds(row.Length)+"    ×"+row.Repeat : "Disabled",Theme.Small,Theme.Quiet,33,y+30,129);
            Theme.Label(g,"\uE712",Theme.Icon,Theme.Muted,140,y+9,24);
            var clip=g.Save();
            g.IntersectClip(new Rectangle(LeftPad-1,y,Math.Max(1,Width-LeftPad),HeightPerRow-1));
            Theme.Fill(g,row.Enabled ? Theme.Field : Theme.Bg,LeftPad,y,end-LeftPad,HeightPerRow-1);
            for(int tick=firstTick;X(tick*minor)<=Math.Min(Width,end);tick++)
            {
                int x=X(tick*minor);
                Theme.Fill(g,Color.FromArgb(20,Theme.Quiet),x,y,1,HeightPerRow-1);
            }
            for(int tick=first;tick<=last && X(tick*gap)<=end;tick++)
                Theme.Fill(g,Theme.Line,X(tick*gap),y,1,HeightPerRow-1);
            Theme.Fill(g,selected ? Theme.Teal : Theme.Line,end-1,y,1,HeightPerRow-1);
            Theme.Fill(g,Theme.Quiet,end-2,y+22,3,18);
            foreach(var m in row.Events)
            {
                int x=X(m.Time), width=Pixels(m.Length);
                if(x+width<LeftPad-10 || x>Width+10) continue;
                Color color=row.Enabled ? Host.ColorOf(m) : Theme.Quiet;
                bool active=m==Host.Selected || m==hover;
                if(width>5 && m.Kind!=ActionType.Double)
                {
                    int left=Math.Max(LeftPad,x);
                    Theme.Box(g,Color.FromArgb(30,color),Color.FromArgb(115,color),left,y+14,
                        Math.Min(Width,x+width)-left,35);
                    if(width>34) Theme.Label(g,m.Kind==ActionType.Keyboard ? m.Key.ToString() : Theme.Names[(int)m.Kind],
                        Theme.Small,color,x+8,y+19,width-10);
                }
                if(active) Theme.Fill(g,Color.FromArgb(32,color),x-5,y,11,HeightPerRow-1);
                Theme.Fill(g,color,x-1,y+7,2,49);
                Theme.Box(g,color,active ? Theme.Text : color,x-4,y+5,8,6);
                if(m.Kind==ActionType.Double) Theme.Fill(g,color,x+3,y+14,1,42);
                Theme.Fill(g,color,x-3,y+55,6,1);
            }
            if(row.Events.Count==0 && end-LeftPad>220)
                Theme.Label(g,"Double-click to insert",Theme.Small,Theme.Quiet,LeftPad+10,y+19,Math.Min(end,Width)-LeftPad-20,true);
            if(Host.Runner!=null && row==Host.Runner.Row)
                Theme.Fill(g,Theme.Text,X(Host.Runner.Position),y,2,HeightPerRow-1);
            g.Restore(clip);
        }
        int addY=TopPad+Host.Data.Rows.Count*HeightPerRow-vertical.Value;
        Theme.Label(g,"+   Add cycle",Theme.Regular,hoverRow==Host.Data.Rows.Count ? Theme.Mint : Theme.Muted,16,addY+10,134);
        if(addY<Height)
        {
            int lineY=addY+21;
            Theme.Fill(g,Theme.Line,LeftPad,lineY,Width-LeftPad-50,1);
            Theme.Label(g,"\uE8EE",Theme.Icon,Theme.Teal,Width-40,lineY-12,22);
        }
        g.Restore(state);
        if(pointer>=LeftPad && hoverRow>=0 && hoverRow<Host.Data.Rows.Count)
        {
            int stamp=moving!=null ? moving.Time : sizing && dragging!=null ? dragging.Length : hover!=null ? hover.Time : Stamp(pointer);
            int x=X(stamp);
            if(x<LeftPad || x>Width || stamp>Host.Data.Rows[hoverRow].Length) return;
            int pos=Math.Max(LeftPad,Math.Min(Width-96,x-40));
            Theme.Fill(g,Color.FromArgb(155,Theme.Mint),x,TopPad,1,Math.Min(Height,addY)-TopPad);
            Theme.Box(g,Theme.Active,Theme.Teal,pos,3,80,26);
            Theme.Label(g,Theme.Seconds(stamp),Theme.Numeric,Theme.Mint,pos,4,80,true);
        }
    }

    int IndexAt(int y) { return y<TopPad ? -1 : (y-TopPad+vertical.Value)/HeightPerRow; }
    Marker Hit(Cycle r,int x)
    {
        if(x<LeftPad-1) return null;
        return r.Events.OrderBy(m=>Math.Abs(X(m.Time)-x)).FirstOrDefault(m=>Math.Abs(X(m.Time)-x)<=6);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(Host.Busy) return;
        Focus();
        int i=IndexAt(e.Y);
        if(i==Host.Data.Rows.Count && e.X<LeftPad && e.Y-TopPad+vertical.Value-i*HeightPerRow<46)
        { Host.AddRow(); return; }
        if(i<0 || i>=Host.Data.Rows.Count) return;
        var r=Host.Data.Rows[i];
        var m=Hit(r,e.X);
        Host.Choose(r,m);
        if(e.Button==MouseButtons.Right || (e.X>=135 && e.X<LeftPad-1))
        {
            Host.MenuAt(this,e.Location);
            return;
        }
        if(e.Button!=MouseButtons.Left) return;
        int end=X(r.Length);
        if(e.Clicks==2 && e.X>=LeftPad && e.X<end && m==null)
        {
            int time=Math.Min(r.Length-1,Stamp(e.X));
            BeginInvoke(new Action(()=>Host.Add(time)));
            return;
        }
        sizing=Math.Abs(e.X-end)<=5 && m==null && e.X>=LeftPad;
        if(!sizing && m==null && e.X>=LeftPad) return;
        dragging=r;
        moving=m;
        offset=m==null ? 0 : e.X-X(m.Time);
        initialY=e.Y;
        Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(Host.Busy) return;
        pointer=e.X;
        hoverRow=IndexAt(e.Y);
        var r=hoverRow>=0 ? Host.Data.Rows.ElementAtOrDefault(hoverRow) : null;
        if(dragging!=null)
        {
            if(moving!=null) moving.Time=Math.Min(dragging.Length-moving.Length-1,Stamp(e.X-offset));
            else if(sizing) dragging.Length=Math.Min(3600000,Math.Max(dragging.MinimumLength(),Stamp(e.X)));
            else if(r!=null && r!=dragging && Math.Abs(e.Y-initialY)>6)
            {
                var rows=Host.Data.Rows;
                rows.Remove(dragging);
                rows.Insert(hoverRow,dragging);
            }
            else return;
            changed=true;
            Host.Preview(null);
            Invalidate();
            return;
        }
        var m=r==null ? null : Hit(r,e.X);
        Cursor=m!=null || (r!=null && Math.Abs(e.X-X(r.Length))<=5) ? Cursors.SizeWE :
            e.X<LeftPad ? (e.X>=135 || r==null ? Cursors.Hand : Cursors.SizeAll) : Cursors.Cross;
        if(hover!=m) { hover=m; Host.Preview(m); }
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        pointer=hoverRow=-1;
        hover=null;
        Host.Preview(null);
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if(Capture) return;
        dragging=null;
        moving=null;
        sizing=false;
        if(changed) Host.RefreshEditor(true);
        changed=false;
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
