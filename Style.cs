using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class Theme
{
    public static Color Bg = Hex("1B2228"), Panel = Hex("232A30"), Field = Hex("171E24"),
        Line = Hex("38434C"), Mint = Hex("61ED68"), Text = Hex("EEF3F1"), Muted = Hex("B3C1BF"),
        Teal = Hex("68A18F"), Quiet = Hex("93A6AE"), Hover = Hex("33414B"), Active = Hex("253E36"),
        Danger = Hex("FF999C"), Rail = Hex("29333C");
    static Color Hex(string hex) { return ColorTranslator.FromHtml("#" + hex); }
    static Font Face(string name,int size) { return new Font(name,size,FontStyle.Regular,GraphicsUnit.Pixel); }
    public static Font Regular = Face("Segoe UI",14), Bold = Face("Segoe UI Semibold",14),
        Small = Face("Segoe UI",12), Heading = Face("Segoe UI Semibold",18), Title = Face("Segoe UI Semibold",23),
        Mono = Face("Consolas",14), Icon = Face("Segoe MDL2 Assets",15), LargeIcon = Face("Segoe MDL2 Assets",22);
    public static readonly string[] Names = { "Left click", "Right click", "Middle click", "Double click", "Hold left", "Move cursor", "Drag", "Keyboard" };
    public static string Seconds(int ms) { return (ms/1000.0).ToString("0.###")+" s"; }
    public static void Fill(Graphics g, Color color, int x, int y, int w, int h)
    {
        if(w<=0 || h<=0) return;
        using (var b = new SolidBrush(color)) g.FillRectangle(b, x,y,w,h);
    }
    public static void Round(Graphics g,Color fill,Color edge,int x,int y,int w,int h,int radius=6)
    {
        if(w<2 || h<2) return;
        int d=Math.Min(Math.Min(w-1,h-1),radius*2);
        var previous=g.SmoothingMode;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=new GraphicsPath())
        using(var b=new SolidBrush(fill))
        using(var p=new Pen(edge))
        {
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+w-d-1,y,d,d,270,90);
            path.AddArc(x+w-d-1,y+h-d-1,d,d,0,90);
            path.AddArc(x,y+h-d-1,d,d,90,90);
            path.CloseFigure();
            g.FillPath(b,path);
            g.DrawPath(p,path);
        }
        g.SmoothingMode=previous;
    }
    public static void Label(Graphics g,string text,Font font,Color color,int x,int y,int width,bool center=false)
    {
        if(width<2) return;
        TextRenderer.DrawText(g,text,font,new Rectangle(x,y,width,24),color,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping |
            (center ? TextFormatFlags.HorizontalCenter : 0));
    }
    public static void Logo(Graphics g,float x,float y,float scale)
    {
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(scale,scale);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=new Pen(Mint,3.8f))
        {
            p.StartCap=p.EndCap=LineCap.Round;
            g.DrawBezier(p,17,14,9,0,2,6,2,14);
            g.DrawBezier(p,2,14,2,23,10,27,17,14);
            g.DrawBezier(p,17,14,25,0,32,6,32,14);
            g.DrawBezier(p,32,14,32,22,25,26,20,19);
        }
        g.Restore(state);
    }
    static readonly Color[] Colors = { Hex("65DAC6"), Hex("79C8E7"), Hex("FFBA77"), Hex("CAABFF"),
        Hex("FF899E"), Hex("CBDF7B"), Hex("ECDB81"), Hex("8DA9FF") };
    public static Color Palette(int i) { return Colors[i%Colors.Length]; }
}


class Command : Button
{
    public string Glyph="", Hint="";
    public bool Primary, Subtle, Destructive;
    bool hover, down;
    public Command()
    {
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        Cursor=Cursors.Hand;
        DoubleBuffered=true;
        Font=Theme.Bold;
    }
    protected override void OnMouseEnter(EventArgs e) { hover=true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover=down=false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down=true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down=false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(Parent.BackColor);
        var fill=Primary ? (down ? Theme.Teal : hover ? Color.FromArgb(141,250,146) : Theme.Mint)
            : down ? Theme.Field : hover ? Theme.Hover : Subtle ? Parent.BackColor : Theme.Rail;
        var edge=Focused && ShowFocusCues ? Theme.Text : Primary || Subtle ? fill : Theme.Line;
        Theme.Round(g,fill,edge,0,0,Width,Height,7);
        var ink=!Enabled ? Theme.Quiet : Primary ? Theme.Field : Destructive ? Theme.Danger : Theme.Text;
        int length=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width;
        int icon=Glyph.Length==0 ? 0 : Text.Length==0 ? 16 : 24;
        int x=Math.Max(6,(Width-length-icon-(Hint.Length>0 ? 43 : 0))/2);
        int y=(Height-24)/2;
        if(icon!=0) Theme.Label(g,Glyph,Theme.Icon,ink,x,y,18);
        Theme.Label(g,Text,Font,ink,x+icon,y,Width-x-icon-5);
        if(Hint.Length>0)
        {
            Theme.Round(g,Color.FromArgb(35,0,0,0),Color.FromArgb(60,0,0,0),Width-47,y+1,32,22,4);
            Theme.Label(g,Hint,Theme.Small,ink,Width-47,y,32,true);
        }
    }
}

class Well : Panel
{
    public Well() { DoubleBuffered=true; BackColor=Theme.Field; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        Theme.Round(e.Graphics,Theme.Field,ContainsFocus ? Theme.Mint : Theme.Line,0,0,Width,Height);
    }
    protected override void OnEnter(EventArgs e) { base.OnEnter(e); Invalidate(); }
    protected override void OnLeave(EventArgs e) { base.OnLeave(e); Invalidate(); }
}

class Switch : CheckBox
{
    public Switch() { Cursor=Cursors.Hand; DoubleBuffered=true; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(Parent.BackColor);
        int y=(Height-18)/2;
        Color fill=Checked ? Theme.Mint : Theme.Line;
        Theme.Round(g,fill,Focused && ShowFocusCues ? Theme.Text : fill,0,y,32,18,9);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var b=new SolidBrush(Checked ? Theme.Field : Theme.Muted)) g.FillEllipse(b,Checked ? 17 : 3,y+3,12,12);
        Theme.Label(g,Text,Theme.Regular,Theme.Text,41,y-3,Width-41);
    }
}

class Drop : Command
{
    readonly List<string> options;
    int index=-1;
    public event EventHandler SelectedIndexChanged;
    public event EventHandler SelectionChangeCommitted;
    public int SelectedIndex
    {
        get { return index; }
        set
        {
            if(value==index || value<0 || value>=options.Count) return;
            index=value;
            Text=options[value];
            Invalidate();
            if(SelectedIndexChanged!=null) SelectedIndexChanged(this,EventArgs.Empty);
        }
    }
    public string SelectedItem
    {
        get { return Text; }
        set { SelectedIndex=options.IndexOf(value); }
    }
    public Drop(IEnumerable<string> choices)
    {
        options=choices.ToList();
        Font=Theme.Regular;
    }
    void Commit(int value)
    {
        if(value<0 || value>=options.Count || value==index) return;
        SelectedIndex=value;
        if(SelectionChangeCommitted!=null) SelectionChangeCommitted(this,EventArgs.Empty);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Up || key==Keys.Down)
        {
            Commit(index+(key==Keys.Up ? -1 : 1));
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(Parent.BackColor);
        Theme.Round(g,Theme.Field,Focused ? Theme.Mint : Theme.Line,0,0,Width,Height);
        Theme.Label(g,Text,Theme.Regular,Theme.Text,11,(Height-24)/2,Width-38);
        Theme.Label(g,"\uE70D",Theme.Icon,Theme.Muted,Width-26,(Height-24)/2,20);
    }
    protected override void OnClick(EventArgs e)
    {
        var list=new ListBox { Font=Font, BackColor=Theme.Field, ForeColor=Theme.Text,
            BorderStyle=BorderStyle.None, DrawMode=DrawMode.OwnerDrawFixed, ItemHeight=30,
            Size=new Size(Width,Math.Min(10,options.Count)*30), IntegralHeight=false };
        list.Items.AddRange(options.ToArray());
        list.SelectedIndex=index;
        list.DrawItem+=(sender,args)=>{
            if(args.Index<0) return;
            var rect=args.Bounds;
            bool selected=(args.State & DrawItemState.Selected)!=0;
            Theme.Fill(args.Graphics,selected ? Theme.Active : Theme.Field,0,rect.Y,rect.Width,rect.Height);
            Theme.Label(args.Graphics,options[args.Index],Theme.Regular,selected ? Theme.Mint : Theme.Text,10,rect.Y+3,rect.Width-13);
        };
        var popup=new ToolStripDropDown { Padding=Padding.Empty, AutoClose=true, BackColor=Theme.Line };
        popup.Items.Add(new ToolStripControlHost(list) { Padding=Padding.Empty, Margin=new Padding(1), AutoSize=false, Size=list.Size });
        list.MouseClick+=(s,args)=>{
            int i=list.IndexFromPoint(args.Location);
            if(i>=0) { popup.Close(); Commit(i); }
        };
        list.KeyDown+=(s,args)=>{
            if(args.KeyCode==Keys.Enter) { int i=list.SelectedIndex; popup.Close(); Commit(i); args.Handled=true; }
            if(args.KeyCode==Keys.Escape) popup.Close();
        };
        popup.Closed+=(s,args)=>BeginInvoke(new Action(popup.Dispose));
        popup.Show(this,new Point(0,Height));
        list.Focus();
    }
}

class MenuColors : ProfessionalColorTable
{
    public override Color MenuItemSelected { get { return Theme.Hover; } }
    public override Color MenuItemBorder { get { return Theme.Hover; } }
    public override Color MenuBorder { get { return Theme.Line; } }
    public override Color ToolStripDropDownBackground { get { return Theme.Panel; } }
}

class Amount : TextBox
{
    int current;
    public int Minimum,Maximum,Step=1;
    public event EventHandler ValueChanged;
    public int Value
    {
        get { return current; }
        set
        {
            int old=current;
            current=Math.Max(Minimum,Math.Min(Maximum,value));
            Text=current.ToString();
            if(current!=old && ValueChanged!=null) ValueChanged(this,EventArgs.Empty);
        }
    }
    public void Commit()
    {
        int n;
        Value=int.TryParse(Text,out n) ? n : current;
    }
    protected override void OnLeave(EventArgs e) { Commit(); base.OnLeave(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Up || e.KeyCode==Keys.Down)
        {
            Commit();
            if(e.KeyCode!=Keys.Enter) Value+=e.KeyCode==Keys.Up ? Step : -Step;
            SelectAll();
            e.SuppressKeyPress=true;
        }
        base.OnKeyDown(e);
    }
}

class Rail : Control
{
    readonly bool horizontal;
    int position, grab=-1;
    public int Maximum,LargeChange=1;
    public event EventHandler ValueChanged;
    int Extent { get { return Math.Max(1,horizontal ? Width : Height); } }
    int Range { get { return Math.Max(0,Maximum-LargeChange+1); } }
    int Thumb { get { return Math.Min(Extent,Math.Max(26,(int)(Extent*(double)LargeChange/Math.Max(1,Maximum+1)))); } }
    int Start { get { return (int)Math.Round((Extent-Thumb)*(double)position/Math.Max(1,Range)); } }
    public int Value
    {
        get { return position; }
        set
        {
            int before=position;
            position=Math.Max(0,Math.Min(Range,value));
            Invalidate();
            if(before!=position && ValueChanged!=null) ValueChanged(this,EventArgs.Empty);
        }
    }
    public Rail(bool across=false)
    {
        horizontal=across;
        Dock=across ? DockStyle.Bottom : DockStyle.Right;
        Width=Height=12;
        BackColor=Theme.Bg;
        DoubleBuffered=true;
        ResizeRedraw=true;
        TabStop=false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Color fill=Capture ? Theme.Teal : Theme.Quiet;
        if(horizontal) Theme.Round(e.Graphics,fill,fill,Start,4,Thumb,4,2);
        else Theme.Round(e.Graphics,fill,fill,4,Start,4,Thumb,2);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        int p=horizontal ? e.X : e.Y;
        if(p<Start || p>Start+Thumb) Value+=p<Start ? -LargeChange : LargeChange;
        else { grab=p-Start; Capture=true; Invalidate(); }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(grab<0 || !Capture) return;
        int p=horizontal ? e.X : e.Y;
        Value=(int)Math.Round((p-grab)*(double)Range/Math.Max(1,Extent-Thumb));
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if(!Capture) { grab=-1; Invalidate(); }
    }
}

class EventTable : Control
{
    readonly Editor host;
    readonly Rail scroll=new Rail();
    const int TopY=74, RowHeight=36;
    int hovered=-1;
    Marker[] items=new Marker[0];
    public EventTable(Editor editor)
    {
        host=editor;
        DoubleBuffered=true;
        BackColor=Theme.Panel;
        AccessibleName="Actions in selected cycle";
        TabStop=true;
        scroll.ValueChanged+=(s,e)=>Invalidate();
        Controls.Add(scroll);
        Resize+=(s,e)=>Sync();
    }
    public void Sync()
    {
        if(host.Row==null) return;
        items=host.Row.Events.OrderBy(m=>m.Time).ToArray();
        int page=Math.Max(1,(Height-TopY)/RowHeight);
        scroll.Maximum=Math.Max(0,items.Length-1);
        scroll.LargeChange=page;
        scroll.Visible=items.Length>page;
        int selected=Array.IndexOf(items,host.Selected);
        if(selected>=0 && (selected<scroll.Value || selected>=scroll.Value+page)) scroll.Value=selected;
        scroll.Value=Math.Min(scroll.Value,Math.Max(0,items.Length-page));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;
        Theme.Fill(g,Theme.Line,0,0,Width,1);
        Theme.Label(g,"Actions",Theme.Heading,Theme.Text,18,10,90);
        Theme.Label(g,host.Row.Name+"   /   "+items.Length,Theme.Regular,Theme.Muted,104,11,Width-130);
        int[] columns={20,Width/5,Width*43/100,Width*76/100,Width-20};
        string[] labels={"Time","Action","Target","Duration"};
        Theme.Fill(g,Theme.Bg,0,42,Width,32);
        for(int j=0;j<4;j++) Theme.Label(g,labels[j],Theme.Small,Theme.Muted,columns[j],46,columns[j+1]-columns[j]);
        if(items.Length==0)
        {
            Theme.Label(g,"No actions in this cycle",Theme.Regular,Theme.Quiet,
                8,TopY+Math.Max(4,(Height-TopY-24)/2),Width-16,true);
            return;
        }
        for(int i=scroll.Value;i<items.Length;i++)
        {
            int y=TopY+(i-scroll.Value)*RowHeight;
            if(y>=Height) break;
            var m=items[i];
            if(host.Selected==m || hovered==i)
                Theme.Fill(g,host.Selected==m ? Theme.Active : Theme.Hover,0,y,Width,RowHeight);
            Theme.Fill(g,Theme.Line,0,y+RowHeight-1,Width,1);
            Color tint=host.ColorOf(m);
            Theme.Round(g,tint,tint,20,y+13,9,9,4);
            Theme.Label(g,(m.Time/1000.0).ToString("0.000")+" s",Theme.Mono,Theme.Text,39,y+6,columns[1]-42);
            Theme.Label(g,Theme.Names[(int)m.Kind],Theme.Bold,Theme.Text,columns[1],y+6,columns[2]-columns[1]);
            string target=m.Kind==ActionType.Keyboard ? m.Key.ToString() : m.Follow ? "Cursor" : m.X+", "+m.Y;
            if(m.Kind==ActionType.Drag) target+=" → "+m.EndX+", "+m.EndY;
            Theme.Label(g,target,Theme.Regular,Theme.Muted,columns[2],y+6,columns[3]-columns[2]-6);
            Theme.Label(g,m.Length==0 ? "—" : m.Length+" ms",Theme.Regular,Theme.Muted,columns[3],y+6,columns[4]-columns[3]);
        }
    }
    void SelectItem(int i)
    {
        if(i<0 || i>=items.Length) return;
        host.Choose(host.Row,items[i]);
        host.RevealSelection();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if(e.Y<TopY) return;
        int i=scroll.Value+(e.Y-TopY)/RowHeight;
        if(i>=items.Length) return;
        SelectItem(i);
        if(e.Button==MouseButtons.Right) host.MenuAt(this,e.Location);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i=e.Y<TopY ? -1 : scroll.Value+(e.Y-TopY)/RowHeight;
        if(i==hovered) return;
        hovered=i;
        host.Preview(i>=0 && i<items.Length ? items[i] : null);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { hovered=-1; host.Preview(null); Invalidate(); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll.Value=Math.Max(0,Math.Min(items.Length-scroll.LargeChange,scroll.Value-Math.Sign(e.Delta)*3));
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Down || key==Keys.Up)
        {
            SelectItem(Math.Max(0,Array.IndexOf(items,host.Selected)+(key==Keys.Down ? 1 : -1)));
            return true;
        }
        return base.ProcessCmdKey(ref msg,key);
    }
}
