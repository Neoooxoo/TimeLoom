using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class Theme
{
    public static Color Bg = Hex("1B1F23"), Panel = Hex("22272B"), Field = Hex("15191C"),
        Line = Hex("383F44"), Mint = Hex("8AC5AA"), Text = Hex("E0E5E5"), Muted = Hex("AFBABC"),
        Teal = Hex("68A18F"), Quiet = Hex("93A0A5"), Hover = Hex("343C42"), Active = Hex("293A37"),
        Danger = Hex("DE9891"), Rail = Hex("2A3035");
    static Color Hex(string hex) { return ColorTranslator.FromHtml("#" + hex); }
    static Font Face(string name,int size) { return new Font(name,size,FontStyle.Regular,GraphicsUnit.Pixel); }
    static Font Display(int size)
    {
        return new Font("Comic Sans MS",size,FontStyle.Bold,GraphicsUnit.Pixel);
    }
    public static Font Regular = Face("Comic Sans MS",13), Bold = Display(13),
        Small = Face("Comic Sans MS",12), Heading = Display(12), Title = Display(17),
        Numeric = Face("Comic Sans MS",12), Icon = Face("Segoe MDL2 Assets",13);
    public static readonly string[] Names = { "Left click", "Right click", "Middle click", "Double click", "Hold left", "Move cursor", "Drag", "Keyboard" };
    public static string Seconds(int ms) { return (ms/1000.0).ToString("0.###")+" s"; }
    public static void Fill(Graphics g, Color color, int x, int y, int w, int h)
    {
        if(w<=0 || h<=0) return;
        using (var b = new SolidBrush(color)) g.FillRectangle(b, x,y,w,h);
    }
    public static void Box(Graphics g,Color fill,Color edge,int x,int y,int w,int h)
    {
        if(w<2 || h<2) return;
        Fill(g,fill,x,y,w,h);
        if(fill!=edge)
            using(var pen=new Pen(edge)) g.DrawRectangle(pen,x,y,w-1,h-1);
    }
    public static void Label(Graphics g,string text,Font font,Color color,int x,int y,int width,bool center=false)
    {
        if(width<2) return;
        TextRenderer.DrawText(g,text,font,new Rectangle(x,y,width,24),color,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping |
            (center ? TextFormatFlags.HorizontalCenter : 0));
    }
    public static void Logo(Graphics g,float x,float y,float size,bool compact=false)
    {
        var state=g.Save();
        g.TranslateTransform(x+size/2,y+size/2);
        g.ScaleTransform(size/256f,size/256f);
        g.RotateTransform(-8);
        g.TranslateTransform(-128,-128);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float width=compact ? 33 : 29;
        using(var under=new GraphicsPath())
        using(var over=new GraphicsPath())
        using(var rear=new LinearGradientBrush(new Point(8,0),new Point(248,0),Color.Black,Color.White))
        using(var front=new LinearGradientBrush(new Point(8,0),new Point(248,0),Color.Black,Color.White))
        {
            // Both halves meet at vertical tangents at the outside of each loop.
            under.AddBezier(33,128,33,99,49,80,73,80);
            under.AddBezier(73,80,111,80,145,176,183,176);
            under.AddBezier(183,176,207,176,223,157,223,128);
            over.AddBezier(33,128,33,157,49,176,73,176);
            over.AddBezier(73,176,111,176,145,80,183,80);
            over.AddBezier(183,80,207,80,223,99,223,128);

            var left=Hex("58DBB4");
            var right=Hex("53D8CF");
            rear.InterpolationColors=new ColorBlend {
                Positions=new[]{0f,.12f,.29f,.49f,.65f,.87f,1f},
                Colors=new[]{left,left,Hex("39B792"),Hex("125054"),Hex("258B99"),right,right}
            };
            front.InterpolationColors=new ColorBlend {
                Positions=new[]{0f,.12f,.32f,.57f,.75f,.88f,1f},
                Colors=new[]{left,left,Hex("85F5B1"),Hex("B7FFCF"),Hex("87F4D6"),right,right}
            };
            using(var backPen=new Pen(rear,width))
            using(var topPen=new Pen(front,width))
            {
                g.DrawPath(backPen,under);
                topPen.StartCap=topPen.EndCap=LineCap.Round;
                g.DrawPath(topPen,over);
            }
        }
        g.Restore(state);
    }
    static readonly Color[] Colors = { Hex("7FB8AC"), Hex("83A9CA"), Hex("D2AB7F"), Hex("ACA0C2"),
        Hex("CD8B8C"), Hex("ADBD87"), Hex("C4B889"), Hex("909CC8") };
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
        var fill=down ? Theme.Field : hover ? Theme.Hover : Subtle ? Parent.BackColor : Theme.Rail;
        if(Primary) fill=down ? Theme.Active : hover ? Color.FromArgb(54,85,73) : Color.FromArgb(40,64,55);
        var edge=Focused && ShowFocusCues ? Theme.Text : Primary ? Theme.Teal : Subtle ? fill : Theme.Line;
        Theme.Box(g,fill,edge,0,0,Width,Height);
        var ink=!Enabled ? Theme.Quiet : Primary ? Theme.Mint : Destructive && hover ? Theme.Danger : Theme.Text;
        int length=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width;
        int icon=Glyph.Length==0 ? 0 : Text.Length==0 ? 14 : 21;
        int x=Math.Max(4,(Width-length-icon-(Hint.Length>0 ? 43 : 0))/2);
        int y=(Height-24)/2;
        if(icon!=0) Theme.Label(g,Glyph,Theme.Icon,Primary || hover ? ink : Theme.Muted,x,y,16);
        Theme.Label(g,Text,Font,ink,x+icon,y,Width-x-icon-5);
        if(Hint.Length>0)
        {
            Theme.Fill(g,Theme.Teal,Width-41,y+5,1,14);
            Theme.Label(g,Hint,Theme.Numeric,ink,Width-40,y,39,true);
        }
    }
}

class Well : Panel
{
    public Well() { DoubleBuffered=true; BackColor=Theme.Field; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        Theme.Box(e.Graphics,Theme.Field,ContainsFocus ? Theme.Mint : Theme.Line,0,0,Width,Height);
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
        int y=(Height-14)/2;
        Color edge=Focused && ShowFocusCues ? Theme.Text : Checked ? Theme.Teal : Theme.Quiet;
        Theme.Box(g,Checked ? Theme.Active : Theme.Field,edge,1,y,14,14);
        if(Checked) Theme.Label(g,"\uE73E",Theme.Icon,Theme.Mint,1,y-5,14,true);
        Theme.Label(g,Text,Theme.Regular,Theme.Text,23,y-5,Width-23);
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
        Theme.Box(g,Theme.Field,Focused ? Theme.Mint : Theme.Line,0,0,Width,Height);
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
        if(horizontal) Theme.Fill(e.Graphics,fill,Start,4,Thumb,4);
        else Theme.Fill(e.Graphics,fill,4,Start,4,Thumb);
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
    const int TopY=62, RowHeight=30;
    public void FitRows(int available)
    {
        int rows=(int)Math.Round((available/3.0-TopY)/RowHeight);
        Height=TopY+Math.Max(3,Math.Min(7,rows))*RowHeight;
    }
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
        Theme.Label(g,"ACTIONS",Theme.Heading,Theme.Muted,16,5,72);
        Theme.Label(g,host.Row.Name+"    ·    "+items.Length+(items.Length==1 ? " action" : " actions"),Theme.Regular,Theme.Text,94,5,Width-110);
        int[] columns={16,Timeline.LeftPad+8,Width*44/100,Width*79/100,Width-20};
        string[] labels={"Time","Action","Target","Duration"};
        Theme.Fill(g,Theme.Bg,0,34,Width,28);
        for(int j=0;j<4;j++) Theme.Label(g,labels[j],Theme.Small,Theme.Muted,columns[j],36,columns[j+1]-columns[j]);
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
            Theme.Fill(g,tint,16,y+9,3,12);
            Theme.Label(g,(m.Time/1000.0).ToString("0.000")+" s",Theme.Numeric,Theme.Text,30,y+3,columns[1]-34);
            Theme.Label(g,Theme.Names[(int)m.Kind],Theme.Regular,Theme.Text,columns[1],y+3,columns[2]-columns[1]);
            string target=m.Kind==ActionType.Keyboard ? m.Key.ToString() : m.Follow ? "Cursor" : m.X+", "+m.Y;
            if(m.Kind==ActionType.Drag) target+=" → "+m.EndX+", "+m.EndY;
            Theme.Label(g,target,Theme.Numeric,Theme.Muted,columns[2],y+3,columns[3]-columns[2]-6);
            Theme.Label(g,m.Length==0 ? "—" : m.Length+" ms",Theme.Numeric,Theme.Muted,columns[3],y+3,columns[4]-columns[3]);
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
