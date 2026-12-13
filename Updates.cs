// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

static class Updates
{
    const string Repo = "SergioPesquera/BrisaTV-Windows";
    const long Owner = 7242825;
    const string Setup = "Instalar-BrisaTV.exe";
    static readonly Version Current = typeof(Updates).Assembly.GetName().Version!;
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "BrisaTV.Windows");
    static readonly string Stamp = Path.Combine(Root, "ultima-consulta.txt");
    static readonly string Disabled = Path.Combine(Root, "sin-actualizaciones");
    static int busy;
    public static bool Installed => Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\').Equals(Path.Combine(Root, Current.ToString(3)), StringComparison.OrdinalIgnoreCase);
    public static bool Enabled => Installed && !File.Exists(Disabled);
    public static void SetEnabled(bool value)
    {
        if (!Installed) return;
        if (value) File.Delete(Disabled);
        else File.WriteAllText(Disabled, "");
    }
    public static void OnOpen()
    {
        if (!Enabled || File.GetLastWriteTimeUtc(Stamp) > DateTime.UtcNow.AddHours(-24)) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(3500);
            if (Enabled) await Check(false);
        });
    }
    static bool IsOwner(JsonElement item, string field) => item.GetProperty(field).GetProperty("id").GetInt64() == Owner;
    public static async Task<string> Check(bool manual)
    {
        if (!Installed) return "Usa el instalador oficial para activar las actualizaciones.";
        if (Interlocked.Exchange(ref busy, 1) != 0) return "Ya se está comprobando la versión.";
        try
        {
            if (!manual) File.WriteAllText(Stamp, "Consulta automática");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var ct = timeout.Token;
            using var http = new HttpClient { MaxResponseContentBufferSize = 8 * 1024 * 1024 };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("BrisaTV/" + Current.ToString(3));
            using var response = await http.GetAsync("https://api.github.com/repositories/1495555596/releases/latest", ct);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            var release = doc.RootElement;
            if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean() || !IsOwner(release, "author")) throw new InvalidDataException();
            string tag = release.GetProperty("tag_name").GetString()!;
            if (!Regex.IsMatch(tag, @"^v\d{1,5}\.\d{1,5}\.\d{1,5}$")) throw new InvalidDataException();
            Version next = Version.Parse(tag[1..]);
            if (next <= Current)
            {
                File.WriteAllText(Stamp, tag);
                return "Brisa TV está al día.";
            }
            var asset = release.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == Setup);
            string expected = "https://github.com/" + Repo + "/releases/download/" + tag + "/" + Setup;
            string hash = asset.GetProperty("digest").GetString() ?? "";
            if (!IsOwner(asset, "uploader") || asset.GetProperty("browser_download_url").GetString() != expected ||
               !Regex.IsMatch(hash, "^sha256:[a-f0-9]{64}$")) throw new InvalidDataException();
            if (!manual && !Enabled) return "Actualizaciones desactivadas.";
            byte[] data = await http.GetByteArrayAsync(expected, ct);
            if (data.LongLength != asset.GetProperty("size").GetInt64() ||
               !Convert.ToHexString(SHA256.HashData(data)).Equals(hash[7..], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            var folder = Path.Combine(Root, "pendiente");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                await using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await output.WriteAsync(data, ct);
                if (FileVersionInfo.GetVersionInfo(file).FileVersion != next + ".0") throw new InvalidDataException();
                if (!manual && !Enabled) return "Actualizaciones desactivadas.";
                using var process = Process.Start(new ProcessStartInfo(file, "--actualizar") { UseShellExecute = false, WorkingDirectory = folder })!;
                await process.WaitForExitAsync();
                if (process.ExitCode != 0) throw new IOException();
                File.WriteAllText(Stamp, tag);
                return "Versión " + next + " instalada. Cierra Brisa TV y ábrela desde Inicio.";
            }
            finally { try { File.Delete(file); } catch (IOException) { } }
        }
        catch (InvalidDataException) { return "No se pudo verificar la actualización. Se mantiene la versión instalada."; }
        catch (Exception) { return "No se pudo actualizar. Comprueba la conexión y vuelve a intentarlo."; }
        finally { Interlocked.Exchange(ref busy, 0); }
    }
}

