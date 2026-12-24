using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace WindowAnchor;

internal static class Program
{
    [STAThread] static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new Manager()); }
}

public sealed class Config
{
    public bool ColorLocks { get; set; } = true;
    public bool ShowButtons { get; set; } = true;
    public bool Pause { get; set; }
    public Dictionary<string, Placement> Windows { get; set; } = new();
}
public sealed class Placement
{
    public bool Locked { get; set; }
    public string Monitor { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

internal static class Native
{
    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr param);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll", EntryPoint="SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint command);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; public int Width=>Right-Left; public int Height=>Bottom-Top; }
    public const uint NOMOVEZORDER=0x0004|0x0010|0x0040;
    public const uint EVENT_SYSTEM_MOVESIZEEND=0x000B;
    public const uint EVENT_OBJECT_LOCATIONCHANGE=0x800B;
    public const uint WINEVENT_OUTOFCONTEXT=0;
    public const uint WINEVENT_SKIPOWNPROCESS=2;
    public delegate void WinEventProc(IntPtr hook,uint eventType,IntPtr hwnd,int objectId,int childId,uint eventThread,uint eventTime);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc callback,uint processId,uint threadId,uint flags);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] public static extern bool UnhookWinEvent(IntPtr hook);
}

public sealed class Manager : ApplicationContext
{
    private readonly MonitorManager monitorManager;
    private readonly HomeLayoutStore homeLayoutStore = new();
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowAnchor", "settings.json");
    readonly Dictionary<IntPtr, LockButton> overlays = new();
    readonly Dictionary<IntPtr, uint> trackedPids = new();
    readonly System.Windows.Forms.Timer startupVisibilityTimer;
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer timer;
    Config config;
    bool scanning;
    readonly Native.WinEventProc eventCallback;
    readonly List<IntPtr> eventHooks = new();
    readonly HashSet<IntPtr> correcting = new();
    readonly Dictionary<IntPtr, DateTime> lastCorrection = new();
    readonly System.Windows.Forms.Timer fallback;
    long eventCorrections, fallbackCorrections;
    public Manager()
    {
        try { config=JsonSerializer.Deserialize<Config>(File.ReadAllText(file)) ?? new(); } catch { config=new(); }
        var menu = new ContextMenuStrip();

        menu.Items.Add(
            "Save Home Layout...",
            null,
            (_, _) => SaveHomeLayout());
        menu.Items.Add(
    "Preview Home Layout...",
    null,
    (_, _) => PreviewHomeLayout());

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add("Settings...", null, (_, _) => Settings());
        menu.Items.Add("Remove stray padlocks / Refresh", null, (_, _) => RebuildOverlays());
        menu.Items.Add("Pause all locks", null, (_, _) => TogglePause());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
        tray =new NotifyIcon { Icon=SystemIcons.Shield, Text="WindowAnchor", Visible=true, ContextMenuStrip=menu };
        tray.DoubleClick += (_,_)=>Settings();
        // Discovery/overlay maintenance is separate from event-driven correction.
        timer=new System.Windows.Forms.Timer { Interval=2000 };
        timer.Tick += (_,_)=>Scan(); timer.Start();
        eventCallback=OnWinEvent; // Keep delegate rooted while native hooks are active.
        uint flags=Native.WINEVENT_OUTOFCONTEXT|Native.WINEVENT_SKIPOWNPROCESS;
        var location=Native.SetWinEventHook(Native.EVENT_OBJECT_LOCATIONCHANGE,Native.EVENT_OBJECT_LOCATIONCHANGE,IntPtr.Zero,eventCallback,0,0,flags);
        var moveEnd=Native.SetWinEventHook(Native.EVENT_SYSTEM_MOVESIZEEND,Native.EVENT_SYSTEM_MOVESIZEEND,IntPtr.Zero,eventCallback,0,0,flags);
        if(location!=IntPtr.Zero) eventHooks.Add(location);
        if(moveEnd!=IntPtr.Zero) eventHooks.Add(moveEnd);
        // Slow fallback catches missed events and windows which have reopened.
        fallback=new System.Windows.Forms.Timer { Interval=2000 };
        fallback.Tick += (_,_)=>CheckTrackedPositions(); fallback.Start();
        // Initialize the timer before Scan(), which reads its Enabled property.
        startupVisibilityTimer=new System.Windows.Forms.Timer { Interval=300 };
        startupVisibilityTimer.Tick += (_,_)=> {
            startupVisibilityTimer.Stop();
            RefreshOverlayVisibility();
        };
        startupVisibilityTimer.Start();
        // WA-301-06: Initialize read-only monitor monitoring.
monitorManager = new MonitorManager(new ScreenMonitorProvider());

var monitorStartupTimer = new System.Windows.Forms.Timer
{
    Interval = 100
};

monitorStartupTimer.Tick += (_, _) =>
{
    monitorStartupTimer.Stop();
    monitorStartupTimer.Dispose();

    try
    {
        monitorManager.Refresh();
        monitorManager.StartWatching();
    }
    catch (Exception ex)
    {
        System.Diagnostics.Debug.WriteLine(
            $"MonitorManager initialization failed: {ex}");
    }
};

monitorStartupTimer.Start();
        Scan();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
    }
    // WinEvent out-of-context callbacks are asynchronous notifications, not cancellable hooks.
    // Ignore child objects and our own overlays; do not block or perform slow discovery here.
    void OnWinEvent(IntPtr hook,uint type,IntPtr hwnd,int objectId,int childId,uint thread,uint time)
    {
        if(hwnd==IntPtr.Zero || objectId!=0 || childId!=0 || config.Pause) return;
        if(!overlays.ContainsKey(hwnd)) return;
        Enforce(hwnd,false);
    }
    void Enforce(IntPtr hwnd,bool fromFallback)
    {
        if(!Native.IsWindow(hwnd) || !trackedPids.TryGetValue(hwnd,out var originalPid)) return;
        Native.GetWindowThreadProcessId(hwnd,out uint currentPid);
        if(originalPid!=currentPid) return;
        if(correcting.Contains(hwnd) || ambiguous.Contains(hwnd) || !overlays.TryGetValue(hwnd,out var button)) return;
        if(!config.Windows.TryGetValue(button.Identity,out var p) || !p.Locked) return;
        if(!Screen.AllScreens.Any(m=>m.DeviceName==p.Monitor)) return;
        if(Native.IsIconic(hwnd) || Native.IsZoomed(hwnd)) return;
        if(!Native.GetWindowRect(hwnd,out var rect)) return;
        if(rect.Left==p.X && rect.Top==p.Y && rect.Width==p.Width && rect.Height==p.Height) return;
        // Guard against recursive notifications from SetWindowPos.
        correcting.Add(hwnd);
        try
        {
            Native.SetWindowPos(hwnd,IntPtr.Zero,p.X,p.Y,p.Width,p.Height,Native.NOMOVEZORDER);
            if(fromFallback) fallbackCorrections++; else eventCorrections++;
            lastCorrection[hwnd]=DateTime.UtcNow;
        }
        finally { correcting.Remove(hwnd); }
    }
    void RefreshOverlayVisibility()
    {
        foreach(var entry in overlays.ToArray())
        {
            var h=entry.Key; var button=entry.Value;
            if(!Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.IsZoomed(h))
            { button.Hide(); continue; }
            Native.GetWindowThreadProcessId(h,out uint pid);
            if(!trackedPids.TryGetValue(h,out uint expected) || pid!=expected) { button.Hide(); continue; }
            if(!config.ShowButtons || !Native.GetWindowRect(h,out var r)) { button.Hide(); continue; }
            var location=new Point(r.Right-180,r.Top+7); // 40px farther left than v0.2.2
            button.Location=location;
            // Check what is under the proposed button BEFORE showing it. An overlay
            // already visible will be returned by WindowFromPoint, so temporarily
            // hide it to determine whether its target is actually exposed.
            bool wasVisible=button.Visible;
            if(wasVisible) button.Hide();
            var hit=Native.WindowFromPoint(new Point(location.X+13,location.Y+12));
            var root=hit==IntPtr.Zero?IntPtr.Zero:Native.GetAncestor(hit,2); // GA_ROOT
            if(root==h && r.Width>240) { if(!button.Visible) button.Show(); }
        }
    }
    void RemoveOverlay(IntPtr h)
    {
        if(overlays.Remove(h,out var overlay)) { overlay.Hide(); overlay.Close(); overlay.Dispose(); }
        trackedPids.Remove(h); boundKeys.Remove(h); ambiguous.Remove(h);
    }
    public void RebuildOverlays()
    {
        foreach(var h in overlays.Keys.ToArray()) RemoveOverlay(h);
        Scan();
    }
    void CheckTrackedPositions()
    {
        foreach(var hwnd in overlays.Keys.ToArray()) Enforce(hwnd,true);
    }
    void DisplayChanged(object? sender, EventArgs e) => Scan();
    void Save() { try { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, JsonSerializer.Serialize(config, new JsonSerializerOptions{WriteIndented=true})); } catch {} }
    // Stable application identity: executable path, not volatile window title.
    // Multi-window matching remains conservative: exact titles only, never guessing.
    static (string app,string title,string legacy)? Describe(IntPtr h)
    {
        Native.GetWindowThreadProcessId(h,out uint pid);
        try
        {
            using var process=Process.GetProcessById((int)pid);
            var title=new StringBuilder(512); Native.GetWindowText(h,title,title.Capacity);
            string app;
            try { app=process.MainModule?.FileName?.ToLowerInvariant() ?? process.ProcessName.ToLowerInvariant(); }
            catch { app=process.ProcessName.ToLowerInvariant(); }
            return (app,title.ToString(),process.ProcessName.ToLowerInvariant()+"|"+title);
        } catch { return null; }
    }
    static string AppKey(string app)=>"app:"+app;
    static string TitleKey(string app,string title)=>"title:"+app+"|"+title;
    // A handle is bound to its identity for its lifetime. This survives tab/title changes.
    readonly Dictionary<IntPtr,string> boundKeys=new();
    readonly HashSet<IntPtr> ambiguous=new();
    bool Candidate(IntPtr h)
    {
        if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.GetWindow(h,4)!=IntPtr.Zero || Native.GetWindowTextLength(h)==0) return false;
        if ((Native.GetWindowLong(h,-20)&0x80)!=0) return false; // tool window
        if (!Native.GetWindowRect(h,out var r) || r.Width<180 || r.Height<100) return false;
        Native.GetWindowThreadProcessId(h,out var pid);
        return pid!=Environment.ProcessId;
    }
    void Scan()
    {
        if(scanning) return; scanning=true;
        try
        {
            var windows=new List<(IntPtr hwnd,string app,string title,string legacy)>();
            Native.EnumWindows((h,_)=> {
                if(Candidate(h) && Describe(h) is var d && d.HasValue)
                    windows.Add((h,d.Value.app,d.Value.title,d.Value.legacy));
                return true;
            },IntPtr.Zero);
            var seen=windows.Select(w=>w.hwnd).ToHashSet();
            // HWND values can be reused. Never attach an old overlay to a different process.
            foreach(var w in windows)
            {
                Native.GetWindowThreadProcessId(w.hwnd,out uint pid);
                if(trackedPids.TryGetValue(w.hwnd,out var oldPid) && oldPid!=pid) RemoveOverlay(w.hwnd);
            }
            var appCounts=windows.GroupBy(w=>w.app).ToDictionary(g=>g.Key,g=>g.Count());
            var titleCounts=windows.GroupBy(w=>TitleKey(w.app,w.title)).ToDictionary(g=>g.Key,g=>g.Count());
            ambiguous.Clear();
            foreach(var w in windows)
            {
                // Never automatically assign an old placement to one of several
                // indistinguishable windows. Live bindings are kept if already assigned.
                string key;
                if(boundKeys.TryGetValue(w.hwnd,out var existing)) key=existing;
                else if(config.Windows.ContainsKey(w.legacy) && titleCounts[TitleKey(w.app,w.title)]==1)
                {
                    // Preserve v0.1 settings by migrating an unambiguous exact-title record.
                    key=appCounts[w.app]==1?AppKey(w.app):TitleKey(w.app,w.title);
                    if(!config.Windows.ContainsKey(key)) {config.Windows[key]=config.Windows[w.legacy]; Save();}
                }
                else if(appCounts[w.app]==1) key=AppKey(w.app);
                else key=TitleKey(w.app,w.title);
                bool conflict=titleCounts[TitleKey(w.app,w.title)]>1 && appCounts[w.app]>1;
                // For identical titles, keep only explicitly bound live windows; do not
                // apply a shared saved placement to either newly discovered window.
                if(conflict && !boundKeys.ContainsKey(w.hwnd))
                {
                    key="session:"+w.hwnd.ToInt64().ToString("X");
                    ambiguous.Add(w.hwnd);
                }
                // Prevent a saved app-level placement being assigned to multiple windows.
                if(appCounts[w.app]>1 && key==AppKey(w.app) && !boundKeys.ContainsKey(w.hwnd))
                {
                    key="session:"+w.hwnd.ToInt64().ToString("X"); ambiguous.Add(w.hwnd);
                }
                boundKeys[w.hwnd]=key;
                if(!overlays.TryGetValue(w.hwnd,out var button))
                {
                    button=new LockButton(this,w.hwnd,key);
                    overlays[w.hwnd]=button;
                    Native.GetWindowThreadProcessId(w.hwnd,out uint pid);
                    trackedPids[w.hwnd]=pid;
                }
                button.UpdateCaption(Path.GetFileName(w.app),w.title);
                button.Identity=key;
                if(!Native.GetWindowRect(w.hwnd,out var rect)) continue;
                var placement=config.Windows.GetValueOrDefault(key);
                if(placement?.Locked==true && !config.Pause && !ambiguous.Contains(w.hwnd))
                { Enforce(w.hwnd,false); Native.GetWindowRect(w.hwnd,out rect); }
                button.RefreshState(placement?.Locked==true,config.ColorLocks);
                int x=rect.Right-180; int y=rect.Top+7;
                bool show=config.ShowButtons && !Native.IsIconic(w.hwnd) && !Native.IsZoomed(w.hwnd) && rect.Width>200;
                button.Location=new Point(x,y);
                if(!show) button.Hide();
                else if(!startupVisibilityTimer.Enabled && !button.Visible)
                {
                    var hit=Native.WindowFromPoint(new Point(x+13,y+12));
                    if(hit!=IntPtr.Zero && Native.GetAncestor(hit,2)==w.hwnd) button.Show();
                }
                // One-time startup visibility check, not continuous hide/show polling.
            }
            foreach(var h in overlays.Keys.Where(h=>!seen.Contains(h)).ToList())
            { RemoveOverlay(h); }
        }
        finally { scanning=false; }
    }
    public void Toggle(IntPtr h,string key)
    {
        if(!Native.GetWindowRect(h,out var r)) return;
        if(config.Windows.TryGetValue(key,out var p) && p.Locked) p.Locked=false;
        else
        {
            p=new Placement { Locked=true, Monitor=Screen.FromHandle(h).DeviceName, X=r.Left,Y=r.Top,Width=r.Width,Height=r.Height };
            config.Windows[key]=p;
        }
        ambiguous.Remove(h); Save(); Scan();
    }
    public HomeLayout CaptureHomeLayout()
    {
        // Refresh the list of supported application windows.
        Scan();

        var layout = new HomeLayout();

        // WA-302-03B: Map Windows displays to physical monitors.
        var nativeProvider = new NativeDisplayIdentityProvider();

        var physicalDisplays = nativeProvider.GetActiveDisplays();

        var physicalBySource = physicalDisplays
            .Where(d => !string.IsNullOrWhiteSpace(d.SourceDeviceName))
            .GroupBy(d => d.SourceDeviceName!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() == 1)
            .ToDictionary(
                g => g.Key,
                g => g.Single(),
                StringComparer.OrdinalIgnoreCase);

        // Capture the current monitor arrangement.
        foreach (var screen in Screen.AllScreens)
        {
            physicalBySource.TryGetValue(
                screen.DeviceName,
                out var physical);

            layout.Monitors.Add(new HomeMonitor
            {
                DeviceName = screen.DeviceName,

                DevicePath = physical?.DevicePath,
                FriendlyName = physical?.FriendlyName,

                EdidManufacturerId = physical?.EdidManufacturerId,
                EdidProductCodeId = physical?.EdidProductCodeId,

                X = screen.Bounds.X,
                Y = screen.Bounds.Y,
                Width = screen.Bounds.Width,
                Height = screen.Bounds.Height,

                IsPrimary = screen.Primary
            });
        }

        // Capture supported application windows.
        foreach (var entry in overlays.ToArray())
        {
            IntPtr hwnd = entry.Key;
            LockButton button = entry.Value;

            if (!Native.IsWindow(hwnd))
                continue;

            if (!Native.IsWindowVisible(hwnd))
                continue;

            if (Native.IsIconic(hwnd) || Native.IsZoomed(hwnd))
                continue;

            // Skip windows with ambiguous identities.
            if (ambiguous.Contains(hwnd))
                continue;

            Native.GetWindowThreadProcessId(hwnd, out uint pid);

            if (!trackedPids.TryGetValue(hwnd, out uint expectedPid)
                || pid != expectedPid)
                continue;

            if (!Native.GetWindowRect(hwnd, out var rect))
                continue;

            var description = Describe(hwnd);

            if (!description.HasValue)
                continue;

            string key = button.Identity;

            bool locked =
                config.Windows.TryGetValue(key, out var placement)
                && placement.Locked;

            layout.Windows.Add(new HomeWindow
            {
                ApplicationPath = description.Value.app,
                WindowTitle = description.Value.title,
                MonitorDeviceName =
                    Screen.FromHandle(hwnd).DeviceName,

                X = rect.Left,
                Y = rect.Top,
                Width = rect.Width,
                Height = rect.Height,

                WasLocked = locked
            });
        }

        return layout;
    }
    public void SaveHomeLayout()
    {
        var confirmation = MessageBox.Show(
            "Save the current window arrangement as your Home Layout?\n\n" +
            "This will replace your previously saved Home Layout.\n\n" +
            "No windows will be moved.",
            "WindowAnchor - Save Home Layout",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirmation != DialogResult.Yes)
            return;

        try
        {
            HomeLayout layout = CaptureHomeLayout();

            if (layout.Monitors.Count == 0)
                throw new InvalidOperationException(
                    "No active monitors were detected.");

            if (layout.Windows.Count == 0)
                throw new InvalidOperationException(
                    "No supported application windows were captured.");

            homeLayoutStore.Save(layout);

            MessageBox.Show(
                $"Home Layout saved successfully.\n\n" +
                $"Monitors: {layout.Monitors.Count}\n" +
                $"Windows: {layout.Windows.Count}\n\n" +
                "Physical monitor identity matching is not yet enabled.",
                "WindowAnchor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Unable to save Home Layout:\n\n" + ex.Message,
                "WindowAnchor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
    private List<(
    IntPtr Handle,
    string ApplicationPath,
    string WindowTitle)> GetLiveWindowsForRestoration()
    {
        var windows = new List<(
            IntPtr Handle,
            string ApplicationPath,
            string WindowTitle)>();

        Native.EnumWindows((hwnd, _) =>
        {
            if (!Candidate(hwnd))
                return true;

            var description = Describe(hwnd);

            if (!description.HasValue)
                return true;

            windows.Add((
                hwnd,
                description.Value.app,
                description.Value.title));

            return true;
        }, IntPtr.Zero);

        return windows;
    }
    public void PreviewHomeLayout()
    {
        try
        {
            var layout = homeLayoutStore.Load();

            if (layout is null)
            {
                MessageBox.Show(
                    "No saved Home Layout exists.",
                    "WindowAnchor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            var builder = new HomeRestorationPreviewBuilder();
            var windows = builder.Build(layout);

            if (windows.Count == 0)
            {
                MessageBox.Show(
                    "The saved Home Layout contains no windows.",
                    "WindowAnchor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            var liveWindows = GetLiveWindowsForRestoration();
            var matcher = new HomeWindowMatcher();

            var summary = string.Join(
                Environment.NewLine,
                layout.Windows.Select(saved =>
                {
                    var match = matcher.Match(saved, liveWindows);

                    string status = match.Status switch
                    {
                        HomeWindowMatchStatus.Matched => "Ready",
                        HomeWindowMatchStatus.NotFound => "Not found",
                        HomeWindowMatchStatus.Ambiguous => "Ambiguous",
                        _ => "Unknown"
                    };

                    return $"{saved.WindowTitle} ({saved.MonitorDeviceName}) - {status}";
                }));

            MessageBox.Show(
                $"Saved Home Layout contains {windows.Count} windows:\n\n" +
                summary,
                "WindowAnchor - Home Layout Preview",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Unable to preview Home Layout:\n\n" + ex.Message,
                "WindowAnchor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
    public void SavePosition(IntPtr h,string key)
    {
        if(!Native.GetWindowRect(h,out var r)) return;
        bool locked=config.Windows.GetValueOrDefault(key)?.Locked==true;
        config.Windows[key]=new Placement{Locked=locked,Monitor=Screen.FromHandle(h).DeviceName,X=r.Left,Y=r.Top,Width=r.Width,Height=r.Height}; Save();
    }
    public void Restore(string key,IntPtr h)
    {
        if(config.Windows.TryGetValue(key,out var p) && Screen.AllScreens.Any(s=>s.DeviceName==p.Monitor))
            Native.SetWindowPos(h,IntPtr.Zero,p.X,p.Y,p.Width,p.Height,Native.NOMOVEZORDER);
    }
    public void TogglePause() { config.Pause=!config.Pause; Save(); Scan(); }
    public void Settings()
    {
        using var form=new Form { Text="WindowAnchor Settings",Size=new Size(410,260),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false };
        var colors=new CheckBox{Text="Color-code locks (red locked, green unlocked)",Checked=config.ColorLocks,AutoSize=true,Location=new Point(20,25)};
        var visible=new CheckBox{Text="Show padlocks on supported windows",Checked=config.ShowButtons,AutoSize=true,Location=new Point(20,65)};
        var pause=new CheckBox{Text="Pause position protection",Checked=config.Pause,AutoSize=true,Location=new Point(20,105)};
        var note=new Label{Text="Right-click a padlock for window actions.\nSingle-window apps use executable identity; multiple windows use titles.",AutoSize=true,Location=new Point(20,145)};
        var ok=new Button{Text="Save",DialogResult=DialogResult.OK,Location=new Point(290,180),Width=80};
        form.Controls.AddRange(new Control[]{colors,visible,pause,note,ok}); form.AcceptButton=ok;
        if(form.ShowDialog()==DialogResult.OK){config.ColorLocks=colors.Checked;config.ShowButtons=visible.Checked;config.Pause=pause.Checked;Save();Scan();}
    }
    protected override void ExitThreadCore()
    {
	monitorManager.Dispose();
        timer.Stop(); fallback.Stop(); startupVisibilityTimer.Stop();
        foreach(var hook in eventHooks) Native.UnhookWinEvent(hook);
        eventHooks.Clear();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        foreach(var h in overlays.Keys.ToArray()) RemoveOverlay(h); tray.Visible=false; tray.Dispose(); Save(); base.ExitThreadCore();
    }
}

public sealed class LockButton : Form
{
    readonly Manager manager; readonly IntPtr target;
    bool locked,colors;
    readonly ToolStripMenuItem header;
    readonly ToolStripMenuItem windowLabel;
    public string Identity {get;set;}
    public LockButton(Manager manager,IntPtr target,string identity)
    {
        this.manager=manager;this.target=target;Identity=identity;
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=false;
        Size=new Size(27,25); BackColor=Color.FromArgb(40,40,45); Opacity=.94;
        // Make this an owned popup of its target rather than a global topmost window.
        // Owned windows follow their owner's stacking and minimize behavior.
        _=Handle;
        Native.SetWindowLongPtr(Handle,-8,target); // GWLP_HWNDPARENT
        var context=new ContextMenuStrip();
        header=new ToolStripMenuItem("Application") { Enabled=false, Font=new Font(SystemFonts.MenuFont!,FontStyle.Bold) };
        windowLabel=new ToolStripMenuItem("Window") { Enabled=false };
        context.Items.Add(header);
        context.Items.Add(windowLabel);
        context.Items.Add(new ToolStripSeparator());
        context.Items.Add("Lock / Unlock",null,(_,_)=>manager.Toggle(target,Identity));
        context.Items.Add("Save current position",null,(_,_)=>manager.SavePosition(target,Identity));
        context.Items.Add("Restore saved position",null,(_,_)=>manager.Restore(Identity,target));
        context.Items.Add("Settings...",null,(_,_)=>manager.Settings());
        context.Items.Add("Pause / Resume all locks",null,(_,_)=>manager.TogglePause());
        ContextMenuStrip=context;
        MouseClick += (_,e)=> { if(e.Button==MouseButtons.Left) manager.Toggle(target,Identity); };
        Paint += (_,e)=> { using var font=new Font("Segoe UI Symbol",13,FontStyle.Regular,GraphicsUnit.Pixel); using var brush=new SolidBrush(colors?(locked?Color.Salmon:Color.LightGreen):Color.White); e.Graphics.DrawString(locked?"🔒":"🔓",font,brush,2,3); };
    }
    public void UpdateCaption(string app,string title)
    {
        header.Text="Application: "+(string.IsNullOrWhiteSpace(app)?"Unknown":app);
        windowLabel.Text="Window: "+(title.Length>85?title[..82]+"...":title);
    }
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams { get {var cp=base.CreateParams;cp.ExStyle |= 0x08000000 | 0x00000080;
        return cp;} }
    public void RefreshState(bool isLocked,bool useColors){if(locked!=isLocked||colors!=useColors){locked=isLocked;colors=useColors;Invalidate();}}
}
