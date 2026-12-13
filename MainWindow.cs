// SPDX-License-Identifier: GPL-3.0-or-later
using static Theme;
using System.Runtime.InteropServices;
using System.Globalization;
partial class MainWindow : Form
{


    static readonly Channel demo = new("Vídeo de prueba", "Mux · HLS", "https://test-streams.mux.dev/x36xhzz/url_6/193039199_mp4_h264_aac_hq_7.m3u8");
    Library lib = new();
    Prefs prefs = new();
    Player player;
    readonly Surface sidebar = new() { BackColor = Theme.Panel }, header = new() { BackColor = Bg }, footer = new() { BackColor = Theme.Panel }, empty = new() { BackColor = Bg };
    readonly Panel video = new() { BackColor = Color.Black };
    readonly Lineup list = new();
    readonly TextBox search = new() { PlaceholderText = "Buscar en toda la lista…", BorderStyle = BorderStyle.None, Font = Face(11), BackColor = Box, ForeColor = White };
    readonly Surface field = new() { BackColor = Box };
    readonly ComboBox groups = new DarkCombo() { BackColor = Box, ForeColor = White, FlatStyle = FlatStyle.Flat, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Label brand = Theme.Text("BRISA TV", 17, true, Mint), count = Theme.Text("", 9, false, Muted), title = Theme.Text("Explorar", 14, true), detail = Theme.Text("", 9, false, Muted), status = Theme.Text("", 9, false, Mint), headline = Theme.Text("", 20, true), caption = Theme.Text("", 11, false, Muted), mark = Theme.Text("▶", 32, true, Mint), clock = Theme.Text("", 9, false, Muted);
    readonly Button[] tabs = new Button[5];
    readonly Button clean, setup, expand, play, stop, mute, action, star;
    readonly TrackBar volume = new() { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, AutoSize = false, SmallChange = 5, LargeChange = 10 };
    readonly ProgressBar progress = new() { Maximum = 1000, Cursor = Cursors.Hand };
    readonly System.Windows.Forms.Timer tick = new() { Interval = 500 }, delay = new() { Interval = 165 };
    readonly SemaphoreSlim gate = new(1, 1);
    readonly ToolTip hint = new();
    readonly CancellationTokenSource lifetime = new();
    int tab, revision, retries;
    bool full, loading, busy, playing, muted, closing, ready, played, changing, ended;
    long lastTime = -1, lastChange, reconnectAt, started, resumeAt;
    Point mouse;
    long mouseTime;
    FormWindowState previous;
    Rectangle before;
    Action next;
    Channel current => list.Current;
    static long Now => Environment.TickCount64;
    static bool Vod(Channel c) => Kind(c) != 0;
    static int Kind(Channel c)
    {
        if (c == demo) return 1;
        if (c.Url.Contains("/series/", StringComparison.OrdinalIgnoreCase)) return 2;
        if (c.Url.Contains("/movie/", StringComparison.OrdinalIgnoreCase)) return 1;
        if (c.Url.Contains("/live/", StringComparison.OrdinalIgnoreCase)) return 0;
        var path = c.Url.AsSpan(); int q = path.IndexOf('?'); if (q >= 0) path = path[..q];
        return path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".avi", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }
    public MainWindow()
    {
        Theme.Dark(this); Text = "Brisa TV " + Application.ProductVersion.Split('+')[0]; StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None; KeyPreview = true;
        var area = Screen.PrimaryScreen.WorkingArea;
        ClientSize = new Size(Math.Min(area.Width * 9 / 10, U(1280)), Math.Min(area.Height * 85 / 100, U(790)));
        MinimumSize = new Size(U(900), U(550));
        setup = Btn("Ajustes", Configure); expand = Btn("\uE740", Fullscreen); play = Btn("▶", Toggle, true); stop = Btn("■", () => Switch(null));
        mute = Btn("Audio", Mute); star = Btn("☆", () => { if (current != null) Favorite(current); });
        action = Btn("Abrir", () => next?.Invoke(), true);
        foreach (var b in new[] { star, play, stop }) b.Font = new Font("Segoe UI Symbol", 15);
        expand.Font = new Font("Segoe Fluent Icons", 14); hint.SetToolTip(expand, "Pantalla completa (F11)"); hint.SetToolTip(star, "Favorito"); hint.SetToolTip(play, "Reproducir o pausar (Espacio)"); hint.SetToolTip(stop, "Detener"); hint.SetToolTip(mute, "Silenciar (M)");
        string[] labels = { "Directo", "Cine", "Series", "★", "Historial" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int id = i; tabs[i] = Btn(labels[i], () => Category(id)); tabs[i].Font = Face(i == 3 ? 12 : 9, true);
        }
        hint.SetToolTip(tabs[3], "Favoritos");
        clean = Btn("×", () => { search.Clear(); search.Focus(); }); clean.Font = Face(14); hint.SetToolTip(clean, "Vaciar búsqueda"); clean.Visible = false;
        var lens = Theme.Text("\uE721", 12, false, Mint); lens.Font = new Font("Segoe Fluent Icons", 12); lens.Name = "lens"; lens.TextAlign = ContentAlignment.MiddleCenter; lens.Click += (_, _) => search.Focus();
        field.Add(lens, search, clean); sidebar.Add(brand, setup, field, groups, count, list); sidebar.Add(tabs);
        header.Add(title, detail, star); footer.Add(play, stop, mute, volume, status, expand, clock, progress);
        foreach (var l in new[] { headline, caption, mark }) l.TextAlign = ContentAlignment.MiddleCenter;
        empty.Add(mark, headline, caption, action); this.Add(sidebar, header, footer, empty, video);
        video.Visible = false; progress.Visible = clock.Visible = false;
        list.Play = c => Switch(c); list.Favorite = Favorite;
        search.TextChanged += (_, _) => { clean.Visible = search.TextLength > 0; delay.Stop(); delay.Start(); };
        delay.Tick += (_, _) => { delay.Stop(); Filter(); };
        groups.SelectedIndexChanged += (_, _) => { if (!changing) { if (tab == 0) prefs.Group = groups.SelectedIndex > 0 ? groups.Text : ""; Filter(); } };
        volume.ValueChanged += (_, _) => { prefs.Volume = volume.Value; muted = false; ApplyVolume(); };
        progress.MouseClick += (_, e) => { if (playing && !busy && player.Length > 0) player.Seek(player.Length * e.X / progress.Width); };
        video.DoubleClick += (_, _) => Fullscreen();
        KeyDown += KeysPressed; tick.Tick += (_, _) => Pulse();
        FormClosing += ClosingWindow; Shown += Init;
        Resize += (_, _) => Arrange(); DpiChanged += (_, _) => BeginInvoke(Arrange);
        Arrange(); Splash("Preparando tu biblioteca", "Abriendo la lista local…"); setup.Enabled = false;
    }
    int U(int n) => n * DeviceDpi / 96;
    void Arrange()
    {
        if (WindowState == FormWindowState.Minimized) return;
        int w = ClientSize.Width, h = ClientSize.Height, s = full ? 0 : Math.Min(U(388), Math.Max(U(334), w * 30 / 100)), a = full ? 0 : U(76), b = U(76), m = U(16), v = w - s;
        sidebar.Visible = header.Visible = !full;
        if (!full)
        {
            sidebar.SetBounds(0, 0, s, h); header.SetBounds(s, 0, v, a);
            brand.SetBounds(m, U(9), s - U(140), U(54)); setup.SetBounds(s - m - U(90), U(19), U(90), U(35));
            field.SetBounds(m, U(73), s - 2 * m, U(40)); field.Controls["lens"].SetBounds(0, 0, U(38), field.Height); search.SetBounds(U(38), (field.Height - search.PreferredHeight) / 2, field.Width - U(80), search.PreferredHeight); clean.SetBounds(field.Width - U(39), 0, U(39), field.Height);
            int x = m; int[] ratios = { 24, 17, 20, 13, 26 };
            for (int i = 0; i < 5; i++) { int cw = (s - 2 * m) * ratios[i] / 100; tabs[i].SetBounds(x, U(124), cw - U(2), U(35)); x += cw; }
            groups.SetBounds(m, U(171), s - 2 * m, U(32)); count.SetBounds(m, U(204), s - 2 * m, U(29));
            list.SetBounds(0, U(236), s, Math.Max(0, h - U(236)));
            title.SetBounds(m, U(8), v - U(90), U(34)); detail.SetBounds(m, U(41), v - U(90), U(24)); star.SetBounds(v - U(62), U(17), U(44), U(42));
        }
        footer.SetBounds(s, h - b, v, b);
        int y = U(21);
        play.SetBounds(m, y, U(48), U(40)); stop.SetBounds(U(71), y, U(42), U(40)); mute.SetBounds(U(124), y, U(72), U(40));
        volume.SetBounds(U(201), y + U(7), U(109), U(30)); expand.SetBounds(v - U(62), y, U(46), U(40));
        status.SetBounds(U(319), y, Math.Max(0, v - U(390)), U(40)); progress.SetBounds(m, U(5), v - U(180), U(9)); clock.SetBounds(v - U(158), 0, U(150), U(19));
        int vh = h - a - (full ? 0 : b);
        video.SetBounds(s, a, v, vh); empty.SetBounds(s, a, v, vh);
        int cy = vh / 2; mark.SetBounds(0, cy - U(135), v, U(70)); headline.SetBounds(m, cy - U(61), v - 2 * m, U(50)); caption.SetBounds(m, cy - U(10), v - 2 * m, U(64)); action.SetBounds((v - U(204)) / 2, cy + U(72), U(204), U(44));
        footer.BringToFront();
    }
    async void Init(object sender, EventArgs e)
    {
        try
        {
            var data = await Task.Run(() => (Vault.Read<Library>(), Vault.Read<Prefs>()));
            if (closing) return;
            lib = data.Item1; prefs = data.Item2;
        }
        catch { MessageBox.Show(this, "No se pudo leer la biblioteca local. Puedes volver a importarla en Ajustes."); }
        if (closing) return;
        volume.Value = Math.Clamp(prefs.Volume, 0, 100); list.Stars = prefs.Stars;
        player = new Player();
        ready = setup.Enabled = true;
        Category(0); Home(); tick.Start();
    }
    void Category(int id)
    {
        tab = id; changing = true; search.Clear(); delay.Stop();
        for (int i = 0; i < tabs.Length; i++) { tabs[i].BackColor = i == id ? Selected : Box; tabs[i].ForeColor = i == id ? Mint : White; }
        groups.BeginUpdate(); groups.Items.Clear(); groups.Items.Add("Todos los grupos");
        if (id < 3) groups.Items.AddRange(lib.Items.Where(c => Kind(c) == id).Select(c => c.Group).Distinct().OrderBy(x => x).ToArray());
        groups.Enabled = id < 3;
        int idx = id == 0 && prefs.Group != null ? (prefs.Group == "" ? 0 : groups.Items.IndexOf(prefs.Group)) : -1;

        groups.SelectedIndex = Math.Max(0, idx); groups.EndUpdate(); changing = false; Filter();
    }
    void Filter()
    {
        if (changing || !ready) return;
        var q = search.Text.Trim();
        IEnumerable<Channel> rows = lib.Items;
        if (q.Length > 0)
        {
            var parts = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            rows = rows.Where(c => parts.All(k => c.Name.Contains(k, StringComparison.OrdinalIgnoreCase) || c.Group.Contains(k, StringComparison.OrdinalIgnoreCase)));
        }
        else if (tab == 3) rows = rows.Where(c => prefs.Stars.Contains(c.Key));
        else if (tab == 4)
        {
            var map = lib.Items.DistinctBy(c => c.Key).ToDictionary(c => c.Key);
            rows = prefs.Recent.Where(map.ContainsKey).Select(k => map[k]);
        }
        else rows = rows.Where(c => Kind(c) == tab && (groups.SelectedIndex <= 0 || c.Group == groups.Text));
        groups.Enabled = tab < 3 && q.Length == 0;
        list.ShowRows(rows.ToList());
        count.Text = $"{list.Rows.Count:N0}  ·  " + (q.Length > 0 ? "Resultados en toda la lista" : tab switch { 0 => "Canales", 1 => "Películas", 2 => "Episodios", 3 => "Favoritos", _ => "Últimas reproducciones" });
    }
    void Favorite(Channel c)
    {
        if (!prefs.Stars.Add(c.Key)) prefs.Stars.Remove(c.Key);
        Save(); if (tab == 3) Filter(); else list.Invalidate(); UpdateStar();
    }
    void UpdateStar() { star.Visible = current != null && current != demo; star.Text = current != null && prefs.Stars.Contains(current.Key) ? "★" : "☆"; star.ForeColor = star.Text == "★" ? Mint : White; }
    void Save() { try { Vault.Save(prefs); } catch { status.Text = "Error al guardar ajustes"; } }
    void Home()
    {
        title.Text = "Biblioteca"; detail.Text = lib.Items.Count == 0 ? "Sin lista" : $"{lib.Items.Count:N0} entradas   ·   Actualizada el {lib.Updated:d}"; UpdateStar();
        status.Text = (prefs.PreferVlc || !Player.HasMpv ? "VLC" : "mpv") + "  ·  " + RuntimeInformation.ProcessArchitecture.ToString().ToUpperInvariant() + "  ·  " + (prefs.Hardware ? "GPU" : "CPU");
        play.Text = "▶"; progress.Visible = clock.Visible = false;
        if (lib.Items.Count == 0) Splash("Bienvenido a Brisa TV", "Importa una lista M3U desde tu equipo, una URL o IPTV Expert.", "Añadir lista", Configure);
        else
        {
            var key = prefs.Recent.FirstOrDefault(); var last = key == null ? null : lib.Items.FirstOrDefault(c => key == c.Key);
            Splash("¿Qué quieres ver?", last == null ? "Elige un canal a la izquierda o busca en toda tu lista.\nPulsa la estrella para guardarlo en Favoritos." : "Última reproducción\n" + last.Name, last == null ? "Buscar en la lista" : "Volver a reproducir", () => { if (last == null) search.Focus(); else Switch(last); });
        }
    }
    void Splash(string text, string sub, string label = "", Action fn = null)
    {
        video.Visible = false; empty.Visible = true; headline.Text = text; caption.Text = sub; action.Text = label; action.Visible = fn != null; next = fn;
    }
    async void Configure()
    {
        if (loading || !ready) return;
        using var s = new Settings(lib, prefs);
        if (s.ShowDialog(this) != DialogResult.OK || closing) return;
        if (s.Forget)
        {
            try { Vault.Clear(); } catch { MessageBox.Show(this, "Windows no pudo eliminar los archivos."); return; }
            prefs = new(); lib = new(); list.Stars = prefs.Stars; volume.Value = prefs.Volume; Category(0); Switch(null); return;
        }
        prefs.Buffer = s.Buffer; prefs.Hardware = s.Hardware; prefs.PreferVlc = s.PreferVlc; Save();
        if (s.Demo) { Switch(demo); return; }
        if (s.Source == null) { if (current == null) Home(); return; }
        loading = true; setup.Enabled = false; setup.Text = "Cargando…";
        try
        {
            var data = await Task.Run(() => Library.Fetch(s.Source, lifetime.Token));
            if (closing) return;
            await Task.Run(() => Vault.Save(data));
            if (closing) return;
            if (lib.Source != data.Source) { prefs.Stars.Clear(); prefs.Recent.Clear(); prefs.Group = null; Save(); }
            lib = data; Category(0); Switch(null);
        }
        catch (Exception ex)
        {
            if (!closing) MessageBox.Show(this, "No se ha podido importar la lista. Se conserva la anterior.\n" + (ex is InvalidDataException ? "Comprueba el formato M3U y las direcciones HTTP o HTTPS." : Program.Error(ex)), "Brisa TV");
        }
        finally { loading = false; setup.Enabled = true; setup.Text = "Ajustes"; }
    }
}
