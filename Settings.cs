// SPDX-License-Identifier: GPL-3.0-or-later
using static Theme;
class Settings : Form
{
    public string Source;
    public bool Forget, Demo;
    public int Buffer => new[] { 900, 1800, 4000, 7500 }[buffer.SelectedIndex];
    readonly CheckBox vlc = new() { Text = "Usar VLC en lugar de mpv", ForeColor = White };
    public bool PreferVlc => vlc.Checked;
    public bool Hardware => hw.Checked;
    readonly ComboBox buffer = new DarkCombo() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Box, ForeColor = White };
    readonly CheckBox hw = new() { Text = "Aceleración por GPU", ForeColor = White };
    readonly TextBox url = new() { PlaceholderText = "Pega aquí la URL M3U o M3U8", UseSystemPasswordChar = true, BackColor = Box, ForeColor = White, BorderStyle = BorderStyle.FixedSingle };
    public Settings(Library lib, Prefs prefs)
    {
        Theme.Dark(this); Text = "Brisa TV · Lista y reproducción"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
        AutoScroll = true; AutoScaleMode = AutoScaleMode.None; int U(int n) => n * DeviceDpi / 96;
        ClientSize = new Size(U(560), U(628)); MaximumSize = Screen.FromControl(this).WorkingArea.Size;
        void At(Control c, int x, int y, int w, int h) { c.SetBounds(U(x), U(y), U(w), U(h)); Controls.Add(c); }
        At(Theme.Text("Tu lista", 16, true), 24, 14, 500, 40);
        bool has = lib.Items.Count > 0;
        At(Theme.Text(has ? $"{lib.Items.Count:N0} entradas   ·   Actualizada el {lib.Updated:g}" : "Añade una lista para empezar", 10, false, Muted), 24, 56, 510, 26);
        At(Theme.Text("URL de lista", 9, false, Muted), 24, 96, 98, 30); At(url, 125, 97, 287, 32);
        At(Btn("Importar", () => { if (Library.Web(url.Text.Trim())) Choose(url.Text.Trim()); else MessageBox.Show(this, "Introduce una dirección http:// o https:// válida."); }, true), 422, 93, 114, 34);
        At(Btn("Abrir archivo", () =>
        {
            using var d = new OpenFileDialog { Filter = "Lista M3U o M3U8|*.m3u;*.m3u8|Todos los archivos|*.*" };
            if (d.ShowDialog(this) == DialogResult.OK) Choose(d.FileName);
        }), 24, 142, 134, 36);
        At(Btn("Desde IPTV Expert", () =>
        {
            if (MessageBox.Show(this, "¿Importar el perfil activo de IPTV Expert y conectar con tu proveedor? Se guardará una copia cifrada en este PC.", "Importar lista", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Choose(Library.Expert()); } catch { MessageBox.Show(this, "No se ha encontrado un perfil activo compatible. Añade la URL o el archivo M3U."); }
        }), 168, 142, 184, 36);
        var refresh = Btn("Actualizar lista", () => Choose(lib.Source)); refresh.Enabled = has; At(refresh, 362, 142, 174, 36);
        At(Theme.Text("Una nueva lista sustituye a la actual. Los datos se guardan cifrados\npara este usuario de Windows. Usa HTTPS si tu proveedor lo ofrece.", 9, false, Muted), 24, 186, 512, 50);
        At(Theme.Text("Reproducción", 16, true), 24, 241, 270, 40);
        At(Btn("Probar vídeo de Mux", () => { Demo = true; DialogResult = DialogResult.OK; }), 316, 244, 220, 36);
        hw.Checked = prefs.Hardware; At(hw, 24, 285, 223, 32); vlc.Checked = prefs.PreferVlc; At(vlc, 252, 285, 284, 32);
        At(Theme.Text("Búfer de red"), 24, 326, 126, 35);
        buffer.Items.AddRange(new[] { "Rápido  ·  0,9 s", "Equilibrado  ·  1,8 s", "Estable  ·  4 s", "Red irregular  ·  7,5 s" });
        buffer.SelectedIndex = prefs.Buffer switch { 900 => 0, 4000 => 2, 7500 => 3, _ => 1 }; At(buffer, 161, 330, 375, 34);
        At(Theme.Text("Un búfer mayor tolera más variaciones de red y aumenta el retardo.\nLos cambios se aplican al volver a abrir la emisión.", 9, false, Muted), 24, 365, 512, 50);
        At(Theme.Text("Espacio   Pausa     ·     F11   Pantalla completa     ·     Ctrl + F   Buscar\nCtrl + ↑ / ↓   Cambiar de canal     ·     M   Silencio     ·     Esc   Volver", 9, false, Mint), 24, 419, 512, 52);
        var auto = new CheckBox { Text = "Actualizar al abrir (una vez al día)", Checked = Updates.Enabled, Enabled = Updates.Installed, ForeColor = White };
        At(auto, 24, 470, 306, 35);
        var check = Btn("Buscar actualización", () => { });
        check.Enabled = Updates.Installed;
        check.Click += async (_, _) =>
        {
            check.Enabled = false; check.Text = "Comprobando…";
            var message = await Updates.Check(true);
            if (!IsDisposed) { check.Text = "Buscar actualización"; check.Enabled = true; MessageBox.Show(this, message, "Brisa TV"); }
        };
        At(check, 336, 469, 200, 35);
        var about = Btn("Licencias y código fuente", () =>
        {
            var folder = Path.Combine(AppContext.BaseDirectory, "Licencias");
            if (Directory.Exists(folder)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
            else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/SergioPesquera/BrisaTV-Windows") { UseShellExecute = true });
        });
        At(about, 24, 516, 245, 34);
        At(Theme.Text("Brisa TV " + Application.ProductVersion.Split('+')[0], 9, false, Muted), 297, 515, 230, 36);
        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK || !Updates.Installed) return;
            try { Updates.SetEnabled(auto.Checked); }
            catch { e.Cancel = true; MessageBox.Show(this, "No se pudo guardar la preferencia de actualización."); }
        };
        var clear = Btn("Borrar mis datos", () =>
        {
            if (MessageBox.Show(this, "¿Eliminar la lista, favoritos, historial y ajustes de Brisa TV de este PC?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) { Forget = true; DialogResult = DialogResult.OK; }
        }); clear.Enabled = has; At(clear, 24, 570, 174, 38);
        var cancel = Btn("Cancelar", () => DialogResult = DialogResult.Cancel); CancelButton = cancel; At(cancel, 292, 570, 111, 38);
        At(Btn("Guardar", () => DialogResult = DialogResult.OK, true), 414, 570, 122, 38);
    }
    void Choose(string s) { Source = s; DialogResult = DialogResult.OK; }
}


