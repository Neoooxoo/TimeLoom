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
    ComboBox profiles, snap;
    NumericUpDown loops;
    CheckBox showAll;
    Label footer, header;
    Button start;
    readonly Overlay preview = new Overlay();
    readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TimeLoop");
    readonly XmlSerializer serializer = new XmlSerializer(typeof(Profile));
    readonly int[] steps = { 1,10,50,100,200,500,1000 };

    static void Place(Control parent, Control c, int x, int y, int w, int h)
    {
        c.SetBounds(x,y,w,h);
        parent.Controls.Add(c);
    }
    static Label Caption(Control parent, string text, int x, int y, int w, bool strong = false)
    {
        var c = new Label { Text = text, Font = strong ? Theme.Bold : Theme.Regular,
            ForeColor = strong ? Theme.Text : Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        Place(parent,c,x,y,w,26);
        return c;
    }
    static Button Btn(Control parent,string text,int x,int y,int w,Action action,bool primary=false)
    {
        var b = new Button { FlatStyle = FlatStyle.Flat, Text = text, Font = Theme.Bold,
            BackColor = primary ? Theme.Mint : Theme.Line, ForeColor = primary ? Theme.Field : Theme.Text,
            Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (s,e) => action();
        Place(parent,b,x,y,w,32);
        return b;
    }
    static ComboBox ListBoxAt(Control parent,int x,int y,int w,IEnumerable<string> options,bool editable=false)
    {
        var c = new ComboBox { BackColor = Theme.Field, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat,
            DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList };
        c.Items.AddRange(options.ToArray());
        if (!editable)
        {
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.ItemHeight = 19;
            c.DrawItem += (sender,e) => {
                bool selected = (e.State & DrawItemState.Selected) != 0;
                var b = e.Bounds;
                Theme.Fill(e.Graphics,selected ? Theme.Line : Theme.Field,b.X,b.Y,b.Width,b.Height);
                if (e.Index >= 0)
                    Theme.Label(e.Graphics,c.Items[e.Index].ToString(),Theme.Regular,Theme.Text,b.X+4,b.Y-2,b.Width-5);
            };
        }
        Place(parent,c,x,y,w,26);
        return c;
    }
    static NumericUpDown Number(Control parent,int x,int y,int w,int min,int max,int value,Action<int> update)
    {
        var n = new NumericUpDown { Minimum = min, Maximum = max, Value = value, BackColor = Theme.Field,
            ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
        n.ValueChanged += (s,e) => update((int)n.Value);
        Place(parent,n,x,y,w,26);
        return n;
    }
    static CheckBox Check(Control p, string label,int x,int y,int width,bool value,Action<bool> update)
    {
        var c = new CheckBox { Text = label, Checked = value };
        c.CheckedChanged += (s,e) => update(c.Checked);
        Place(p,c,x,y,width,26);
        return c;
    }

    public Editor()
    {
        Font = Theme.Regular;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(1030,620);
        ClientSize = new Size(1150,720);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Data.Rows.Add(new Cycle());
        Row = Data.Rows[0];
        var top = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Theme.Field };
        var logo = Caption(top,"↻  TimeLoop",22,23,180,true);
        logo.Font = Theme.Title;
        logo.Height = 36;
        logo.Top = 18;
        logo.ForeColor = Theme.Mint;
        profiles = ListBoxAt(top,205,26,183,new string[0],true);
        profiles.Text = "Untitled";
        Btn(top,"Open",396,21,64,OpenProfile);
        Btn(top,"Save",466,21,64,SaveProfile);
        Btn(top,"New",536,21,60,NewProfile);
        Btn(top,"Shortcuts",613,21,93,Shortcuts);
        start = Btn(top,"Start",936,18,190,Toggle,true);
        start.Height = 40;
        start.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        start.Left = top.Width - 214;

        var bar = new Panel { Dock = DockStyle.Top, Height = 68 };
        Btn(bar,"+  Cycle",18,18,94,AddRow);
        Btn(bar,"+  Action",120,18,96,() => Add(NextStamp()));
        Caption(bar,"Snap",233,21,46);
        snap = ListBoxAt(bar,280,22,92,steps.Select(ms => ms+" ms"));
        snap.SelectedItem = "200 ms";
        snap.SelectedIndexChanged += (s,e) => {
            if (!binding) { Data.Snap = steps[snap.SelectedIndex]; Mark(); }
        };
        Btn(bar,"−",386,18,34,() => Zoom(false));
        Btn(bar,"+",424,18,34,() => Zoom(true));
        showAll = Check(bar,"Show all targets",476,20,147,false,v => Preview(null));
        Caption(bar,"Loops  (0 = infinite)",642,21,132);
        loops = Number(bar,779,23,95,0,1000000,0,v => { if (!binding) { Data.Loops=v; Mark(); } });

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 44, BackColor = Theme.Field };
        footer = Caption(bottom,"",18,9,975);
        panel = new Panel { Dock = DockStyle.Right, Width = 274, BackColor = Theme.Panel, AutoScroll = true };
        canvas = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        timeline = new Timeline(this);
        canvas.Controls.Add(timeline);
        canvas.Resize += (s,e) => timeline.Fit();
        Controls.AddRange(new Control[]{ canvas,panel,bottom,bar,top });
        Shown += (s,e) => {
            Directory.CreateDirectory(folder);
            Profiles();
            LoadShortcuts();
            RefreshEditor(false);
            footer.Text = "Double-click a track to pick a target. Drag markers to retime. Hold Shift for free movement.";
        };
        FormClosing += (s,e) => {
            if (running) Stop();
            if (e.CloseReason == CloseReason.UserClosing && !Discard()) e.Cancel = true;
        };
        FormClosed += (s,e) => {
            Unregister();
            preview.Dispose();
            hud.Dispose();
            clock.Dispose();
        };
        clock.Tick += OnTick;
    }

    int NextStamp()
    {
        int last = Row.Events.Select(m => m.Time + m.Length).DefaultIfEmpty(-Data.Snap).Max();
        return Math.Min(Row.Length-1,last+Data.Snap);
    }
    void Zoom(bool more)
    {
        timeline.ScaleX = Math.Max(30, Math.Min(1600,more ? timeline.ScaleX*3/2 : timeline.ScaleX*2/3));
        timeline.Fit();
    }
    void Mark()
    {
        dirty = true;
        Text = "TimeLoop  •  "+currentName+" *";
        timeline.Invalidate();
    }
    public void Choose(Cycle row,Marker m)
    {
        Row = row;
        Selected = m;
        RefreshEditor(false);
    }
    public void RefreshEditor(bool edited)
    {
        if (edited) Mark();
        else Text = "TimeLoop  •  "+ currentName + (dirty ? " *" : "");
        timeline.Fit();
        panel.SuspendLayout();
        panel.AutoScrollPosition = Point.Empty;
        while (panel.Controls.Count > 0) panel.Controls[0].Dispose();
        header = Caption(panel,Selected == null ? "Cycle properties" : "Action properties",18,12,230,true);
        header.ForeColor = Theme.Mint;
        if (Selected == null) RowPanel();
        else MarkerPanel();
        panel.ResumeLayout();
        Preview(null);
    }
    void RowPanel()
    {
        Cycle r = Row;
        Caption(panel,"Name",18,52,216);
        var title = new TextBox { Text = r.Name, ForeColor = Theme.Text, BackColor = Theme.Field, BorderStyle = BorderStyle.FixedSingle };
        Place(panel,title,18,80,224,26);
        title.TextChanged += (s,e) => { r.Name = title.Text; Mark(); };
        Caption(panel,"Length (ms)",18,116,123);
        Caption(panel,"Repeats",150,116,100);
        Number(panel,18,144,116,r.MinimumLength(),3600000,r.Length,v => {
            r.Length = v; Mark(); timeline.Fit();
        });
        Number(panel,150,144,92,1,100000,r.Repeat,v => { r.Repeat=v; Mark(); });
        Check(panel,"Enabled",18,184,215,r.Enabled,v => { r.Enabled = v; Mark(); Preview(null); });
        Btn(panel,"Duplicate",18,235,107,Duplicate);
        Btn(panel,"Delete",133,235,109,DeleteRow);
        Btn(panel,"Move up",18,276,107,() => ShiftRow(-1));
        Btn(panel,"Move down",133,276,109,() => ShiftRow(1));
        Caption(panel,"Drag a row label to reorder.",18,332,236);
        Caption(panel,"Drag the end bar to resize.",18,358,236);
    }

    void MarkerPanel()
    {
        var m = Selected;
        Caption(panel,"Action",18,44,114);
        Caption(panel,"Time (ms)",153,44,96);
        var kind = ListBoxAt(panel,18,72,125,Enum.GetNames(typeof(ActionType)));
        kind.SelectedIndex = (int)m.Kind;
        kind.SelectedIndexChanged += (s,e) => {
            var previous = m.Kind;
            m.Kind = (ActionType)kind.SelectedIndex;
            if (m.Time + m.Length >= 3600000) m.Kind = previous;
            Row.Length = Math.Max(Row.Length,Row.MinimumLength());
            RefreshEditor(true);
        };
        var stamp = Number(panel,153,72,89,0,Row.Length-m.Length-1,m.Time,v => { m.Time=v; Mark(); });
        if (m.Kind == ActionType.Keyboard)
        {
            Caption(panel,"Key",18,112,150);
            var keys = Enum.GetValues(typeof(Keys)).Cast<Keys>().Where(k => (int)k >= 8 && (int)k <= 254)
                .Distinct().OrderBy(k => k.ToString()).ToArray();
            var key = ListBoxAt(panel,18,140,224,keys.Select(k => k.ToString()));
            key.SelectedItem = m.Key.ToString();
            key.SelectedIndexChanged += (s,e) => { m.Key=keys[key.SelectedIndex]; Mark(); };
        }
        else
        {
            Check(panel,"Follow cursor",18,110,220,m.Follow,v => { m.Follow=v; RefreshEditor(true); });
            if (!m.Follow)
                Btn(panel,"Pick start    "+m.X+", "+m.Y,18,147,224,() => Pick(m,false));
            if (m.Kind == ActionType.Drag)
                Btn(panel,"Pick end    "+m.EndX+", "+m.EndY,18,187,224,() => Pick(m,true));
        }
        if (m.Kind == ActionType.Keyboard || m.Kind == ActionType.Drag || m.Kind == ActionType.Hold)
        {
            Caption(panel,"Duration (ms)",18,232,140);
            var duration = Number(panel,18,260,224,1,3600000-m.Time-1,m.Duration,v => {
                m.Duration=v;
                Row.Length=Math.Max(Row.Length,Row.MinimumLength());
                stamp.Maximum=Row.Length-m.Length-1;
                Mark();
                timeline.Fit();
            });
            stamp.ValueChanged += (s,e) => duration.Maximum=3600000-m.Time-1;
        }
        Btn(panel,"Delete action",18,311,224,DeleteAction);
        Btn(panel,"Back to cycle",18,353,224,() => Choose(Row,null));
    }
    public void MenuAt(Control c,Point p)
    {
        var menu = new ContextMenuStrip();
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
        menu.Closed += (s,e) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(c,p);
    }

    void AddRow()
    {
        Row = new Cycle { Name = "Cycle "+(Data.Rows.Count+1) };
        Data.Rows.Add(Row);
        SelectNew();
    }
    void SelectNew()
    {
        Selected = null;
        RefreshEditor(true);
        canvas.AutoScrollPosition = new Point(0, Math.Max(0,Timeline.TopPad + (Data.Rows.IndexOf(Row)+1)*Timeline.HeightPerRow - canvas.ClientSize.Height));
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
            Selected=m;
            RefreshEditor(true);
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
            Show();
            Activate();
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
            var color = Theme.Tint(Data,m);
            preview.Spots.Add(Tuple.Create(new Point(m.X,m.Y),color));
            if (m.Kind==ActionType.Drag) preview.Spots.Add(Tuple.Create(new Point(m.EndX,m.EndY),color));
        }
        if (preview.Spots.Count==0) preview.Hide();
        else
        {
            preview.Bounds = SystemInformation.VirtualScreen;
            if (!preview.Visible) preview.Show(this);
            preview.Invalidate();
        }
    }

    string currentName = "Untitled";
    void Profiles()
    {
        profiles.Items.Clear();
        profiles.Items.AddRange(Directory.GetFiles(folder,"*.loop").Select(Path.GetFileNameWithoutExtension).ToArray());
        profiles.Text=currentName;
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
        canvas.AutoScrollPosition=Point.Empty;
        Choose(data.Rows[0],null);
    }
    string ProfilePath()
    {
        string name=profiles.Text.Trim();
        if (name.Length==0 || name.Length>80 || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new InvalidOperationException("Type a valid profile name in the box next to Open.");
        return Path.Combine(folder,name+".loop");
    }
    void OpenProfile()
    {
        try
        {
            string path=ProfilePath();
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
    void SaveProfile()
    {
        try
        {
            string path=ProfilePath();
            if (File.Exists(path) && MessageBox.Show(this,"Replace saved profile “"+profiles.Text+"”?","TimeLoop",
                MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            string temp=path+"."+Guid.NewGuid()+".tmp";
            using (var file=File.Create(temp)) serializer.Serialize(file,Data);
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
            dirty=false;
            currentName=Path.GetFileNameWithoutExtension(path);
            Profiles();
            RefreshEditor(false);
            footer.Text="Saved "+currentName;
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Save profile"); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (!Busy && key==(Keys.Control|Keys.S)) { SaveProfile(); return true; }
        if (!Busy && key==Keys.Delete && timeline.Focused && Selected!=null) { DeleteAction(); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
}
