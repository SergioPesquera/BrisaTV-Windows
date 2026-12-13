// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
partial class MainWindow
{
    [DllImport("kernel32")] static extern uint SetThreadExecutionState(uint flags);
    static void KeepAwake(bool active) => SetThreadExecutionState(active ? 0x80000002u : 0x80000000u);
    async void Switch(Channel c, bool retry = false)
    {
        if (!ready || closing) return;
        int id = ++revision;
        if (!retry) { retries = 0; resumeAt = 0; }
        busy = true; playing = played = ended = false; reconnectAt = 0; lastTime = -1; KeepAwake(false);
        if (c == null && full) Fullscreen();
        list.Current = c; list.Invalidate(); progress.Visible = clock.Visible = false; UpdateStar();
        if (c == null) { Home(); }
        else
        {
            title.Text = c.Name; detail.Text = c.Group; status.Text = "Conectando…"; play.Text = "Ⅱ";
            Splash(retry ? "Reconectando…" : "Abriendo emisión…", c.Name);
        }
        var hwnd = video.Handle; int vol = muted ? 0 : prefs.Volume;
        int cache = VodSafe(c) ? prefs.Buffer : Math.Min(8000, prefs.Buffer + retries * 1000);
        bool hw = prefs.Hardware, preferVlc = prefs.PreferVlc;
        await gate.WaitAsync();
        try
        {
            if (id != revision || closing) return;
            await Task.Run(() =>
            {
                player.Stop();
                if (c != null && id == Volatile.Read(ref revision)) player.Start(c, hwnd, vol, cache, hw, preferVlc);
            });
            if (id != revision || closing) return;
            busy = false; playing = c != null; started = lastChange = Now; ApplyVolume();
        }
        catch
        {
            if (id == revision && !closing) { busy = false; Failed(0); }
        }
        finally { gate.Release(); }
    }
    static bool VodSafe(Channel c) => c != null && Vod(c);
    void Failed(int code)
    {
        KeepAwake(false); playing = false; play.Text = "▶"; progress.Visible = clock.Visible = false;
        ReleaseStream();
        if (current == null) return;
        if (code is 401 or 403 or 404 or 429 || retries >= 4)
        {
            string reason = code switch
            {
                401 or 403 => "El proveedor ha rechazado el acceso. Comprueba tu suscripción\ny si tienes otras sesiones abiertas.",
                404 => "La dirección ya no está disponible. Actualiza la lista en Ajustes.",
                429 => "El proveedor pide esperar antes de volver a conectar.",
                _ => "Comprueba la conexión o prueba otro canal."
            };
            status.Text = code == 0 ? "Sin conexión" : "HTTP " + code;
            Splash(code == 0 ? "Se ha perdido la señal" : "No se puede abrir la emisión", reason, "Reintentar", () => Switch(current));
            reconnectAt = 0;
        }
        else
        {
            if (Vod(current) && lastTime > 0) resumeAt = lastTime;
            retries++; reconnectAt = Now + (1 << retries) * 1000;
            Splash("Señal interrumpida", "Reintentando automáticamente…", "Reconectar ahora", () => Switch(current, true));
        }
    }
    async void ReleaseStream()
    {
        var id = revision;
        await gate.WaitAsync();
        try { if (!closing && revision == id) await Task.Run(player.Stop); }
        finally { gate.Release(); }
    }
    void Pulse()
    {
        if (closing || !ready) return;
        if (full)
        {
            var pos = Cursor.Position;
            if (pos != mouse) { mouse = pos; mouseTime = Now; }
            footer.Visible = !playing || Now - mouseTime < 2700 || footer.Bounds.Contains(PointToClient(pos));
        }
        if (busy || current == null) return;
        if (reconnectAt > 0)
        {
            status.Text = $"Reintento {retries}/4  ·  {Math.Max(0, (reconnectAt - Now + 999) / 1000)} s";
            if (Now >= reconnectAt) Switch(current, true);
            return;
        }
        if (!playing) return;
        var state = player.State; var t = player.Time; var length = player.Length;
        if (state == 4) { lastChange = Now; KeepAwake(false); status.Text = "En pausa"; play.Text = "▶"; return; }
        if (state is 5 or 6 or 7)
        {
            if (state == 6 && played && Vod(current) && (length <= 0 || Math.Max(t, lastTime) >= length - 2500))
            {
                playing = false; ended = true; KeepAwake(false); play.Text = "▶"; status.Text = "Fin"; ReleaseStream();
                Splash("Reproducción finalizada", current.Name, "Volver a ver", () => Switch(current)); return;
            }
            Failed(player.HttpError); return;
        }
        if (t != lastTime && t >= 0) { lastTime = t; lastChange = Now; }
        if (Now - lastChange > Math.Max(16000, prefs.Buffer * 3)) { Failed(player.HttpError); return; }
        if (state != 3 || (t <= 0 && player.Metrics.Displayed == 0)) return;
        if (!played)
        {
            played = true; video.Visible = true; empty.Visible = false; footer.BringToFront(); ApplyVolume();
            if (resumeAt > 0 && length > resumeAt) { player.Seek(resumeAt); resumeAt = 0; }
            if (current != demo)
            {
                prefs.Recent.Remove(current.Key); prefs.Recent.Insert(0, current.Key);
                if (prefs.Recent.Count > 40) prefs.Recent.RemoveAt(40);
                Save();
            }
        }
        if (Now - started > 45000 && Now - lastChange < 1000) retries = 0;
        KeepAwake(true); play.Text = "Ⅱ";
        var size = player.Size;
        detail.Text = player.Engine + "   ·   " + current.Group + (size == "" ? "" : "   ·   " + size + player.ColorInfo);
        status.Text = Now - lastChange > 4000 ? "Cargando…" : (Vod(current) ? "Vídeo" : "● En directo") + (size == "" ? "" : player.Hardware ? "  ·  GPU" : "  ·  CPU");
        if (Vod(current) && length > 0)
        {
            clock.Visible = progress.Visible = true;
            progress.Value = (int)Math.Clamp(t * 1000 / length, 0, 1000);
            clock.Text = Duration(t) + " / " + Duration(length);
        }
    }
    static string Duration(long ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms)).ToString(ms >= 3600000 ? @"h\:mm\:ss" : @"mm\:ss");
    void Toggle()
    {
        if (!ready || busy) return;
        if (current == null) { if (list.Rows.Count > 0) list.Step(0, true); return; }
        if (!playing || ended) { Switch(current); return; }
        player.Pause(player.State != 4);
    }
    void ApplyVolume() { mute.Text = muted || prefs.Volume == 0 ? "Mudo" : "Audio"; if (!busy && playing) player.Volume(muted ? 0 : prefs.Volume); }
    void Mute() { muted = !muted; ApplyVolume(); }
    void Fullscreen()
    {
        if (!full)
        {
            previous = WindowState; before = previous == FormWindowState.Normal ? Bounds : RestoreBounds;
            var bounds = Screen.FromControl(this).Bounds; full = true; WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None; Bounds = bounds; mouseTime = Now;
        }
        else
        {
            full = false; FormBorderStyle = FormBorderStyle.Sizable; Bounds = before; WindowState = previous; footer.Visible = true;
        }
        Arrange();
    }
    void KeysPressed(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F11 || (full && e.KeyCode == Keys.Escape)) Fullscreen();
        else if (e.Control && e.KeyCode == Keys.F) { if (full) Fullscreen(); search.Focus(); search.SelectAll(); }
        else if (e.KeyCode == Keys.MediaPlayPause) Toggle();
        else if (e.KeyCode == Keys.MediaStop) Switch(null);
        else if (e.KeyCode is Keys.MediaNextTrack or Keys.MediaPreviousTrack) list.Step(e.KeyCode == Keys.MediaNextTrack ? 1 : -1, true);
        else if (e.Control && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) list.Step(e.KeyCode == Keys.Up ? -1 : 1, true);
        else if (search.Focused)
        {
            if (e.KeyCode == Keys.Escape) { search.Clear(); list.Focus(); }
            else if (e.KeyCode == Keys.Enter) { delay.Stop(); Filter(); list.Focus(); list.Step(0, true); }
            else return;
        }
        else if (e.KeyCode == Keys.Space) Toggle();
        else if (e.KeyCode == Keys.M) Mute();
        else if (e.KeyCode == Keys.Escape) Switch(null);
        else if (e.KeyCode == Keys.Enter && list.Focused) list.Step(0, true);
        else return;
        e.SuppressKeyPress = true;
    }
    bool done;
    async void ClosingWindow(object sender, FormClosingEventArgs e)
    {
        if (done) return;
        e.Cancel = true; if (closing) return;
        closing = true; revision++; tick.Stop(); delay.Stop(); lifetime.Cancel(); KeepAwake(false);
        if (ready && lib.Items.Count > 0) Save();
        Hide(); await gate.WaitAsync();
        try { await Task.Run(() => player?.Dispose()); } finally { gate.Release(); hint.Dispose(); done = true; BeginInvoke(Close); }
    }
}
