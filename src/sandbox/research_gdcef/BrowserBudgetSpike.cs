/*
      |\      _,,,---,,_
ZZZzz /,`.-'`'    -.  ;-;;,_
     |,4-  ) )-,_. ,\ (  `'-'
    '---''(_/--'  `-'\_)
*/

using System.Net;
using System.Net.Sockets;

namespace Sanctuary.Sandbox;

/// <summary>
/// Spike for docs/sanctuary/migration_notes/scroll_rendering.md ("Spike before committing").
/// Answers, on this machine and this gdcef build:
///   0. what CefTexture2D (and any other Cef class) exposes: methods, properties, signals;
///   1. whether a browser's texture can be read back into an Image (the Snapshot state), and how fast;
///   2. what a browser really costs in memory (CEF child processes, read from /proc);
///   3. how long a browser takes from creation to first painted content, and until the image
///      settles (stops changing: fonts and images in), which is when a snapshot is worth taking;
///   4. whether accelerated OSR is supported, and what it changes.
///
/// Keys: 1 / 5 / 0 add 1 / 5 / 20 browsers · A toggle accelerated OSR for the NEXT browsers ·
/// R readback benchmark on all browsers · M memory breakdown per CEF process ·
/// X shut all browsers down · D dump the API again.
/// Every line of output starts with 🧪, so the console can be filtered.
/// </summary>
public partial class BrowserBudgetSpike : Node3D
{
    // Same aspect as the scroll plane mesh (0.625 x 1).
    [Export] public Vector2I NoteSize { get; set; } = new(800, 1280);
    [Export] public bool AcceleratedOsr { get; set; }
    [Export] public float MemorySampleSeconds { get; set; } = 3f;
    [Export] public int PngsToSave { get; set; } = 3;
    [Export] public Label? Hud { get; set; }

    const string CefClass = "CefTexture2D";
    const string BuiltUi = "res://moon/browser/dist/";
    const int UiDevServerPort = 9001;
    const string NotePage = "components/note/note.html";
    // "#debug" fills the note with lorem ipsum. Not "#editable": a focused editor blinks its
    // caret, so the image would never settle. Snapshots are of notes at rest anyway.
    const string NoteDebugFragment = "#debug";
    const int Columns = 5;
    const double ProbeIntervalSeconds = 0.25;
    const double ProbeTimeoutSeconds = 30;

    readonly List<SpikeBrowser> _browsers = new();
    string _url = "";
    int _nextIndex;
    int _pngsSaved;
    double _memoryClock;
    long _lastPssKb = -1;
    int _lastMeasuredCount = -1;

    sealed class SpikeBrowser
    {
        public int Index;
        public Texture2D Texture = null!;
        public StandardMaterial3D Material = null!;
        public MeshInstance3D Mesh = null!;
        public bool Accelerated;
        public ulong CreatedUsec;
        public ulong? FirstContentUsec;
        // "Settled" = the readback stopped changing (fonts and images in), which is when a
        // snapshot is worth keeping. First content can be half-painted: text missing until
        // web fonts load.
        public ulong? SettledUsec;
        public int LastHash;
        public ulong LastChangeUsec;
        public bool SawLoading;
        public ulong? LoadEndUsec;
        public bool SavePngs;
        public bool TimedOut;
        public double NextProbeAt;
        public readonly Dictionary<string, ulong> FirstSignalUsec = new();
    }

    public override void _Ready()
    {
        OpenLogFile();
        Log($"run started {Time.GetDatetimeStringFromSystem()}");
        _url = ResolveUiRoot() + NotePage + NoteDebugFragment;
        Log($"url: {_url}");
        Log($"note texture size: {NoteSize}");
        LogMachine();
        DumpApi();
        LogAcceleratedSupport();
        LogMemory(force: true);
        Log("keys: 1/5/0 add 1/5/20 · A accel toggle · R readback bench · M memory breakdown · X clear · D dump");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.PhysicalKeycode)
        {
            case Key.Key1: AddBrowsers(1); break;
            case Key.Key5: AddBrowsers(5); break;
            case Key.Key0: AddBrowsers(20); break;
            case Key.A:
                AcceleratedOsr = !AcceleratedOsr;
                Log($"accelerated OSR for the next browsers: {AcceleratedOsr}");
                break;
            case Key.R: ReadbackBenchmark(); break;
            case Key.M: LogMemoryBreakdown(); break;
            case Key.X: ClearBrowsers(); break;
            case Key.D: DumpApi(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        foreach (SpikeBrowser b in _browsers)
        {
            PollLoading(b);
            if (b.SettledUsec is not null || b.TimedOut || now < b.NextProbeAt)
                continue;
            b.NextProbeAt = now + ProbeIntervalSeconds;
            ProbeForContent(b);
        }

        if (Hud is not null)
        {
            int painted = _browsers.Count(b => b.FirstContentUsec is not null);
            int settled = _browsers.Count(b => b.SettledUsec is not null);
            Hud.Text =
                $"browsers {_browsers.Count} · painted {painted} · settled {settled} · next accelerated OSR {AcceleratedOsr}\n" +
                "1 / 5 / 0  add 1 / 5 / 20 browsers\n" +
                "A  toggle accelerated OSR · R  readback bench · M  memory breakdown\n" +
                "X  shut all down · D  dump API      (results in the console, 🧪 lines)";
        }

        _memoryClock += delta;
        if (_memoryClock >= MemorySampleSeconds)
        {
            _memoryClock = 0;
            LogMemory(force: false);
        }
    }

    public override void _ExitTree()
    {
        ClearBrowsers();
        _logFile?.Dispose();
        _logFile = null;
    }

    // ---------------------------------------------------------------- 0. API dump

    void DumpApi()
    {
        string[] cefClasses = ClassDB.GetClassList()
            .Where(c => c.Contains("Cef", StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c)
            .ToArray();
        Log($"Cef classes: {string.Join(", ", cefClasses)}");

        foreach (string cls in cefClasses)
        {
            Log($"── {cls} (parent {ClassDB.GetParentClass(cls)})");
            foreach (var m in ClassDB.ClassGetMethodList(cls, true))
                Log($"   method  {m["name"]}({FormatArgs(m["args"].AsGodotArray())})");
            foreach (var p in ClassDB.ClassGetPropertyList(cls, true))
                Log($"   prop    {p["name"]} : {(Variant.Type)p["type"].AsInt32()}");
            foreach (var s in ClassDB.ClassGetSignalList(cls, true))
                Log($"   signal  {s["name"]}({FormatArgs(s["args"].AsGodotArray())})");
        }

        string[] singletons = Engine.GetSingletonList()
            .Where(s => s.ToString().Contains("Cef", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.ToString())
            .ToArray();
        Log($"Cef engine singletons: {(singletons.Length == 0 ? "none" : string.Join(", ", singletons))}");
    }

    static string FormatArgs(Godot.Collections.Array args) =>
        string.Join(", ", args.Select(a =>
        {
            var d = a.AsGodotDictionary();
            return $"{d["name"]}: {(Variant.Type)d["type"].AsInt32()}";
        }));

    // ---------------------------------------------------------------- 4. accelerated OSR

    void LogAcceleratedSupport()
    {
        // The names come from strings in libgdcef.so; where (and whether) they live is part of the spike.
        string[] names =
        {
            "accelerated_osr_supported", "is_accelerated_osr_supported", "get_accelerated_osr_supported",
            "accelerated_osr_support_diagnostic", "get_accelerated_osr_support_diagnostic",
        };

        Texture2D probe = ClassDB.Instantiate(CefClass).As<Texture2D>();
        if (probe is null)
        {
            Log($"!! could not instantiate {CefClass}; is the godot_cef addon enabled?");
            return;
        }

        bool found = false;
        foreach (string name in names)
        {
            if (TryRead(probe, name, out Variant value))
            {
                Log($"accel: {CefClass}.{name} = {value}");
                found = true;
            }
        }
        foreach (string singleton in Engine.GetSingletonList().Select(s => s.ToString()))
        {
            if (!singleton.Contains("Cef", StringComparison.OrdinalIgnoreCase))
                continue;
            GodotObject s = Engine.GetSingleton(singleton);
            foreach (string name in names)
            {
                if (TryRead(s, name, out Variant value))
                {
                    Log($"accel: {singleton}.{name} = {value}");
                    found = true;
                }
            }
        }
        if (!found)
            Log("accel: no support/diagnostic member found on the texture or Cef singletons; check the dump");

        // The probe never got a url, but shut it down anyway in case instantiating started anything.
        if (probe.HasMethod("shutdown"))
            probe.Call("shutdown");
    }

    // ---------------------------------------------------------------- browsers

    void AddBrowsers(int count)
    {
        for (int i = 0; i < count; i++)
        {
            SpikeBrowser? b = CreateBrowser(_nextIndex++);
            if (b is not null)
                _browsers.Add(b);
        }
        Log($"browsers: {_browsers.Count} (added {count}, accelerated OSR {AcceleratedOsr})");
    }

    SpikeBrowser? CreateBrowser(int index)
    {
        Texture2D texture = ClassDB.Instantiate(CefClass).As<Texture2D>();
        if (texture is null)
        {
            Log($"!! could not instantiate {CefClass}");
            return null;
        }

        var b = new SpikeBrowser
        {
            Index = index,
            Texture = texture,
            Accelerated = AcceleratedOsr,
            CreatedUsec = Time.GetTicksUsec(),
            SavePngs = _pngsSaved++ < PngsToSave,
        };

        ConnectAllSignals(b);

        texture.Set("enable_accelerated_osr", AcceleratedOsr);
        texture.Set("texture_size", NoteSize);
        texture.Set("url", _url);

        // One material per browser: the scroll plane's shared .tres would show the same texture
        // on every plane.
        b.Material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            AlbedoTexture = texture,
        };
        b.Mesh = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.625f, 1f) },
            MaterialOverride = b.Material,
            Position = GridPosition(index),
            Name = $"browser_{index}",
        };
        AddChild(b.Mesh);
        return b;
    }

    static Vector3 GridPosition(int index)
    {
        int col = index % Columns;
        int row = (index / Columns) % 5;
        int layer = index / (Columns * 5);
        return new Vector3((col - (Columns - 1) / 2f) * 0.8f, 0.5f + row * 1.15f, -layer * 0.3f);
    }

    void ConnectAllSignals(SpikeBrowser b)
    {
        foreach (var s in ClassDB.ClassGetSignalList(CefClass, true))
        {
            string name = s["name"].AsString();
            int argc = s["args"].AsGodotArray().Count;
            void Seen(string detail)
            {
                if (b.FirstSignalUsec.ContainsKey(name))
                    return;
                ulong t = Time.GetTicksUsec() - b.CreatedUsec;
                b.FirstSignalUsec[name] = t;
                Log($"#{b.Index} signal {name} first at {Ms(t)} {detail}");
            }

            Callable? callable = argc switch
            {
                0 => Callable.From(() => Seen("")),
                1 => Callable.From<Variant>(a => Seen($"({Short(a)})")),
                2 => Callable.From<Variant, Variant>((a, c) => Seen($"({Short(a)}, {Short(c)})")),
                3 => Callable.From<Variant, Variant, Variant>((a, c, d) => Seen($"({Short(a)}, {Short(c)}, {Short(d)})")),
                4 => Callable.From<Variant, Variant, Variant, Variant>((a, c, d, e) => Seen($"({Short(a)}, …)")),
                _ => null,
            };
            if (callable is null)
            {
                Log($"   (not listening to {name}: {argc} args)");
                continue;
            }
            b.Texture.Connect(name, callable.Value);
        }
    }

    void ClearBrowsers()
    {
        if (_browsers.Count == 0)
            return;
        foreach (SpikeBrowser b in _browsers)
        {
            b.Material.AlbedoTexture = null;
            if (b.Texture.HasMethod("shutdown"))
                b.Texture.Call("shutdown");
            b.Mesh.QueueFree();
        }
        Log($"cleared {_browsers.Count} browsers; watch the memory fall (or not)");
        _browsers.Clear();
        _lastMeasuredCount = -1;
    }

    // ---------------------------------------------------------------- 1 + 3. readback, first content

    bool _loggedReadbackRoute;

    // CefTexture2D has no load signals (they exist only on the Control-based CefTexture), so
    // poll is_loading() and log when it first goes true -> false.
    void PollLoading(SpikeBrowser b)
    {
        if (b.LoadEndUsec is not null)
            return;
        bool loading = b.Texture.Call("is_loading").AsBool();
        if (loading)
        {
            b.SawLoading = true;
        }
        else if (b.SawLoading)
        {
            b.LoadEndUsec = Time.GetTicksUsec() - b.CreatedUsec;
            Log($"#{b.Index} is_loading went false at {Ms(b.LoadEndUsec.Value)}");
        }
    }

    void ProbeForContent(SpikeBrowser b)
    {
        ulong now = Time.GetTicksUsec();
        double ageSeconds = (now - b.CreatedUsec) / 1_000_000.0;
        if (ageSeconds > ProbeTimeoutSeconds)
        {
            b.TimedOut = true;
            string what = b.FirstContentUsec is null ? "painted content" : "a settled image";
            Log($"#{b.Index} !! no {what} after {ProbeTimeoutSeconds}s (accel {b.Accelerated})");
            return;
        }

        (Image? image, ulong readUsec) = ReadImage(b);
        if (image is null || IsBlank(image))
            return;

        int hash = HashImage(image);
        if (b.FirstContentUsec is null)
        {
            b.FirstContentUsec = now - b.CreatedUsec;
            b.LastHash = hash;
            b.LastChangeUsec = now;
            Log($"#{b.Index} first content at {Ms(b.FirstContentUsec.Value)} · readback {Ms(readUsec)} · " +
                $"{image.GetWidth()}x{image.GetHeight()} {image.GetFormat()} · accel {b.Accelerated}");
            if (b.SavePngs)
                SavePng(b, image, "first");
            return;
        }

        if (hash != b.LastHash)
        {
            b.LastHash = hash;
            b.LastChangeUsec = now;
            return;
        }

        // Unchanged for SettleSeconds: call it settled, timed at the last change.
        if ((now - b.LastChangeUsec) / 1_000_000.0 < SettleSeconds)
            return;
        b.SettledUsec = b.LastChangeUsec - b.CreatedUsec;
        Log($"#{b.Index} settled at {Ms(b.SettledUsec.Value)} (first content {Ms(b.FirstContentUsec.Value)}, " +
            $"is_loading false {(b.LoadEndUsec is null ? "never seen" : Ms(b.LoadEndUsec.Value))}) · readback {Ms(readUsec)}");
        if (b.SavePngs)
            SavePng(b, image, "settled");
    }

    const double SettleSeconds = 1.0;

    // Texture2D.GetImage() comes back empty for CefTexture2D; the RenderingServer route works.
    (Image? image, ulong readUsec) ReadImage(SpikeBrowser b)
    {
        if (b.Texture.GetWidth() == 0)
            return (null, 0);

        ulong start = Time.GetTicksUsec();
        Image? image = RenderingServer.Texture2DGet(b.Texture.GetRid());
        ulong readUsec = Time.GetTicksUsec() - start;
        if (image is null || image.IsEmpty())
        {
            if (!_loggedReadbackRoute)
            {
                _loggedReadbackRoute = true;
                Log($"#{b.Index} RenderingServer.Texture2DGet returned nothing (accel {b.Accelerated})");
            }
            return (null, readUsec);
        }
        return (image, readUsec);
    }

    static int HashImage(Image image)
    {
        byte[] data = image.GetData();
        var hash = new HashCode();
        for (int i = 0; i < data.Length; i += 61)
            hash.Add(data[i]);
        return hash.ToHashCode();
    }

    // Uniform over a 16x16 sample grid = nothing painted yet.
    static bool IsBlank(Image image)
    {
        if (image.IsCompressed())
            return false;
        int w = image.GetWidth(), h = image.GetHeight();
        Color first = image.GetPixel(0, 0);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                if (!image.GetPixel(x * (w - 1) / 15, y * (h - 1) / 15).IsEqualApprox(first))
                    return false;
        return true;
    }

    void SavePng(SpikeBrowser b, Image image, string stage)
    {
        string dir = ProjectSettings.GlobalizePath("user://spike");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        string path = $"{dir}/browser_{b.Index}_{(b.Accelerated ? "accel" : "sw")}_{stage}.png";
        Error err = image.SavePng(path);
        Log(err == Error.Ok ? $"#{b.Index} saved {path}" : $"#{b.Index} !! SavePng failed: {err}");
    }

    void ReadbackBenchmark()
    {
        var times = new List<double>();
        int empty = 0, blank = 0;
        foreach (SpikeBrowser b in _browsers)
        {
            (Image? image, ulong readUsec) = ReadImage(b);
            times.Add(readUsec / 1000.0);
            if (image is null) empty++;
            else if (IsBlank(image)) blank++;
        }
        if (times.Count == 0)
        {
            Log("readback bench: no browsers");
            return;
        }
        Log($"readback bench over {times.Count}: avg {times.Average():F2} ms · min {times.Min():F2} · " +
            $"max {times.Max():F2} · empty {empty} · blank {blank}");
    }

    // ---------------------------------------------------------------- 2. memory

    void LogMachine()
    {
        var info = OS.GetMemoryInfo();
        Log($"machine: physical {Mb(info["physical"].AsInt64())} · available {Mb(info["available"].AsInt64())} · " +
            $"free {Mb(info["free"].AsInt64())} · renderer {RenderingServer.GetVideoAdapterName()} " +
            $"({RenderingServer.GetCurrentRenderingDriverName()}) · display {DisplayServer.GetName()}");
    }

    void LogMemory(bool force)
    {
        if (!OperatingSystem.IsLinux())
        {
            if (force) Log("memory: /proc measurement is Linux only");
            return;
        }

        ProcSnapshot snap = ProcSnapshot.Take(OS.GetProcessId());
        bool changed = Math.Abs(snap.CefPssKb - _lastPssKb) > 1024 || _browsers.Count != _lastMeasuredCount;
        if (!force && !changed)
            return;

        string perBrowser = _browsers.Count > 0 ? $" · {snap.CefPssKb / 1024.0 / _browsers.Count:F1} MB/browser" : "";
        string delta = _lastPssKb >= 0 ? $" · Δ {(snap.CefPssKb - _lastPssKb) / 1024.0:+0.0;-0.0} MB" : "";
        long available = OS.GetMemoryInfo()["available"].AsInt64();
        Log($"memory: {_browsers.Count} browsers · {snap.CefProcesses.Count} CEF processes · " +
            $"CEF PSS {snap.CefPssKb / 1024.0:F1} MB (RSS {snap.CefRssKb / 1024.0:F1}){perBrowser}{delta} · " +
            $"godot PSS {snap.SelfPssKb / 1024.0:F1} MB · available {Mb(available)}");

        _lastPssKb = snap.CefPssKb;
        _lastMeasuredCount = _browsers.Count;
    }

    void LogMemoryBreakdown()
    {
        if (!OperatingSystem.IsLinux())
            return;
        ProcSnapshot snap = ProcSnapshot.Take(OS.GetProcessId());
        Log($"breakdown: {snap.CefProcesses.Count} CEF processes (descendants of {OS.GetProcessId()} or named gdcef_helper)");
        foreach (var group in snap.CefProcesses.GroupBy(p => p.Type).OrderBy(g => g.Key))
            Log($"   {group.Key,-16} ×{group.Count(),-3} PSS {group.Sum(p => p.PssKb) / 1024.0,8:F1} MB · " +
                $"each {string.Join(" ", group.Select(p => $"{p.PssKb / 1024.0:F0}"))}");
        LogMemory(force: true);
    }

    sealed record ProcInfo(int Pid, string Type, long RssKb, long PssKb);

    sealed class ProcSnapshot
    {
        public readonly List<ProcInfo> CefProcesses = new();
        public long CefRssKb => CefProcesses.Sum(p => p.RssKb);
        public long CefPssKb => CefProcesses.Sum(p => p.PssKb);
        public long SelfPssKb;

        public static ProcSnapshot Take(int selfPid)
        {
            var snap = new ProcSnapshot();
            var parentOf = new Dictionary<int, int>();
            foreach (string dir in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(dir), out int pid))
                    continue;
                try
                {
                    // Fields after the last ')' (comm may contain spaces): state ppid ...
                    string stat = File.ReadAllText($"{dir}/stat");
                    string[] rest = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
                    parentOf[pid] = int.Parse(rest[1]);
                }
                catch (Exception) { /* process gone or not readable */ }
            }

            var cef = new HashSet<int>();
            foreach (int pid in parentOf.Keys)
            {
                if (pid != selfPid && IsDescendant(pid, selfPid, parentOf))
                    cef.Add(pid);
                else if (ReadCmdline(pid).Contains("gdcef_helper"))
                    cef.Add(pid); // in case a double fork reparented it away from us
            }

            foreach (int pid in cef)
            {
                (long rss, long pss) = ReadRollup(pid);
                if (rss == 0 && pss == 0)
                    continue;
                snap.CefProcesses.Add(new ProcInfo(pid, ProcessType(ReadCmdline(pid)), rss, pss));
            }
            snap.SelfPssKb = ReadRollup(selfPid).pss;
            return snap;
        }

        static bool IsDescendant(int pid, int ancestor, Dictionary<int, int> parentOf)
        {
            for (int depth = 0; depth < 64 && parentOf.TryGetValue(pid, out int parent); depth++)
            {
                if (parent == ancestor) return true;
                if (parent <= 1) return false;
                pid = parent;
            }
            return false;
        }

        static string ReadCmdline(int pid)
        {
            try { return File.ReadAllText($"/proc/{pid}/cmdline").Replace('\0', ' '); }
            catch (Exception) { return ""; }
        }

        static string ProcessType(string cmdline)
        {
            const string flag = "--type=";
            int i = cmdline.IndexOf(flag, StringComparison.Ordinal);
            if (i < 0) return "browser/other";
            int end = cmdline.IndexOf(' ', i);
            string type = end < 0 ? cmdline[(i + flag.Length)..] : cmdline[(i + flag.Length)..end];
            if (type == "utility")
            {
                int sub = cmdline.IndexOf("--utility-sub-type=", StringComparison.Ordinal);
                if (sub >= 0)
                {
                    int subEnd = cmdline.IndexOf(' ', sub);
                    string subType = subEnd < 0 ? cmdline[(sub + 19)..] : cmdline[(sub + 19)..subEnd];
                    return "utility:" + subType.Split('.').Last();
                }
            }
            return type;
        }

        static (long rss, long pss) ReadRollup(int pid)
        {
            try
            {
                long rss = 0, pss = 0;
                foreach (string line in File.ReadLines($"/proc/{pid}/smaps_rollup"))
                {
                    if (line.StartsWith("Rss:")) rss = ParseKb(line);
                    else if (line.StartsWith("Pss:")) pss = ParseKb(line);
                }
                return (rss, pss);
            }
            catch (Exception) { return (0, 0); }
        }

        static long ParseKb(string line) =>
            long.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);
    }

    // ---------------------------------------------------------------- helpers

    static bool TryRead(GodotObject target, string name, out Variant value)
    {
        value = default;
        if (target.HasMethod(name))
        {
            int argc = target.GetMethodArgumentCount(name);
            if (argc != 0)
                return false;
            value = target.Call(name);
            return true;
        }
        foreach (var p in target.GetPropertyList())
        {
            if (p["name"].AsString() == name)
            {
                value = target.Get(name);
                return true;
            }
        }
        return false;
    }

    static string ResolveUiRoot()
    {
        if (OS.IsDebugBuild() && IsUiDevServerUp())
            return $"http://127.0.0.1:{UiDevServerPort}/";
        if (!Godot.FileAccess.FileExists(BuiltUi + NotePage))
            Log($"!! UI not built: {BuiltUi + NotePage} is missing (npm run build in ui/, or npm run dev)");
        return BuiltUi;
    }

    static bool IsUiDevServerUp()
    {
        using TcpClient client = new();
        try
        {
            return client.ConnectAsync(IPAddress.Loopback, UiDevServerPort).Wait(100);
        }
        catch (Exception e) when (e is AggregateException or SocketException)
        {
            return false;
        }
    }

    static string Short(Variant v)
    {
        string s = v.ToString();
        return s.Length > 80 ? s[..80] + "…" : s;
    }

    static string Ms(ulong usec) => $"{usec / 1000.0:F1} ms";

    static string Mb(long bytes) => $"{bytes / 1024.0 / 1024.0:F0} MB";

    // Every line also goes to user://spike/spike.log (truncated on each run), so results can be
    // read straight from disk instead of copied out of the console.
    static StreamWriter? _logFile;

    static void OpenLogFile()
    {
        string dir = ProjectSettings.GlobalizePath("user://spike");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        _logFile = new StreamWriter($"{dir}/spike.log", append: false) { AutoFlush = true };
    }

    static void Log(string message)
    {
        string line = $"🧪 {message}";
        Print(line);
        _logFile?.WriteLine($"{Time.GetTicksMsec() / 1000.0,8:F2}s {line}");
    }
}

/* created at 2026-11-02, Mon, 15:37 🌊 */
/* dreamy guardian ASCII kitty by Felix Lee, found at asciiart.eu 🐱‍👤 */
