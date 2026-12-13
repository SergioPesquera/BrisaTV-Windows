// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
using P = System.IntPtr;
sealed class VlcPlayer : IDisposable
{
    const string Lib = "libvlc.dll";
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);
    [DllImport(Lib)] static extern P libvlc_new(int n, P[] a);
    [DllImport(Lib)] static extern void libvlc_release(P p);
    [DllImport(Lib)] static extern P libvlc_media_player_new(P p);
    [DllImport(Lib)] static extern void libvlc_media_player_release(P p);
    [DllImport(Lib)] static extern P libvlc_media_new_location(P p, [MarshalAs(UnmanagedType.LPUTF8Str)] string url);
    [DllImport(Lib)] static extern void libvlc_media_add_option(P p, [MarshalAs(UnmanagedType.LPUTF8Str)] string s);
    [DllImport(Lib)] static extern void libvlc_media_release(P p);
    [DllImport(Lib)] static extern void libvlc_media_player_set_media(P p, P m);
    [DllImport(Lib)] static extern void libvlc_media_player_set_hwnd(P p, P h);
    [DllImport(Lib)] static extern void libvlc_video_set_mouse_input(P p, uint v);
    [DllImport(Lib)] static extern void libvlc_video_set_key_input(P p, uint v);
    [DllImport(Lib)] static extern int libvlc_media_player_play(P p);
    [DllImport(Lib)] static extern void libvlc_media_player_stop(P p);
    [DllImport(Lib)] static extern void libvlc_media_player_set_pause(P p, int v);
    [DllImport(Lib)] static extern int libvlc_media_player_get_state(P p);
    [DllImport(Lib)] static extern long libvlc_media_player_get_time(P p);
    [DllImport(Lib)] static extern long libvlc_media_player_get_length(P p);
    [DllImport(Lib)] static extern void libvlc_media_player_set_time(P p, long t);
    [DllImport(Lib)] static extern int libvlc_audio_set_volume(P p, int v);
    [DllImport(Lib)] static extern int libvlc_video_get_size(P p, uint idx, out uint w, out uint h);
    [DllImport(Lib)] static extern void libvlc_log_set(P p, Logger cb, P data);
    [DllImport(Lib)] static extern void libvlc_log_unset(P p);
    [DllImport(Lib)] static extern void libvlc_log_get_context(P ctx, out P module, P file, P line);
    [DllImport(Lib)] static extern int libvlc_media_get_stats(P m, out Stats s);
    [StructLayout(LayoutKind.Sequential)]
    public struct Stats
    {
        public int Read; public float Rate; public int Demux; public float Bitrate; public int Corrupt, Discont, Decoded, Audio, Displayed, Lost, Played, LostAudio, Sent, Bytes; public float SendRate;
    }
    delegate void Logger(P data, int level, P ctx, P fmt, P args);
    [DllImport(Lib)] static extern void libvlc_set_user_agent(P p, string name, string agent);
    P core, player, media;
    Logger logger;
    volatile bool gpu;
    public volatile bool D3D;
    public bool Hardware => gpu;
    [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] static extern int _vsnprintf(byte[] dst, nuint size, P fmt, P args);
    public volatile int HttpError;
    void CheckHttp(P fmt, P args)
    {
        var pattern = Marshal.PtrToStringUTF8(fmt);
        if (pattern == null || !(pattern.Contains("HTTP", StringComparison.OrdinalIgnoreCase) || pattern.Contains("response", StringComparison.OrdinalIgnoreCase))) return;
        var bytes = new byte[512];
        _vsnprintf(bytes, 511, fmt, args);
        var msg = System.Text.Encoding.UTF8.GetString(bytes);
        foreach (var code in new[] { 401, 403, 404, 429, 503 }) if (msg.Contains(" " + code + " ") || msg.Contains(" " + code + "\0") || msg.Contains("(" + code + ")")) HttpError = code;
    }
    void Log(P data, int level, P ctx, P fmt, P args)
    {
        libvlc_log_get_context(ctx, out P module, 0, 0);
        var mod = Marshal.PtrToStringUTF8(module);
        if (mod is "http" or "access_http" or "adaptive") CheckHttp(fmt, args);
        if (mod == "direct3d11") D3D = true;
        if (mod == "d3d11va" || mod == "avcodec")
        {
            var f = Marshal.PtrToStringUTF8(fmt) ?? "";
            if (f.Contains("for hardware decoding") || f.Contains("Using D3D11") || f.Contains("using D3D11VA")) gpu = true;
        }
    }
    public VlcPlayer()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC");
        if (!File.Exists(Path.Combine(folder, Lib))) throw new DllNotFoundException();
        SetDllDirectory(folder);
        Environment.SetEnvironmentVariable("VLC_PLUGIN_PATH", Path.Combine(folder, "plugins"));
        var options = new[] { "--no-video-title-show", "--no-osd", "--no-snapshot-preview", "--no-input-fast-seek", "--no-sub-autodetect-file", "--no-metadata-network-access", "--vout=direct3d11", "--verbose=2" };
        var a = options.Select(Marshal.StringToCoTaskMemUTF8).ToArray();
        try { core = libvlc_new(a.Length, a); } finally { foreach (var p in a) Marshal.FreeCoTaskMem(p); }
        if (core == 0) throw new InvalidOperationException();
        libvlc_set_user_agent(core, "Brisa TV", "BrisaTV/1.2"); logger = Log; libvlc_log_set(core, logger, 0);
    }
    public int State => player == 0 ? 0 : libvlc_media_player_get_state(player);
    public long Time => player == 0 ? -1 : libvlc_media_player_get_time(player);
    public long Length => player == 0 ? -1 : libvlc_media_player_get_length(player);
    public void Seek(long t) { if (player != 0) libvlc_media_player_set_time(player, t); }
    public void Volume(int v) { if (player != 0) libvlc_audio_set_volume(player, v); }
    public void Pause(bool pause) { if (player != 0) libvlc_media_player_set_pause(player, pause ? 1 : 0); }
    public Stats Metrics { get { Stats s = default; if (media != 0) libvlc_media_get_stats(media, out s); return s; } }
    public string Size => player != 0 && libvlc_video_get_size(player, 0, out uint w, out uint h) == 0 && w > 0 ? w + " × " + h : "";
    public void Start(Channel ch, P hwnd, int volume, int buffer, bool hardware)
    {
        Stop(); gpu = D3D = false; HttpError = 0;
        player = libvlc_media_player_new(core);
        media = libvlc_media_new_location(core, ch.Url);
        if (player == 0 || media == 0) throw new InvalidOperationException();
        void Opt(string opt) => libvlc_media_add_option(media, ":" + opt);
        Opt("network-caching=" + buffer);
        Opt("live-caching=" + buffer);
        Opt("avcodec-hw=" + (hardware ? "d3d11va" : "none"));
        Opt("http-reconnect");
        if (ch.Agent.Length > 0) Opt("http-user-agent=" + ch.Agent);
        if (Library.Web(ch.Referrer)) Opt("http-referrer=" + ch.Referrer);
        libvlc_media_player_set_hwnd(player, hwnd);
        libvlc_video_set_key_input(player, 0); libvlc_video_set_mouse_input(player, 0);
        libvlc_media_player_set_media(player, media);
        Volume(volume);
        if (libvlc_media_player_play(player) != 0) throw new InvalidOperationException();
    }
    public void Stop()
    {
        if (player != 0) { libvlc_media_player_stop(player); libvlc_media_player_release(player); player = 0; }
        if (media != 0) { libvlc_media_release(media); media = 0; }
    }
    public void Dispose()
    {
        Stop(); if (core != 0) { libvlc_log_unset(core); libvlc_release(core); core = 0; }
    }
}
