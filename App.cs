using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Editor
{
    readonly Timer clock = new Timer { Interval=10 };
    readonly Stopwatch watch = new Stopwatch();
    readonly Overlay hud = new Overlay();
    Keys toggle = Keys.F6, emergency = Keys.F12;
    bool running, counting, registered, maximized, switching;
    uint target;
    Form question;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    void Unregister()
    {
        if (registered) Native.UnregisterHotKey(Handle,1);
        registered=false;
    }
    bool Register(Keys key)
    {
        Unregister();
        registered=Native.RegisterHotKey(Handle,1,0x4000,(uint)key);
        if (registered) toggle=key;
        return registered;
    }
    void LoadShortcuts()
    {
        string path=Path.Combine(folder,"shortcuts.txt");
        if (File.Exists(path))
        {
            var values=File.ReadAllLines(path);
            Keys a,b;
            if (values.Length==2 && Enum.TryParse(values[0],out a) && Enum.TryParse(values[1],out b)
                && a>=Keys.F1 && a<=Keys.F11 && b>=Keys.F1 && b<=Keys.F12 && a!=b)
            { toggle=a; emergency=b; }
        }
        Register(toggle);
        UpdateStart();
    }
    void UpdateStart()
    {
        start.Text=registered ? "▶    Start     "+toggle : "▶    Start   ·   Set hotkey";
    }
    void Shortcuts()
    {
        using (var d=new Form { Text="Shortcuts", BackColor=Theme.Bg, ForeColor=Theme.Text, Font=Theme.Regular,
            ClientSize=new Size(334,175), FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false,
            MinimizeBox=false, StartPosition=FormStartPosition.CenterParent })
        {
            Caption(d,"Start / stop",20,18,170);
            Caption(d,"Emergency stop",20,60,170);
            var options=Enumerable.Range(1,12).Select(i=>"F"+i);
            var a=ListBoxAt(d,205,20,105,options.Take(11));
            var b=ListBoxAt(d,205,62,105,options);
            a.SelectedItem=toggle.ToString();
            b.SelectedItem=emergency.ToString();
            Btn(d,"Apply",205,116,105,()=>{
                var key=(Keys)Enum.Parse(typeof(Keys),a.Text);
                var stop=(Keys)Enum.Parse(typeof(Keys),b.Text);
                if (key==stop) { MessageBox.Show(d,"Pick two different keys."); return; }
                if (!Register(key))
                {
                    Register(toggle);
                    UpdateStart();
                    MessageBox.Show(d,"This shortcut is already taken. Pick another.");
                    return;
                }
                emergency=stop;
                UpdateStart();
                File.WriteAllLines(Path.Combine(folder,"shortcuts.txt"),new[]{toggle.ToString(),emergency.ToString()});
                d.Close();
            },true);
            d.ShowDialog(this);
        }
    }
    protected override void WndProc(ref Message msg)
    {
        if (msg.Msg==0x312 && msg.WParam.ToInt32()==1)
        {
            if (running || (Enabled && !picking && !switching)) Toggle();
            return;
        }
        base.WndProc(ref msg);
    }

    void Toggle()
    {
        if (running) { Stop(); return; }
        try
        {
            if (Data.Rows.Where(r=>r.Enabled).SelectMany(r=>r.Events)
                .Any(m=>m.Kind==ActionType.Keyboard && (m.Key==toggle || m.Key==emergency)))
                throw new InvalidOperationException("Change the shortcuts or remove their keyboard actions first.");
            Runner=new Player(Data);
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"TimeLoop"); return; }
        maximized=WindowState==FormWindowState.Maximized;
        running=counting=true;
        preview.Hide();
        WindowState=FormWindowState.Minimized;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        hud.Bounds=new Rectangle(area.Right-372,area.Top+14,358,37);
        hud.Status="Starting in 3     •     Switch to your target";
        hud.Progress=0;
        hud.Show();
        watch.Restart();
        clock.Start();
    }
    void Stop()
    {
        if (!running) return;
        running=false;
        clock.Stop();
        watch.Stop();
        Runner.Release();
        hud.Hide();
        if (question!=null) question.Close();
        footer.Text=Runner.Completed+" loops completed     /     "+(counting ? "00:00:00" : watch.Elapsed.ToString(@"hh\:mm\:ss"))+
            "     /     Stopped";
        Runner=null;
        WindowState=maximized ? FormWindowState.Maximized : FormWindowState.Normal;
        Show();
        Activate();
        Native.SetForegroundWindow(Handle);
        timeline.Invalidate();
        Preview(null);
    }
    void AskToContinue()
    {
        watch.Stop();
        Runner.Release();
        hud.Hide();
        var destination=Native.GetForegroundWindow();
        question=new Form { Text="TimeLoop paused", TopMost=true, ClientSize=new Size(400,136),
            StartPosition=FormStartPosition.CenterScreen, FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false, MaximizeBox=false, BackColor=Theme.Bg, ForeColor=Theme.Text, Font=Theme.Regular };
        Caption(question,"Application changed. Continue in the new app?",19,18,366,true);
        Btn(question,"Stop",98,78,110,Stop);
        Btn(question,"Continue",219,78,156,()=>{
            switching=true;
            question.Close();
            if (running && Native.SetForegroundWindow(destination))
            {
                target=Native.ForegroundProcess();
                hud.Show();
                watch.Start();
            }
            else Stop();
            switching=false;
        },true);
        question.FormClosed += (s,e)=>{
            question=null;
            if (!switching && running) Stop();
        };
        question.Show();
        question.Activate();
    }

    void OnTick(object sender,EventArgs e)
    {
        if (!running || switching) return;
        if ((GetAsyncKeyState((int)emergency)&0x8000)!=0) { Stop(); return; }
        if (question!=null) return;
        if (WindowState!=FormWindowState.Minimized) { Stop(); return; }
        long ms=watch.ElapsedMilliseconds;
        if (counting && ms<3000)
        {
            hud.Status="Starting in "+(3-ms/1000)+"     •     "+emergency+" to cancel";
            hud.Progress=ms/3000.0;
            hud.Invalidate();
            return;
        }
        if (counting)
        {
            target=Native.ForegroundProcess();
            if (target==0 || target==Process.GetCurrentProcess().Id) { Stop(); return; }
            watch.Restart();
            ms=0;
            counting=false;
        }
        if (Native.ForegroundProcess()!=target) { AskToContinue(); return; }
        try
        {
            if (!Runner.Tick(ms,target)) { Stop(); return; }
            hud.Status=watch.Elapsed.ToString(@"hh\:mm\:ss")+"   ·   "+Runner.Completed+" loops   ·   "+Runner.Row.Name;
            hud.Progress=(double)Runner.Position/Runner.Row.Length;
            hud.Invalidate();
        }
        catch (Exception ex)
        {
            Stop();
            MessageBox.Show(this,ex.Message,"Playback stopped");
        }
    }

    [STAThread]
    static void Main()
    {
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var editor=new Editor()) Application.Run(editor);
    }
}
