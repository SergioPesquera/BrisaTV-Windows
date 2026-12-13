// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Runtime.InteropServices;
using P = System.IntPtr;

// One backend owns the video window at a time. Never issue concurrent requests to a single-session provider.
sealed class Player : IDisposable
{
    public static bool HasMpv => File.Exists(Path.Combine(AppContext.BaseDirectory, "libmpv-2.dll"));
    readonly MpvPlayer mpv = new();
    VlcPlayer vlc;
    bool useVlc;
    public string ColorInfo => useVlc ? "" : mpv.ColorInfo;
    public string Engine => useVlc ? "VLC" : "mpv";
    public int State => useVlc ? vlc.State : mpv.State;
    public long Time => useVlc ? vlc.Time : mpv.Time;
    public long Length => useVlc ? vlc.Length : mpv.Length;
    public int HttpError => useVlc ? vlc.HttpError : mpv.HttpError;
    public bool Hardware => useVlc ? vlc.Hardware : mpv.Hardware;
    public bool D3D => useVlc ? vlc.D3D : mpv.D3D;
    public string Size => useVlc ? vlc.Size : mpv.Size;
    public VlcPlayer.Stats Metrics => useVlc ? vlc.Metrics : mpv.Metrics;
    public void Start(Channel ch, P hwnd, int volume, int buffer, bool hardware, bool preferVlc = false)
    {
        Stop();
        useVlc = false;
        if (preferVlc || !HasMpv)
        {
            vlc ??= new VlcPlayer();
            useVlc = true;
            vlc.Start(ch, hwnd, volume, buffer, hardware);
        }
        else mpv.Start(ch, hwnd, volume, buffer, hardware);
    }
    public void Volume(int v) { if (useVlc) vlc.Volume(v); else mpv.Volume(v); }
    public void Pause(bool pause) { if (useVlc) vlc.Pause(pause); else mpv.Pause(pause); }
    public void Seek(long t) { if (useVlc) vlc.Seek(t); else mpv.Seek(t); }
    public void Stop() { if (useVlc) vlc.Stop(); else mpv.Stop(); }
    public void Dispose() { mpv.Stop(); vlc?.Dispose(); }
}

sealed class MpvPlayer
{
    const string Lib = "libmpv-2.dll";
    [DllImport(Lib)] static extern P mpv_create();
    [DllImport(Lib)] static extern int mpv_initialize(P p);
    [DllImport(Lib)] static extern int mpv_set_option_string(P p, string key, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(Lib)] static extern int mpv_set_property_string(P p, string key, string value);
    [DllImport(Lib)] static extern int mpv_command(P p, P[] args);
    [DllImport(Lib)] static extern P mpv_get_property_string(P p, string key);
    [DllImport(Lib)] static extern void mpv_free(P p);
    [DllImport(Lib)] static extern void mpv_terminate_destroy(P p);
    [DllImport(Lib)] static extern P mpv_wait_event(P p, double timeout);
    [DllImport(Lib)] static extern int mpv_request_log_messages(P p, string level);
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    P handle;
    int state;
    public int HttpError { get; private set; }
    string Get(string name)
    {
        if (handle == 0) return "";
        P v = mpv_get_property_string(handle, name);
        if (v == 0) return "";
        try { return Marshal.PtrToStringUTF8(v) ?? ""; } finally { mpv_free(v); }
    }
    long Millis(string key) => double.TryParse(Get(key), NumberStyles.Float, Inv, out var d) ? (long)(1000 * d) : -1;
    int Number(string key) => int.TryParse(Get(key), out var n) ? n : 0;
    public long Time => Millis("time-pos");
    public long Length => Millis("duration");
    public string ColorInfo => Get("video-params/gamma") switch { "pq" => "   ·   HDR (PQ)", "hlg" => "   ·   HDR (HLG)", _ => "" };
    public bool Hardware => Get("hwdec-current") is not ("" or "no");
    public bool D3D => Get("hwdec-current").StartsWith("d3d11va");
    public string Size => Number("width") is int w && w > 0 ? w + " × " + Number("height") : "";
    public VlcPlayer.Stats Metrics => new() { Displayed = Number("estimated-frame-number"), Lost = Number("frame-drop-count") + Number("decoder-frame-drop-count") };
    // Drain libmpv events without waiting. Never write provider messages or URLs to a log.
    public int State
    {
        get
        {
            if (handle == 0) return 0;
            for (int i = 0; i < 256; i++)
            {
                var evt = mpv_wait_event(handle, 0);
                if (evt == 0) break;
                int id = Marshal.ReadInt32(evt);
                if (id == 0) break;
                var data = Marshal.ReadIntPtr(evt, 16);
                switch (id)
                {
                    case 1: state = 7; break; // shutdown
                    case 2:
                        if (data == 0) break;
                        string message = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data, 16)) ?? "";
                        if (message.Contains("HTTP", StringComparison.OrdinalIgnoreCase) || message.Contains("Server returned", StringComparison.OrdinalIgnoreCase))
                            foreach (int code in new[] { 401, 403, 404, 429, 503 })
                                if (message.Contains(" " + code + " ") || message.Contains(" " + code + "\n")) HttpError = code;
                        break;
                    case 6: state = 1; break;
                    case 7:
                        int reason = data == 0 ? -1 : Marshal.ReadInt32(data);
                        state = reason switch { 0 => 6, 5 => 1, _ => 7 }; break;
                    case 8: state = 2; break;
                    case 21: state = 3; HttpError = 0; break;
                }
            }
            if (state == 3 && Get("pause") == "yes") return 4;
            return state;
        }
    }
    void Option(string key, string value, bool required = false)
    {
        if (mpv_set_option_string(handle, key, value) < 0 && required) throw new InvalidOperationException(key);
    }
    void Command(params string[] args)
    {
        var argv = new P[args.Length + 1];
        try
        {
            for (int i = 0; i < args.Length; i++) argv[i] = Marshal.StringToCoTaskMemUTF8(args[i]);
            if (mpv_command(handle, argv) < 0) throw new InvalidOperationException("mpv");
        }
        finally { foreach (var p in argv) Marshal.FreeCoTaskMem(p); }
    }
    public void Start(Channel ch, P hwnd, int volume, int buffer, bool hardware)
    {
        Stop(); HttpError = 0;
        handle = mpv_create();
        if (handle == 0) throw new InvalidOperationException();
        try
        {
            Option("config", "no"); Option("load-scripts", "no"); Option("ytdl", "no"); Option("terminal", "no");
            Option("input-default-bindings", "no"); Option("input-vo-keyboard", "no");
            Option("osc", "no"); Option("osd-level", "0"); Option("sub-auto", "no"); Option("audio-file-auto", "no");
            Option("save-position-on-quit", "no"); Option("watch-later-options", "");
            Option("wid", hwnd.ToInt64().ToString(Inv), true);
            Option("vo", "gpu-next", true); Option("gpu-api", "d3d11", true);
            Option("gpu-context", "d3d11"); Option("target-colorspace-hint", "auto");
            Option("hwdec", hardware ? "d3d11va,d3d11va-copy" : "no", true);
            Option("deinterlace", "auto"); Option("interpolation", "no");
            Option("network-timeout", "10"); Option("cache", "yes"); Option("cache-pause", "yes");
            Option("cache-pause-initial", "yes");
            Option("cache-pause-wait", (buffer / 1000.0).ToString("0.###", Inv));
            Option("demuxer-readahead-secs", (buffer / 1000.0 + 2).ToString("0.###", Inv));
            Option("demuxer-max-bytes", "64MiB"); Option("demuxer-max-back-bytes", "8MiB");
            Option("volume", volume.ToString(Inv)); Option("volume-max", "100");
            if (ch.Agent.Length > 0) Option("user-agent", ch.Agent);
            if (Library.Web(ch.Referrer)) Option("referrer", ch.Referrer);
            if (mpv_initialize(handle) < 0) throw new InvalidOperationException();
            mpv_request_log_messages(handle, "warn"); state = 1;
            Command("loadfile", ch.Url);
        }
        catch { Stop(); throw; }
    }
    public void Volume(int v) { if (handle != 0) mpv_set_property_string(handle, "volume", v.ToString(Inv)); }
    public void Pause(bool v) { if (handle != 0) mpv_set_property_string(handle, "pause", v ? "yes" : "no"); }
    public void Seek(long t) { if (handle != 0) mpv_set_property_string(handle, "time-pos", (t / 1000.0).ToString("0.###", Inv)); }
    public void Stop() { var p = handle; handle = 0; state = 0; if (p != 0) mpv_terminate_destroy(p); }
}
