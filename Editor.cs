using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Serialization;

partial class Editor : Form
{
    public Profile Data = new Profile();
    public Cycle Row;
    public Marker Selected;
    public Player Runner;
    public bool Busy { get { return running || picking || touring; } }
    bool picking, dirty, binding;
    Timeline timeline;
    Panel canvas, panel;
    TextBox profiles;
    Amount snap;
    Amount loops;
    CheckBox showAll;
    Label footer,header,summary,keyStatus;
    Command start, shortcuts, newProfile;
    Label snapLabel, mode;
    bool touring;
    EventTable table;
    readonly ToolTip tips=new ToolTip();
    readonly Dictionary<Point,Color> colors=new Dictionary<Point,Color>();
    readonly Overlay preview=new Overlay();
    readonly string folder=Path.Combine(Path.GetDirectoryName(typeof(Editor).Assembly.Location),"TimeLoop Data");
    readonly XmlSerializer serializer=new XmlSerializer(typeof(Profile));
    const int MaxInterval=60000;
    readonly int[] steps={1,5,10,20,25,50,75,100,125,150,200,250,500,1000};

    public Color ColorOf(Marker m)
    {
        if(m.Kind==ActionType.Keyboard) return Color.FromArgb(176,161,199);
        if(m.Follow) return Theme.Muted;
        var point=new Point(m.X,m.Y);
        if(!colors.ContainsKey(point)) colors.Add(point,Theme.Palette(colors.Count));
        return colors[point];
    }
    static void Place(Control parent,Control c,int x,int y,int w,int h)
    {
        c.SetBounds(x,y,w,h);
        parent.Controls.Add(c);
    }
    static Label Caption(Control parent,string text,int x,int y,int w,bool strong=false)
    {
        var c=new Label { Text=text, Font=strong ? Theme.Bold : Theme.Regular, UseMnemonic=false,
            ForeColor=strong ? Theme.Text : Theme.Muted, TextAlign=ContentAlignment.MiddleLeft, AutoEllipsis=true };
        Place(parent,c,x,y,w,26);
        return c;
    }
    static Command Btn(Control parent,string text,int x,int y,int w,Action action,bool primary=false,string icon="")
    {
        var b=new Command { Text=text, Primary=primary, Glyph=icon, AccessibleName=text };
        b.Click+=(s,e)=>action();
        Place(parent,b,x,y,w,30);
        return b;
    }
    static Drop ListBoxAt(Control parent,int x,int y,int w,IEnumerable<string> options)
    {
        var c=new Drop(options);
        Place(parent,c,x,y,w,30);
        return c;
    }
    static TextBox Entry(Control parent,int x,int y,int w,string value,string name)
    {
        var frame=new Well();
        Place(parent,frame,x,y,w,30);
        var input=new TextBox { Text=value, ForeColor=Theme.Text, BackColor=Theme.Field,
            Font=Theme.Regular, BorderStyle=BorderStyle.None, AccessibleName=name, MaxLength=80 };
        Place(frame,input,9,6,w-18,22);
        return input;
    }
    static Amount Number(Control parent,int x,int y,int w,int min,int max,int value,Action<int> update,string name)
    {
        var frame=new Well();
        Place(parent,frame,x,y,w,30);
        var n=new Amount { Minimum=min, Maximum=max, Value=value, BackColor=Theme.Field, MaxLength=8,
            ForeColor=Theme.Text, Font=Theme.Numeric, AccessibleName=name, BorderStyle=BorderStyle.None };
        n.ValueChanged+=(s,e)=>update(n.Value);
        Place(frame,n,9,7,w-38,20);
        for(int i=0;i<2;i++)
        {
            int dir=i==0 ? 1 : -1;
            var step=Btn(frame,"",w-28,1+i*14,24,()=>n.Value+=dir*n.Step,false,i==0 ? "\uE70E" : "\uE70D");
            step.Height=14;
            step.Subtle=true;
            step.TabStop=false;
            step.AccessibleName=(dir==1 ? "Increase " : "Decrease ")+name;
        }
        return n;
    }
    static CheckBox Check(Control p,string label,int x,int y,int width,bool value,Action<bool> update)
    {
        var c=new Switch { Text=label, Checked=value };
        c.CheckedChanged+=(s,e)=>update(c.Checked);
        Place(p,c,x,y,width,30);
        return c;
    }
    static void Rule(Control p,int x,int y,int width,int height=1)
    {
        Place(p,new Panel { BackColor=Theme.Line },x,y,width,height);
    }
    static void PinRight(Control parent,Control child,int gap)
    {
        child.Left=parent.Width-gap-child.Width;
        child.Anchor=AnchorStyles.Top|AnchorStyles.Right;
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark=1;
        DwmSetWindowAttribute(Handle,20,ref dark,sizeof(int));
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int length);

    public Editor()
    {
        Font=Theme.Regular;
        BackColor=Theme.Bg;
        ForeColor=Theme.Text;
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;
        MinimumSize=new Size(992,640);
        ClientSize=new Size(1180,704);
        using(var iconData=typeof(Editor).Assembly.GetManifestResourceStream("TimeLoop.ico"))
            Icon=new Icon(iconData);
        Data.Rows.Add(new Cycle());
        Row=Data.Rows[0];
        var top=new Panel { Dock=DockStyle.Top, Width=ClientSize.Width, Height=54, BackColor=Theme.Panel };
        top.Paint+=(s,e)=>{
            Theme.Logo(e.Graphics,10,10,34);
            Theme.Fill(e.Graphics,Theme.Line,0,top.Height-1,top.Width,1);
        };
        var logo=Caption(top,"TimeLoom",49,9,104,true);
        logo.Font=Theme.Title;
        logo.Height=36;
        Rule(top,147,14,1,26);
        profiles=Entry(top,165,12,193,"Untitled","Profile name");
        profiles.Width-=30;
        var open=Btn(profiles.Parent,"",155,2,33,OpenMenu,false,"\uE70D");
        open.Subtle=true;
        open.Height=26;
        open.AccessibleName="Open saved profile";
        tips.SetToolTip(open,"Open saved profile");
        Btn(top,"Save",366,12,76,SaveProfile,false,"\uE74E").Subtle=true;
        newProfile=Btn(top,"New",444,12,72,NewProfile,false,"\uE8A5");
        newProfile.Subtle=true;
        shortcuts=Btn(top,"Shortcuts",0,12,116,Shortcuts,false,"\uE765");
        PinRight(top,shortcuts,162);
        start=Btn(top,"Start",0,11,132,Toggle,true,"\uE768");
        start.Height=32;
        PinRight(top,start,15);

        var bottom=new Panel { Dock=DockStyle.Bottom, Height=28, Width=ClientSize.Width, BackColor=Theme.Field };
        footer=Caption(bottom,"",15,1,600);
        footer.Font=Theme.Small;
        keyStatus=Caption(bottom,"",0,1,322);
        keyStatus.Font=Theme.Small;
        keyStatus.TextAlign=ContentAlignment.MiddleRight;
        PinRight(bottom,keyStatus,48);
        var help=Btn(bottom,"?",0,2,28,ShowGuide);
        help.Height=24;
        help.Font=Theme.Bold;
        help.AccessibleName="TimeLoom help";
        tips.SetToolTip(help,"Take a tour of the editor");
        PinRight(bottom,help,9);
        panel=new Panel { Dock=DockStyle.Right, Width=284, BackColor=Theme.Panel, AutoScroll=true };
        panel.Paint+=(s,e)=>Theme.Fill(e.Graphics,Theme.Line,0,0,1,panel.Height);
        canvas=new Panel { Dock=DockStyle.Fill };
        var bar=new Panel { Dock=DockStyle.Top, Height=48, Width=ClientSize.Width-panel.Width };
        var title=Caption(bar,"TIMELINE",16,11,84,true);
        title.Font=Theme.Heading;
        title.ForeColor=Theme.Muted;
        Btn(bar,"Action",100,9,83,()=>Add(NextStamp()),false,"\uE710");
        showAll=Check(bar,"Show targets",207,9,143,false,v=>Preview(null));
        snapLabel=Caption(bar,"Snap (ms)",0,11,72);
        PinRight(bar,snapLabel,219);
        var interval=new Well();
        Place(bar,interval,0,9,119,30);
        PinRight(bar,interval,99);
        snap=new Amount { Minimum=1, Maximum=MaxInterval, Value=Data.Snap, MaxLength=5,
            Font=Theme.Numeric, ForeColor=Theme.Text, BackColor=Theme.Field,
            BorderStyle=BorderStyle.None, AccessibleName="Snap interval in milliseconds" };
        Place(interval,snap,10,7,70,20);
        snap.ValueChanged+=(s,e)=>{
            if(binding) return;
            Data.Snap=snap.Value;
            RefreshEditor(true);
        };
        tips.SetToolTip(snap,"Type 1–60,000 ms and press Enter. Default 200 ms.");
        var presets=Btn(interval,"",86,2,30,ShowIntervals,false,"\uE70D");
        presets.Height=26;
        presets.Subtle=true;
        presets.AccessibleName="Snap presets";
        tips.SetToolTip(presets,"Snap presets");
        var minus=Btn(bar,"",0,9,33,()=>Zoom(false),false,"\uE71F");
        var plus=Btn(bar,"",0,9,33,()=>Zoom(true),false,"\uE8A3");
        minus.AccessibleName="Zoom out";
        plus.AccessibleName="Zoom in";
        tips.SetToolTip(minus,"Zoom out");
        tips.SetToolTip(plus,"Zoom in");
        PinRight(bar,minus,50);
        PinRight(bar,plus,16);
        timeline=new Timeline(this) { Dock=DockStyle.Fill };
        table=new EventTable(this) { Dock=DockStyle.Bottom };
        canvas.Controls.AddRange(new Control[]{timeline,table,bar});
        canvas.Resize+=(s,e)=>table.FitRows(canvas.Height);
        var transport=new Panel { Dock=DockStyle.Bottom, Height=50, BackColor=Theme.Panel, Width=ClientSize.Width };
        transport.Paint+=(s,e)=>Theme.Fill(e.Graphics,Theme.Line,0,0,transport.Width,1);
        var playLabel=Caption(transport,"PLAYBACK",16,12,96,true);
        playLabel.Font=Theme.Heading;
        playLabel.ForeColor=Theme.Muted;
        summary=Caption(transport,"",116,12,480);
        summary.Font=Theme.Numeric;
        mode=Caption(transport,"Full loops",0,12,81);
        PinRight(transport,mode,173);
        loops=Number(transport,0,10,106,0,1000000,0,v=>{ if(!binding) { Data.Loops=v; Mark(); } },"Full loops");
        PinRight(transport,loops.Parent,62);
        var forever=Btn(transport,"∞",0,10,41,()=>loops.Value=0);
        forever.Font=Theme.Title;
        forever.AccessibleName="Repeat forever";
        tips.SetToolTip(forever,"Repeat forever (0)");
        PinRight(transport,forever,15);
        Controls.AddRange(new Control[]{canvas,panel,transport,bottom,top});
        Shown+=(s,e)=>{
            RefreshEditor(false);
            footer.Text="Ready";
            try { ImportLocalSettings(); }
            catch (Exception ex)
            {
                if(!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                footer.Text="Could not copy settings from the previous version. "+ex.Message;
            }
            LoadShortcuts();
        };
        FormClosing+=(s,e)=>{
            if(running) Stop();
            if(e.CloseReason==CloseReason.UserClosing && !Discard()) e.Cancel=true;
        };
        FormClosed+=(s,e)=>{
            Unregister();
            preview.Dispose();
            hud.Dispose();
            clock.Dispose();
            tips.Dispose();
        };
        clock.Tick+=OnTick;
    }
    int NextStamp()
    {
        int last=Row.Events.Select(m=>m.Time+m.Length).DefaultIfEmpty(-Data.Snap).Max();
        return Math.Min(3599999,last+Data.Snap);
    }
    void Zoom(bool more) { timeline.Zoom(more,Timeline.LeftPad); }
    public void RevealSelection() { timeline.Reveal(Row,Selected); }
    void Sync()
    {
        long length=Data.Rows.Where(r=>r.Enabled).Sum(r=>(long)r.Length*r.Repeat);
        string count=Data.Loops==0 ? "Repeat forever" : Data.Loops==1 ? "Play once" : Data.Loops+" loops";
        summary.Text=count+"    /    "+(length/1000.0).ToString("0.###")+" s per loop    /    3 s countdown";
        table.Sync();
        timeline.Invalidate();
    }
    void Mark()
    {
        dirty=true;
        footer.Text="Unsaved changes";
        Text="TimeLoom  •  "+currentName+" *";
        Sync();
    }
    public void Choose(Cycle row,Marker m)
    {
        Row=row;
        Selected=m;
        RefreshEditor(false);
    }
    public void RefreshEditor(bool edited)
    {
        if(edited) Mark();
        else { Text="TimeLoom  •  "+currentName+(dirty ? " *" : ""); Sync(); }
        timeline.Fit();
        panel.SuspendLayout();
        panel.AutoScrollPosition=Point.Empty;
        while(panel.Controls.Count>0) panel.Controls[0].Dispose();
        header=Caption(panel,Selected==null ? "CYCLE PROPERTIES" : "ACTION PROPERTIES",16,11,200,true);
        header.Font=Theme.Heading;
        header.ForeColor=Theme.Muted;
        Rule(panel,0,47,panel.Width);
        if(Selected==null) RowPanel();
        else MarkerPanel();
        panel.ResumeLayout();
        Preview(null);
    }
    void RowPanel()
    {
        Cycle r=Row;
        Caption(panel,"Name",16,66,85);
        var title=Entry(panel,104,64,164,r.Name,"Cycle name");
        title.TextChanged+=(s,e)=>{ r.Name=title.Text; Mark(); };
        Caption(panel,"Length (ms)",16,105,86);
        Caption(panel,"Repeats",16,144,86);
        Number(panel,104,103,164,r.MinimumLength(),3600000,r.Length,v=>{
            r.Length=v; Mark(); timeline.Fit();
        },"Cycle length").Step=Data.Snap;
        Number(panel,104,142,164,1,100000,r.Repeat,v=>{ r.Repeat=v; Mark(); },"Cycle repeats");
        Check(panel,"Enabled",104,181,160,r.Enabled,v=>{ r.Enabled=v; Mark(); Preview(null); });
        Rule(panel,16,224,252);
        Caption(panel,"CYCLE TOOLS",16,235,225).Font=Theme.Heading;
        Btn(panel,"Move up",16,271,122,()=>ShiftRow(-1),false,"\uE74A").Enabled=Data.Rows.First()!=r;
        Btn(panel,"Move down",146,271,122,()=>ShiftRow(1),false,"\uE74B").Enabled=Data.Rows.Last()!=r;
        Btn(panel,"Duplicate",16,309,122,Duplicate,false,"\uE8C8");
        Btn(panel,"Delete",146,309,122,DeleteRow,false,"\uE74D").Destructive=true;
    }
    void MarkerPanel()
    {
        var m=Selected;
        var close=Btn(panel,"",238,9,30,()=>Choose(Row,null),false,"\uE711");
        close.Subtle=true;
        close.AccessibleName="Back to cycle";
        Caption(panel,"Type",16,66,86);
        var kind=ListBoxAt(panel,104,64,164,Theme.Names);
        kind.AccessibleName="Action type";
        kind.SelectedIndex=(int)m.Kind;
        kind.SelectionChangeCommitted+=(s,e)=>{
            m.Kind=(ActionType)kind.SelectedIndex;
            m.Time=Math.Min(m.Time,3600000-m.Length-1);
            Row.Length=Math.Max(Row.Length,Row.MinimumLength());
            BeginInvoke(new Action(()=>RefreshEditor(true)));
        };
        Caption(panel,"Time (ms)",16,105,86);
        bool hasDuration=m.Kind==ActionType.Keyboard || m.Kind==ActionType.Drag || m.Kind==ActionType.Hold;
        var stamp=Number(panel,104,103,164,0,Row.Length-m.Length-1,m.Time,v=>{
            m.Time=v; Mark(); RevealSelection();
        },"Action time");
        stamp.Step=Data.Snap;
        if(hasDuration)
        {
            Caption(panel,"Duration (ms)",16,144,87).Font=Theme.Small;
            var duration=Number(panel,104,142,164,1,3600000-m.Time-1,m.Duration,v=>{
                m.Duration=v;
                Row.Length=Math.Max(Row.Length,Row.MinimumLength());
                stamp.Maximum=Row.Length-m.Length-1;
                Mark();
                timeline.Fit();
            },"Action duration");
            stamp.ValueChanged+=(s,e)=>duration.Maximum=3600000-m.Time-1;
        }
        int targetY=hasDuration ? 203 : 164;
        Rule(panel,16,targetY-16,252);
        if(m.Kind==ActionType.Keyboard)
        {
            Caption(panel,"Key",16,targetY+2,86);
            var keys=Enum.GetValues(typeof(Keys)).Cast<Keys>().Where(k=>(int)k>=8 && (int)k<=254)
                .Distinct().OrderBy(k=>k.ToString()).ToArray();
            var key=ListBoxAt(panel,104,targetY,164,keys.Select(k=>k.ToString()));
            key.AccessibleName="Keyboard key";
            key.SelectedItem=m.Key.ToString();
            key.SelectedIndexChanged+=(s,e)=>{ m.Key=keys[key.SelectedIndex]; Mark(); };
        }
        else
        {
            Check(panel,"Follow cursor",104,targetY,164,m.Follow,v=>{ m.Follow=v; RefreshEditor(true); });
            if(!m.Follow) PointField(m,false,targetY+39);
            if(m.Kind==ActionType.Drag) PointField(m,true,targetY+78);
        }
        Rule(panel,16,333,252);
        var remove=Btn(panel,"Delete action",16,348,126,DeleteAction,false,"\uE74D");
        remove.Subtle=true;
        remove.Destructive=true;
    }

    void PointField(Marker marker,bool end,int y)
    {
        Caption(panel,end ? "End" : marker.Kind==ActionType.Drag ? "Start" : "Position",16,y+2,86);
        var p=end ? new Point(marker.EndX,marker.EndY) : new Point(marker.X,marker.Y);
        var pick=Btn(panel,p.X+", "+p.Y,104,y,164,()=>Pick(marker,end),false,"\uE81D");
        pick.Font=Theme.Numeric;
        pick.AccessibleName=end ? "Pick end" : "Pick position";
    }
    ContextMenuStrip MenuFor()
    {
        var menu=new ContextMenuStrip { ShowImageMargin=false, BackColor=Theme.Panel, ForeColor=Theme.Text,
            Font=Theme.Regular, Renderer=new ToolStripProfessionalRenderer(new MenuColors()) };
        menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
        return menu;
    }
    public void MenuAt(Control c,Point p)
    {
        var menu = MenuFor();
        if (Selected != null)
        {
            if (Selected.Kind != ActionType.Keyboard)
                menu.Items.Add("Pick position",null,(s,e) => Pick(Selected,false));
            menu.Items.Add("Delete action",null,(s,e) => DeleteAction());
        }
        else
        {
            menu.Items.Add("Duplicate cycle",null,(s,e) => Duplicate());
            menu.Items.Add(Row.Enabled ? "Disable" : "Enable",null,(s,e) => { Row.Enabled=!Row.Enabled; RefreshEditor(true); });
            menu.Items.Add("Delete cycle",null,(s,e) => DeleteRow());
        }
        menu.Show(c,p);
    }

    public void AddRow()
    {
        Row = new Cycle { Name = "Cycle "+(Data.Rows.Count+1) };
        Data.Rows.Add(Row);
        SelectNew();
    }
    void SelectNew()
    {
        Selected = null;
        RefreshEditor(true);
        RevealSelection();
    }
    void Duplicate()
    {
        var copy = Row.Copy();
        copy.Name += " copy";
        Data.Rows.Insert(Data.Rows.IndexOf(Row)+1,copy);
        Row = copy;
        SelectNew();
    }
    void ShiftRow(int direction)
    {
        int dest = Data.Rows.IndexOf(Row)+direction;
        if (dest < 0 || dest >= Data.Rows.Count) return;
        Data.Rows.Remove(Row);
        Data.Rows.Insert(dest,Row);
        SelectNew();
    }
    void DeleteRow()
    {
        if (Row.Events.Count > 0 && MessageBox.Show(this,"Delete this cycle and its actions?","TimeLoom",
            MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Data.Rows.Remove(Row);
        if (Data.Rows.Count == 0) Data.Rows.Add(new Cycle());
        Row = Data.Rows[0];
        SelectNew();
    }
    void DeleteAction()
    {
        Row.Events.Remove(Selected);
        Selected = null;
        RefreshEditor(true);
    }

    public void Add(int time)
    {
        var m = new Marker { Time = time };
        if (Pick(m,false))
        {
            m.EndX=m.X;
            m.EndY=m.Y;
            Row.Events.Add(m);
            Row.Length=Math.Max(Row.Length,Row.MinimumLength());
            Selected=m;
            RefreshEditor(true);
            RevealSelection();
        }
    }

    bool Pick(Marker marker, bool end)
    {
        picking=true;
        preview.Hide();
        bool picked=false;
        try
        {
            Hide();
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            hud.Bounds=new Rectangle(area.Left+(area.Width-410)/2,area.Top+20,410,40);
            hud.Progress=0;
            hud.Status=(end ? "Pick drag end" : "Pick target")+"    •    Click or Enter to select    /    Esc to cancel";
            hud.Show();
            using (var picker = new Picker())
            {
                if (picker.ShowDialog() == DialogResult.OK)
                {
                    if (end) { marker.EndX=picker.Result.X; marker.EndY=picker.Result.Y; }
                    else { marker.X=picker.Result.X; marker.Y=picker.Result.Y; marker.Follow=false; }
                    picked=true;
                }
            }
        }
        finally
        {
            hud.Hide();
            Show();
            Activate();
            Native.SetForegroundWindow(Handle);
            picking=false;
            RefreshEditor(picked);
        }
        return picked;
    }
    public void Preview(Marker hovered)
    {
        if (Busy || showAll == null || preview.IsDisposed) return;
        preview.Spots.Clear();
        var events = showAll.Checked ? Data.Rows.Where(r=>r.Enabled).SelectMany(r=>r.Events) : Enumerable.Empty<Marker>();
        if (hovered != null) events = events.Concat(new[]{hovered});
        foreach (var m in events.Where(m=>!m.Follow && m.Kind!=ActionType.Keyboard))
        {
            var color = ColorOf(m);
            preview.Spots.Add(Tuple.Create(new Point(m.X,m.Y),color));
            if (m.Kind==ActionType.Drag) preview.Spots.Add(Tuple.Create(new Point(m.EndX,m.EndY),color));
        }
        preview.Spots=preview.Spots.Distinct().ToList();
        if (preview.Spots.Count==0) preview.Hide();
        else
        {
            preview.Bounds = SystemInformation.VirtualScreen;
            if (!preview.Visible) preview.Show(this);
            preview.Invalidate();
        }
    }

    string currentName = "Untitled";
    void ShowIntervals()
    {
        var menu=MenuFor();
        foreach(int ms in steps)
        {
            string label=ms+" ms"+(ms==200 ? "   (default)" : "");
            var item=menu.Items.Add(label,null,(s,e)=>snap.Value=ms);
            if(ms==snap.Value) item.ForeColor=Theme.Mint;
        }
        menu.Show(snap.Parent,new Point(0,snap.Parent.Height));
    }

    void ShowGuide()
    {
        if(Busy) return;
        touring=true;
        preview.Hide();
        try
        {
            using(var guide=new EditorTour(this))
            {
                guide.Add(timeline, new Rectangle(Timeline.LeftPad,0,timeline.Width-Timeline.LeftPad,
                    Timeline.TopPad+Timeline.HeightPerRow), "Place a click",
                    "Double-click an empty track at the time you want. The editor hides so you can click a target on your screen. Press Esc to cancel.");
                guide.Add(snapLabel,snap.Parent,"Set the grid",
                    "Type an interval in milliseconds and press Enter. The default is 200 ms. Drag a marker to snap it to the grid, or hold Shift to move freely. Ctrl + wheel zooms in and out.");
                guide.Add(showAll,showAll,"Check positions",
                    "Hover over a marker to see a ring around its saved position. Markers at the same spot share a color. Turn on Show targets to see all saved positions at once.");
                guide.Add(table,table,"Select an action",
                    "Click a row here to select its marker, even when several markers overlap. Use the up and down arrows to move through actions in time order.");
                guide.Add(panel,new Rectangle(0,0,panel.Width,Math.Min(385,panel.Height)),"Edit the selection",
                    "Select a marker to change its type, time or duration here. Follow cursor clicks wherever the pointer is during playback. For a drag, pick both endpoints. For a key press, choose a key and hold duration.");
                guide.Add(timeline,new Rectangle(0,0,Timeline.LeftPad,timeline.Height),"Arrange cycles",
                    "Click a cycle name to edit its length and repeat count. Add cycle creates a new row. Drag names to reorder rows. Enabled rows play from top to bottom.");
                guide.Add(mode,loops.Parent,"Repeat a sequence",
                    "Full loops counts complete passes. Set it to 1 for a test or 0 to repeat forever. For one click every 50 ms, place it at 0 ms and set the cycle length to 50 ms. Actual timing depends on Windows.");
                guide.Add(profiles.Parent,newProfile,"Save your setup",
                    "Name your profile and click Save or press Ctrl+S. Use the arrow beside the name to open a saved profile. New starts a blank timeline.");
                guide.Add(shortcuts,start,"Start and stop",
                    (registered ? "Press "+toggle+" to start or stop." : "Click Start or set a key in Shortcuts.")+
                    " Focus the target app during the three-second countdown. Switching apps pauses playback. Press "+emergency+" for an emergency stop.");
                guide.Run();
            }
        }
        finally
        {
            touring=false;
            Preview(null);
        }
    }

    void OpenMenu()
    {
        string[] paths;
        try
        {
            paths=Directory.Exists(folder) ? Directory.GetFiles(folder,"*.loop") : new string[0];
        }
        catch (Exception ex)
        {
            if(!(ex is IOException || ex is UnauthorizedAccessException)) throw;
            MessageBox.Show(this,ex.Message,"Open profile");
            return;
        }
        var menu=MenuFor();
        if(paths.Length==0) menu.Items.Add("No saved profiles").Enabled=false;
        foreach(var path in paths.OrderBy(p=>p))
        {
            string name=Path.GetFileNameWithoutExtension(path);
            menu.Items.Add(name.Replace("&","&&"),null,(s,e)=>OpenProfile(path));
        }
        menu.Show(profiles.Parent,new Point(0,profiles.Parent.Height));
    }
    bool Discard()
    {
        return !dirty || MessageBox.Show(this,"Discard unsaved changes to "+currentName+"?","TimeLoom",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void NewProfile()
    {
        if (!Discard()) return;
        var data = new Profile();
        data.Rows.Add(new Cycle());
        LoadData(data,"Untitled");
    }
    void LoadData(Profile data,string name)
    {
        Data=data;
        currentName=name;
        footer.Text="Ready";
        profiles.Text=name;
        binding=true;
        snap.Value=data.Snap;
        loops.Value=data.Loops;
        binding=false;
        dirty=false;
        timeline.ResetView();
        colors.Clear();
        Choose(data.Rows[0],null);
    }
    string ProfilePath()
    {
        string name=profiles.Text.Trim();
        if (name.Length==0 || name.Length>80 || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new InvalidOperationException("Enter a valid profile name beside Save.");
        return Path.Combine(folder,name+".loop");
    }
    void OpenProfile(string path)
    {
        try
        {
            if (!File.Exists(path)) throw new IOException("Choose a saved profile first.");
            Profile data;
            using (var file=File.OpenRead(path)) data=(Profile)serializer.Deserialize(file);
            if (data.Rows.Count==0 || data.Snap<1 || data.Snap>MaxInterval || data.Loops<0 || data.Loops>1000000 ||
                data.Rows.Any(r=>r.Length<r.MinimumLength() || r.Length>3600000 || r.Repeat<1 || r.Repeat>100000 ||
                    r.Events.Any(m=>m.Time<0 || m.Time>=r.Length || m.Duration<1 || m.Duration>=3600000)))
                throw new IOException("This profile contains invalid timing values.");
            if (Discard()) LoadData(data,Path.GetFileNameWithoutExtension(path));
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Open profile"); }
    }
    static void CommitNumbers(Control root)
    {
        foreach(Control c in root.Controls)
        {
            if(c is Amount) ((Amount)c).Commit();
            else if(c.HasChildren) CommitNumbers(c);
        }
    }
    void SaveProfile()
    {
        try
        {
            CommitNumbers(this);
            string path=ProfilePath();
            if (File.Exists(path) && MessageBox.Show(this,"Replace saved profile “"+profiles.Text+"”?","TimeLoom",
                MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            WritePortableFile(path,temp=>{
                using(var file=File.Create(temp)) serializer.Serialize(file,Data);
            });
            dirty=false;
            currentName=Path.GetFileNameWithoutExtension(path);
            profiles.Text=currentName;
            RefreshEditor(false);
            footer.Text="Saved "+currentName;
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Save profile"); }
    }

    void ImportLocalSettings()
    {
        if(Directory.Exists(folder)) return;
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(string.IsNullOrEmpty(local)) return;
        var previous=Path.Combine(local,"TimeLoop");
        if(!Directory.Exists(previous)) return;
        var profiles=Directory.GetFiles(previous,"*.loop");
        var shortcuts=Path.Combine(previous,"shortcuts.txt");
        var files=File.Exists(shortcuts) ? profiles.Concat(new[]{shortcuts}).ToArray() : profiles;
        if(files.Length==0) return;

        string staging=folder+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(staging);
        try
        {
            foreach(var file in files) File.Copy(file,Path.Combine(staging,Path.GetFileName(file)));
            try { Directory.Move(staging,folder); }
            catch(IOException) { if(!Directory.Exists(folder)) throw; }
        }
        finally
        {
            if(Directory.Exists(staging))
            {
                foreach(var file in Directory.GetFiles(staging)) File.Delete(file);
                Directory.Delete(staging);
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    static extern bool MoveFileEx(string existingPath,string newPath,uint flags);

    void WritePortableFile(string path,Action<string> write)
    {
        Directory.CreateDirectory(folder);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            write(temp);
            const uint replaceExisting=1;
            const uint writeThrough=8;
            if(!MoveFileEx(temp,path,replaceExisting|writeThrough))
                throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (!Busy && key==(Keys.Control|Keys.S)) { SaveProfile(); return true; }
        if (!Busy && key==Keys.Escape && Selected!=null) { Choose(Row,null); return true; }
        if (!Busy && key==Keys.Delete && (timeline.Focused || table.Focused) && Selected!=null) { DeleteAction(); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
}
