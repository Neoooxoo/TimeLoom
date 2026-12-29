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
    public bool Busy { get { return running || picking; } }
    bool picking, dirty, binding;
    Timeline timeline;
    Panel canvas, panel;
    TextBox profiles;
    Drop snap;
    Amount loops;
    CheckBox showAll;
    Label footer,header,summary;
    Command start;
    EventTable table;
    readonly ToolTip tips=new ToolTip();
    readonly Dictionary<Point,Color> colors=new Dictionary<Point,Color>();
    readonly Overlay preview=new Overlay();
    readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TimeLoop");
    readonly XmlSerializer serializer=new XmlSerializer(typeof(Profile));
    readonly int[] steps={1,10,50,100,200,500,1000};

    public Color ColorOf(Marker m)
    {
        if(m.Kind==ActionType.Keyboard) return Color.FromArgb(202,171,255);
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
        Place(parent,b,x,y,w,36);
        return b;
    }
    static Drop ListBoxAt(Control parent,int x,int y,int w,IEnumerable<string> options)
    {
        var c=new Drop(options);
        Place(parent,c,x,y,w,32);
        return c;
    }
    static TextBox Entry(Control parent,int x,int y,int w,string value,string name)
    {
        var frame=new Well();
        Place(parent,frame,x,y,w,36);
        var input=new TextBox { Text=value, ForeColor=Theme.Text, BackColor=Theme.Field,
            Font=Theme.Regular, BorderStyle=BorderStyle.None, AccessibleName=name, MaxLength=80 };
        Place(frame,input,11,8,w-22,22);
        return input;
    }
    static Amount Number(Control parent,int x,int y,int w,int min,int max,int value,Action<int> update,string name)
    {
        var frame=new Well();
        Place(parent,frame,x,y,w,36);
        var n=new Amount { Minimum=min, Maximum=max, Value=value, BackColor=Theme.Field, MaxLength=8,
            ForeColor=Theme.Text, Font=Theme.Mono, AccessibleName=name, BorderStyle=BorderStyle.None };
        n.ValueChanged+=(s,e)=>update(n.Value);
        Place(frame,n,10,10,w-40,20);
        for(int i=0;i<2;i++)
        {
            int dir=i==0 ? 1 : -1;
            var step=Btn(frame,"",w-28,2+i*16,24,()=>n.Value+=dir*n.Step,false,i==0 ? "\uE70E" : "\uE70D");
            step.Height=16;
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
        ClientSize=new Size(1250,788);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Data.Rows.Add(new Cycle());
        Row=Data.Rows[0];
        var top=new Panel { Dock=DockStyle.Top, Width=ClientSize.Width, Height=76, BackColor=Theme.Panel };
        top.Paint+=(s,e)=>{
            Theme.Logo(e.Graphics,20,24,1);
            Theme.Fill(e.Graphics,Theme.Line,0,top.Height-1,top.Width,1);
        };
        var logo=Caption(top,"TimeLoop",64,19,122,true);
        logo.Font=Theme.Title;
        logo.Height=36;
        Rule(top,192,21,1,34);
        profiles=Entry(top,211,20,193,"Untitled","Profile name");
        profiles.Width-=30;
        var open=Btn(profiles.Parent,"",155,3,33,OpenMenu,false,"\uE70D");
        open.Subtle=true;
        open.Height=30;
        open.AccessibleName="Open saved profile";
        tips.SetToolTip(open,"Open saved profile");
        Btn(top,"Save",414,20,86,SaveProfile,false,"\uE74E");
        Btn(top,"New",508,20,83,NewProfile,false,"\uE8A5").Subtle=true;
        PinRight(top,Btn(top,"Shortcuts",0,20,117,Shortcuts,false,"\uE765"),212);
        start=Btn(top,"Start",0,16,178,Toggle,true,"\uE768");
        start.Height=44;
        PinRight(top,start,20);

        var bottom=new Panel { Dock=DockStyle.Bottom, Height=40, BackColor=Theme.Field };
        footer=Caption(bottom,"",18,7,800);
        footer.Font=Theme.Small;
        panel=new Panel { Dock=DockStyle.Right, Width=302, BackColor=Theme.Panel, AutoScroll=true };
        panel.Paint+=(s,e)=>Theme.Fill(e.Graphics,Theme.Line,0,0,1,panel.Height);
        canvas=new Panel { Dock=DockStyle.Fill };
        var bar=new Panel { Dock=DockStyle.Top, Height=72, Width=ClientSize.Width-panel.Width };
        var title=Caption(bar,"Timeline",18,22,93,true);
        title.Font=Theme.Heading;
        Btn(bar,"Action",119,18,98,()=>Add(NextStamp()),false,"\uE710");
        showAll=Check(bar,"Show targets",235,21,143,false,v=>Preview(null));
        var snapLabel=Caption(bar,"Snap",0,22,44);
        PinRight(bar,snapLabel,224);
        snap=ListBoxAt(bar,0,20,102,steps.Select(ms=>ms+" ms"));
        snap.AccessibleName="Snap interval";
        PinRight(bar,snap,118);
        snap.SelectedItem="200 ms";
        snap.SelectedIndexChanged+=(s,e)=>{
            if(!binding && snap.SelectedIndex>=0) { Data.Snap=steps[snap.SelectedIndex]; RefreshEditor(true); }
        };
        var minus=Btn(bar,"",0,18,39,()=>Zoom(false),false,"\uE71F");
        var plus=Btn(bar,"",0,18,39,()=>Zoom(true),false,"\uE8A3");
        minus.AccessibleName="Zoom out";
        plus.AccessibleName="Zoom in";
        tips.SetToolTip(minus,"Zoom out");
        tips.SetToolTip(plus,"Zoom in");
        PinRight(bar,minus,61);
        PinRight(bar,plus,16);
        timeline=new Timeline(this) { Dock=DockStyle.Fill };
        table=new EventTable(this) { Dock=DockStyle.Bottom };
        canvas.Controls.AddRange(new Control[]{timeline,table,bar});
        canvas.Resize+=(s,e)=>table.Height=Math.Max(132,Math.Min(248,canvas.Height/3));
        var transport=new Panel { Dock=DockStyle.Bottom, Height=76, BackColor=Theme.Panel, Width=ClientSize.Width };
        transport.Paint+=(s,e)=>Theme.Fill(e.Graphics,Theme.Line,0,0,transport.Width,1);
        var playLabel=Caption(transport,"Playback",19,12,126,true);
        playLabel.Font=Theme.Heading;
        summary=Caption(transport,"",20,38,478);
        summary.Font=Theme.Small;
        var mode=Caption(transport,"Full loops",0,23,85,true);
        PinRight(transport,mode,199);
        loops=Number(transport,0,20,111,0,1000000,0,v=>{ if(!binding) { Data.Loops=v; Mark(); } },"Full loops");
        PinRight(transport,loops.Parent,88);
        var forever=Btn(transport,"∞",0,20,54,()=>loops.Value=0);
        forever.Font=Theme.Heading;
        forever.AccessibleName="Repeat forever";
        tips.SetToolTip(forever,"Repeat forever (0)");
        PinRight(transport,forever,22);
        Controls.AddRange(new Control[]{canvas,panel,transport,bottom,top});
        Shown+=(s,e)=>{
            Directory.CreateDirectory(folder);
            LoadShortcuts();
            RefreshEditor(false);
            footer.Text="Double-click a track to pick a target.   •   Shift-drag for free movement.   •   Ctrl + wheel to zoom.";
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
        Text="TimeLoop  •  "+currentName+" *";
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
        else { Text="TimeLoop  •  "+currentName+(dirty ? " *" : ""); Sync(); }
        timeline.Fit();
        panel.SuspendLayout();
        panel.AutoScrollPosition=Point.Empty;
        while(panel.Controls.Count>0) panel.Controls[0].Dispose();
        header=Caption(panel,Selected==null ? "Cycle settings" : "Action settings",22,22,228,true);
        header.Font=Theme.Heading;
        Rule(panel,20,70,254);
        if(Selected==null) RowPanel();
        else MarkerPanel();
        foreach(Control c in panel.Controls)
        {
            if(c.Top>=390) c.Top-=46;
            else if(c.Top>=280) c.Top-=39;
            else if(c.Top>=150) c.Top-=28;
            else if(c.Top>=65) c.Top-=17;
        }
        panel.ResumeLayout();
        Preview(null);
    }
    void RowPanel()
    {
        Cycle r=Row;
        Caption(panel,"Cycle name",22,89,222);
        var title=Entry(panel,22,117,250,r.Name,"Cycle name");
        title.TextChanged+=(s,e)=>{ r.Name=title.Text; Mark(); };
        Caption(panel,"Length (ms)",22,168,122);
        Caption(panel,"Repeats",160,168,110);
        Number(panel,22,196,126,r.MinimumLength(),3600000,r.Length,v=>{
            r.Length=v; Mark(); timeline.Fit();
        },"Cycle length").Step=Data.Snap;
        Number(panel,160,196,112,1,100000,r.Repeat,v=>{ r.Repeat=v; Mark(); },"Cycle repeats");
        Check(panel,"Include in playback",22,250,245,r.Enabled,v=>{ r.Enabled=v; Mark(); Preview(null); });
        Rule(panel,22,303,250);
        Caption(panel,"Arrange",22,318,225,true);
        Btn(panel,"Move up",22,354,120,()=>ShiftRow(-1),false,"\uE74A").Enabled=Data.Rows.First()!=r;
        Btn(panel,"Move down",150,354,122,()=>ShiftRow(1),false,"\uE74B").Enabled=Data.Rows.Last()!=r;
        Btn(panel,"Duplicate",22,401,120,Duplicate,false,"\uE8C8");
        Btn(panel,"Delete",150,401,122,DeleteRow,false,"\uE74D").Destructive=true;
    }
    void MarkerPanel()
    {
        var m=Selected;
        Btn(panel,"",235,18,38,()=>Choose(Row,null),false,"\uE711").AccessibleName="Back to cycle";
        Caption(panel,"Action",22,88,220);
        var kind=ListBoxAt(panel,22,117,250,Theme.Names);
        kind.AccessibleName="Action type";
        kind.SelectedIndex=(int)m.Kind;
        kind.SelectionChangeCommitted+=(s,e)=>{
            m.Kind=(ActionType)kind.SelectedIndex;
            m.Time=Math.Min(m.Time,3600000-m.Length-1);
            Row.Length=Math.Max(Row.Length,Row.MinimumLength());
            BeginInvoke(new Action(()=>RefreshEditor(true)));
        };
        Caption(panel,"Time (ms)",22,165,122);
        bool hasDuration=m.Kind==ActionType.Keyboard || m.Kind==ActionType.Drag || m.Kind==ActionType.Hold;
        var stamp=Number(panel,22,194,hasDuration ? 120 : 250,0,Row.Length-m.Length-1,m.Time,v=>{
            m.Time=v; Mark(); RevealSelection();
        },"Action time");
        stamp.Step=Data.Snap;
        if(hasDuration)
        {
            Caption(panel,"Duration (ms)",152,165,125);
            var duration=Number(panel,152,194,120,1,3600000-m.Time-1,m.Duration,v=>{
                m.Duration=v;
                Row.Length=Math.Max(Row.Length,Row.MinimumLength());
                stamp.Maximum=Row.Length-m.Length-1;
                Mark();
                timeline.Fit();
            },"Action duration");
            stamp.ValueChanged+=(s,e)=>duration.Maximum=3600000-m.Time-1;
        }
        if(m.Kind==ActionType.Keyboard)
        {
            Caption(panel,"Key",22,247,150);
            var keys=Enum.GetValues(typeof(Keys)).Cast<Keys>().Where(k=>(int)k>=8 && (int)k<=254)
                .Distinct().OrderBy(k=>k.ToString()).ToArray();
            var key=ListBoxAt(panel,22,277,250,keys.Select(k=>k.ToString()));
            key.AccessibleName="Keyboard key";
            key.SelectedItem=m.Key.ToString();
            key.SelectedIndexChanged+=(s,e)=>{ m.Key=keys[key.SelectedIndex]; Mark(); };
        }
        else
        {
            Check(panel,"Follow cursor",22,246,236,m.Follow,v=>{ m.Follow=v; RefreshEditor(true); });
            if(!m.Follow)
                Btn(panel,"Pick start    "+m.X+", "+m.Y,22,289,250,()=>Pick(m,false),false,"\uE81D");
            if(m.Kind==ActionType.Drag)
                Btn(panel,"Pick end    "+m.EndX+", "+m.EndY,22,332,250,()=>Pick(m,true),false,"\uE81D");
        }
        Rule(panel,22,390,250);
        Btn(panel,"Delete action",22,410,250,DeleteAction,false,"\uE74D").Destructive=true;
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
        if (Row.Events.Count > 0 && MessageBox.Show(this,"Delete this cycle and its actions?","TimeLoop",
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
    void OpenMenu()
    {
        var menu=MenuFor();
        var paths=Directory.GetFiles(folder,"*.loop").OrderBy(p=>p).ToArray();
        if(paths.Length==0) menu.Items.Add("No saved profiles").Enabled=false;
        foreach(var path in paths)
        {
            string name=Path.GetFileNameWithoutExtension(path);
            menu.Items.Add(name.Replace("&","&&"),null,(s,e)=>OpenProfile(path));
        }
        menu.Show(profiles.Parent,new Point(0,profiles.Parent.Height));
    }
    bool Discard()
    {
        return !dirty || MessageBox.Show(this,"Discard unsaved changes to "+currentName+"?","TimeLoop",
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
        profiles.Text=name;
        binding=true;
        snap.SelectedIndex=Array.IndexOf(steps,data.Snap);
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
            if (data.Rows.Count==0 || !steps.Contains(data.Snap) || data.Loops<0 || data.Loops>1000000 ||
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
            if (File.Exists(path) && MessageBox.Show(this,"Replace saved profile “"+profiles.Text+"”?","TimeLoop",
                MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            string temp=path+"."+Guid.NewGuid()+".tmp";
            try
            {
                using (var file=File.Create(temp)) serializer.Serialize(file,Data);
                if (File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
            dirty=false;
            currentName=Path.GetFileNameWithoutExtension(path);
            profiles.Text=currentName;
            RefreshEditor(false);
            footer.Text="Saved "+currentName;
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Save profile"); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (!Busy && key==(Keys.Control|Keys.S)) { SaveProfile(); return true; }
        if (!Busy && key==Keys.Escape && Selected!=null) { Choose(Row,null); return true; }
        if (!Busy && key==Keys.Delete && (timeline.Focused || table.Focused) && Selected!=null) { DeleteAction(); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
}
