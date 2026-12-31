using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("TimeLoom")]
[assembly: System.Reflection.AssemblyProduct("TimeLoom")]

partial class Editor
{
    readonly Timer clock = new Timer { Interval=10 };
    readonly Stopwatch watch = new Stopwatch();
    const int PulseMessage=0x8001;
    delegate void TimerCallback(uint id,uint message,UIntPtr user,UIntPtr first,UIntPtr second);
    [DllImport("winmm.dll")] static extern uint timeSetEvent(uint period,uint resolution,TimerCallback callback,UIntPtr user,uint flags);
    [DllImport("winmm.dll")] static extern uint timeKillEvent(uint id);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    TimerCallback pulse;
    uint timerId;
    int tickPending;
    long nextDisplay;

    void StartPlaybackClock()
    {
        nextDisplay=0;
        var window=Handle;
        // Keep input on the UI thread and never queue a backlog during a stall.
        pulse=delegate {
            if(System.Threading.Interlocked.Exchange(ref tickPending,1)==0 &&
                !PostMessage(window,PulseMessage,IntPtr.Zero,IntPtr.Zero))
                System.Threading.Interlocked.Exchange(ref tickPending,0);
        };
        const uint periodicSynchronousKill=0x101;
        timerId=timeSetEvent(1,1,pulse,UIntPtr.Zero,periodicSynchronousKill);
        if(timerId!=0) clock.Stop();
    }
    void StopPlaybackClock()
    {
        if(timerId==0) return;
        timeKillEvent(timerId);
        timerId=0;
        pulse=null;
        System.Threading.Interlocked.Exchange(ref tickPending,0);
    }
    readonly Overlay hud = new Overlay();
    Keys toggle = Keys.F6, emergency = Keys.F12;
    bool running, counting, registered, maximized, switching;
    uint target;
    Form question;
    IntPtr pendingWindow;
    readonly Stopwatch focusDelay=new Stopwatch();
    bool resuming;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);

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
        try
        {
            if (File.Exists(path))
            {
                var values=File.ReadAllLines(path);
                Keys a,b;
                if (values.Length==2 && Enum.TryParse(values[0],out a) && Enum.TryParse(values[1],out b)
                    && a>=Keys.F1 && a<=Keys.F11 && b>=Keys.F1 && b<=Keys.F12 && a!=b)
                { toggle=a; emergency=b; }
            }
        }
        catch (Exception ex)
        {
            if(!(ex is IOException || ex is UnauthorizedAccessException)) throw;
            footer.Text="Could not read the shortcut settings. "+ex.Message;
        }
        if(!Register(toggle))
        {
            foreach(var candidate in new[]{Keys.F7,Keys.F8,Keys.F9})
                if(candidate!=emergency && Register(candidate)) break;
        }
        UpdateStart();
    }
    void UpdateStart()
    {
        start.Hint=registered ? toggle.ToString() : "";
        start.Text=registered ? "Start" : "Start (no hotkey)";
        start.Invalidate();
        keyStatus.Text=(registered ? toggle+"   Start / stop        " : "")+emergency+"   Emergency stop";
        tips.SetToolTip(start,registered ? toggle+" toggles playback. "+emergency+" stops immediately." :
            "Choose a free shortcut in Shortcuts. "+emergency+" still stops playback.");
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
                var previous=toggle;
                if (!Register(key))
                {
                    Register(previous);
                    UpdateStart();
                    MessageBox.Show(d,"This shortcut is already taken. Pick another.");
                    return;
                }
                try
                {
                    WritePortableFile(Path.Combine(folder,"shortcuts.txt"),
                        temp=>File.WriteAllLines(temp,new[]{key.ToString(),stop.ToString()}));
                }
                catch (Exception ex)
                {
                    if(!(ex is IOException || ex is UnauthorizedAccessException ||
                        ex is System.ComponentModel.Win32Exception)) throw;
                    Register(previous);
                    UpdateStart();
                    MessageBox.Show(d,ex.Message,"Save shortcuts");
                    return;
                }
                emergency=stop;
                UpdateStart();
                d.Close();
            },true);
            d.ShowDialog(this);
        }
    }
    protected override void WndProc(ref Message msg)
    {
        if(msg.Msg==PulseMessage)
        {
            System.Threading.Interlocked.Exchange(ref tickPending,0);
            if(timerId!=0) OnTick(this,EventArgs.Empty);
            return;
        }
        if (msg.Msg==0x312 && msg.WParam.ToInt32()==1)
        {
            if (running || (Enabled && !Busy && !switching)) Toggle();
            return;
        }
        base.WndProc(ref msg);
    }

    void Toggle()
    {
        if (running) { Stop(); return; }
        try
        {
            CommitNumbers(this);
            if (Data.Rows.Where(r=>r.Enabled).SelectMany(r=>r.Events)
                .Any(m=>m.Kind==ActionType.Keyboard && (m.Key==toggle || m.Key==emergency)))
                throw new InvalidOperationException("Change the shortcuts or remove their keyboard actions first.");
            Runner=new Player(Data);
        }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"TimeLoom"); return; }
        maximized=WindowState==FormWindowState.Maximized;
        running=counting=true;
        preview.Hide();
        var focused=Native.GetForegroundWindow();
        if(focused!=IntPtr.Zero && focused!=Handle)
        {
            // A global shortcut must not activate a different window while minimizing.
            ShowWindow(Handle,7); // SW_SHOWMINNOACTIVE
            if(Native.GetForegroundWindow()!=focused) Native.SetForegroundWindow(focused);
        }
        else WindowState=FormWindowState.Minimized;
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
        pendingWindow=IntPtr.Zero;
        focusDelay.Reset();
        resuming=false;
        clock.Stop();
        StopPlaybackClock();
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
    void CheckFocus()
    {
        if(!focusDelay.IsRunning)
        {
            StopPlaybackClock();
            clock.Start();
            watch.Stop();
            Runner.Release();
            hud.Hide();
            focusDelay.Restart();
        }
        var active=Native.GetForegroundWindow();
        if(resuming)
        {
            if(active==pendingWindow && Native.ForegroundProcess()==target)
            {
                resuming=false;
                pendingWindow=IntPtr.Zero;
                focusDelay.Reset();
                hud.Show();
                StartPlaybackClock();
                watch.Start();
            }
            else if(focusDelay.ElapsedMilliseconds>1000)
            {
                Stop();
                footer.Text="Stopped because the selected application could not be activated.";
            }
            return;
        }
        if(active!=pendingWindow)
        {
            pendingWindow=active;
            focusDelay.Restart();
        }
        if(focusDelay.ElapsedMilliseconds<180 || active==IntPtr.Zero) return;
        uint destinationId;
        Native.GetWindowThreadProcessId(active,out destinationId);
        if(destinationId==0 || destinationId==Process.GetCurrentProcess().Id) { Stop(); return; }
        string name;
        try { using(var app=Process.GetProcessById((int)destinationId)) name=app.ProcessName; }
        catch(ArgumentException) { return; }
        AskToContinue(active,destinationId,name);
    }
    void AskToContinue(IntPtr destination,uint destinationId,string name)
    {
        question=new Form { Text="TimeLoom paused", TopMost=true, ClientSize=new Size(400,136),
            StartPosition=FormStartPosition.CenterScreen, FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false, MaximizeBox=false, BackColor=Theme.Bg, ForeColor=Theme.Text, Font=Theme.Regular };
        Caption(question,"Continue playback in "+name+"?",19,18,366,true);
        Btn(question,"Stop",98,78,110,Stop);
        Btn(question,"Continue",219,78,156,()=>{
            switching=true;
            question.Close();
            if(running)
            {
                target=destinationId;
                resuming=true;
                focusDelay.Restart();
                Native.SetForegroundWindow(destination);
            }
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
            StartPlaybackClock();
            watch.Restart();
            ms=0;
            counting=false;
        }
        if (focusDelay.IsRunning || Native.ForegroundProcess()!=target) { CheckFocus(); return; }
        try
        {
            if (!Runner.Tick(ms,target)) { Stop(); return; }
            if(ms<nextDisplay) return;
            nextDisplay=ms+30;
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
