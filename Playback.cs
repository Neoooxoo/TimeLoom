using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public enum ActionType { Left, Right, Middle, Double, Hold, Move, Drag, Keyboard }

public class Marker
{
    public int Time, X, Y, EndX, EndY;
    public int Duration = 250;
    public bool Follow;
    public ActionType Kind;
    public Keys Key = Keys.Space;

    public int Length
    {
        get
        {
            switch (Kind)
            {
                case ActionType.Double: return 65;
                case ActionType.Keyboard:
                case ActionType.Drag:
                case ActionType.Hold: return Duration;
                default: return 0;
            }
        }
    }

    public Marker Copy() { return (Marker)MemberwiseClone(); }
}

public class Cycle
{
    public string Name = "Cycle 1";
    public int Length = 5000, Repeat = 1;
    public bool Enabled = true;
    public List<Marker> Events = new List<Marker>();

    public Cycle Copy()
    {
        var copy = (Cycle)MemberwiseClone();
        copy.Events = Events.Select(m => m.Copy()).ToList();
        return copy;
    }

    public int MinimumLength()
    {
        return Math.Max(100, Events.Select(m => m.Time + m.Length + 1).DefaultIfEmpty().Max());
    }
}

public class Profile
{
    public List<Cycle> Rows = new List<Cycle>();
    public int Loops, Snap = 200;
}

static class Native
{
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] events, int size);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);

    // Windows x64 INPUT contains a pointer-aligned union of MOUSEINPUT and KEYBDINPUT.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public int X;
        [FieldOffset(12)] public int Y;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint KeyFlags;
        [FieldOffset(20)] public uint MouseFlags;
    }

    public static uint ForegroundProcess()
    {
        uint pid;
        GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return pid;
    }

    static void Send(params Input[] events)
    {
        if (SendInput((uint)events.Length, events, 40) != events.Length)
            throw new InvalidOperationException("Windows blocked input. Check the target application's permissions.");
    }

    public static void Move(Point p)
    {
        if (!Screen.AllScreens.Any(s => s.Bounds.Contains(p)) || !SetCursorPos(p.X, p.Y) || Cursor.Position != p)
            throw new InvalidOperationException("Target outside the available screens. Pick the position again.");
    }

    static Input MoveTo(Point point)
    {
        if(!Screen.AllScreens.Any(s=>s.Bounds.Contains(point)))
            throw new InvalidOperationException("The selected point is outside the desktop.");
        Rectangle bounds=SystemInformation.VirtualScreen;
        return new Input {
            MouseFlags=0xC001, // Absolute motion across the virtual desktop.
            X=(int)(((long)(point.X-bounds.X)*65536+32768)/bounds.Width),
            Y=(int)(((long)(point.Y-bounds.Y)*65536+32768)/bounds.Height)
        };
    }

    public static void Click(ActionType type,Point? point)
    {
        uint down = type == ActionType.Middle ? 32u : type == ActionType.Right ? 8u : 2u;
        var press=new Input { MouseFlags=down };
        var release=new Input { MouseFlags=down*2 };
        if(point.HasValue) Send(MoveTo(point.Value),press,release);
        else Send(press,release);
    }

    public static void Press(Keys key, bool down)
    {
        if (key == Keys.None)
            Send(new Input { MouseFlags = down ? 2u : 4u });
        else
        {
            bool extended = (key >= Keys.Prior && key <= Keys.Down) || key == Keys.Delete ||
                key == Keys.Insert || key == Keys.RControlKey || key == Keys.RMenu || key == Keys.Divide;
            Send(new Input { Type = 1, Key = (ushort)key, KeyFlags = (down ? 0u : 2u) | (extended ? 1u : 0u) });
        }
    }
}

class Player
{
    readonly List<Cycle> rows;
    readonly int limit;
    int index, repeat, next;
    long rowStart;
    public int Completed { get; private set; }
    public int Position { get; private set; }
    public Cycle Row { get { return rows[index]; } }
    readonly List<Marker> active = new List<Marker>();
    readonly Dictionary<Marker, Point> origins = new Dictionary<Marker, Point>();

    public Player(Profile profile)
    {
        rows = profile.Rows.Where(r => r.Enabled).ToList();
        if (rows.Count == 0 || !rows.Any(r => r.Events.Count > 0))
            throw new InvalidOperationException("Add an action to an enabled cycle first.");
        foreach (var r in rows)
        {
            r.Events = r.Events.OrderBy(m => m.Time).ToList();
            int mouseFree = 0;
            var keyFree = new Dictionary<Keys,int>();
            foreach (var m in r.Events)
            {
                if (m.Kind == ActionType.Keyboard)
                {
                    if ((int)m.Key < 8 || (int)m.Key > 254 || !Enum.IsDefined(typeof(Keys),m.Key))
                        throw new InvalidOperationException(r.Name + " has an invalid key.");
                    if (keyFree.ContainsKey(m.Key) && keyFree[m.Key] > m.Time)
                        throw new InvalidOperationException(r.Name + " has overlapping holds for " + m.Key);
                    keyFree[m.Key] = m.Time + m.Length;
                }
                else
                {
                    if (m.Time < mouseFree)
                        throw new InvalidOperationException(r.Name + " has overlapping mouse actions.");
                    mouseFree = m.Time + m.Length;
                }
            }
        }
        limit = profile.Loops;
    }

    void StartAction(Marker m)
    {
        if (m.Kind == ActionType.Keyboard)
            Native.Press(m.Key, true);
        else
        {
            var point = m.Follow ? Cursor.Position : new Point(m.X, m.Y);
            if (!m.Follow && (m.Kind==ActionType.Move || m.Kind==ActionType.Drag || m.Kind==ActionType.Hold))
                Native.Move(point);
            if (m.Kind == ActionType.Move) return;
            if (m.Kind == ActionType.Hold || m.Kind == ActionType.Drag)
                Native.Press(Keys.None, true);
            else Native.Click(m.Kind,m.Follow ? (Point?)null : point);
            if (m.Length > 0) origins[m] = point;
        }
        if (m.Length > 0) active.Add(m);
    }

    void UpdateHolds(int time)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var m = active[i];
            int elapsed = time - m.Time;
            if (m.Kind == ActionType.Drag)
            {
                Point p = origins[m];
                double f = Math.Min(1, (double)elapsed / m.Length);
                Native.Move(new Point((int)(p.X + (m.EndX - p.X) * f), (int)(p.Y + (m.EndY - p.Y) * f)));
            }
            if (elapsed < m.Length) continue;
            if (m.Kind == ActionType.Double)
            {
                Native.Click(ActionType.Left,origins[m]);
            }
            else Native.Press(m.Kind == ActionType.Keyboard ? m.Key : Keys.None, false);
            active.RemoveAt(i);
            origins.Remove(m);
        }
    }

    public void Release()
    {
        foreach (var m in active)
        {
            if (m.Kind == ActionType.Double) continue;
            try { Native.Press(m.Kind == ActionType.Keyboard ? m.Key : Keys.None, false); }
            catch (InvalidOperationException) { }
        }
        active.Clear();
        origins.Clear();
    }

    // One row transition per tick prevents bursts of missed loops after a long stall.
    public bool Tick(long time, uint target)
    {
        Position = (int)Math.Min(Row.Length, time - rowStart);
        if (Native.ForegroundProcess() != target) return true;
        UpdateHolds(Position);
        while (next < Row.Events.Count && Row.Events[next].Time <= Position)
        {
            if (Native.ForegroundProcess() != target) return true;
            StartAction(Row.Events[next++]);
            UpdateHolds(Position);
        }
        if (Position < Row.Length) return true;
        int finishedLength = Row.Length;
        if (++repeat >= Row.Repeat)
        {
            repeat = 0;
            if (++index == rows.Count)
            {
                index = 0;
                Completed++;
                if (limit > 0 && Completed >= limit) return false;
            }
        }
        next = Position = 0;
        rowStart = Math.Max(rowStart + finishedLength, time - 40);
        return true;
    }
}
