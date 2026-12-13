// SPDX-License-Identifier: GPL-3.0-or-later
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Net;

record Channel(string Name, string Group, string Url, string Agent = "", string Referrer = "")
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => Group + "\n" + Name;
}
class Library
{
    public string Source { get; set; } = "";
    public List<Channel> Items { get; set; } = new();
    public DateTime Updated { get; set; }
    public static bool Web(string s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https";
    static readonly Regex attr = new(@"([\w-]+)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s,]+))", RegexOptions.Compiled);
    public static List<Channel> Parse(string data, string source)
    {
        var items = new List<Channel>();
        string group = "", name = "", agent = "", refer = "";
        bool pending = false;
        using var r = new StringReader(data);
        while (r.ReadLine() is string line)
        {
            var s = line.Trim().TrimStart('\uFEFF');
            if (s.Length == 0) continue;
            if (s.StartsWith("#EXT-X-", StringComparison.OrdinalIgnoreCase))
            {
                if (Web(source)) return new() { new("Emisión HLS", "Directo", source) };
                throw new InvalidDataException();
            }
            if (s.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                pending = true;
                group = name = agent = refer = "";
                bool quoted = false; int end = 0;
                for (; end < s.Length; end++)
                {
                    if (s[end] == '"') quoted = !quoted;
                    if (!quoted && s[end] == ',') break;
                }
                foreach (Match m in attr.Matches(s[..end]))
                {
                    var v = m.Groups.Cast<Group>().Skip(2).First(x => x.Success).Value.Trim();
                    switch (m.Groups[1].Value.ToLowerInvariant())
                    {
                        case "group-title": group = v; break;
                        case "tvg-name": name = v; break;
                        case "http-user-agent": agent = v; break;
                        case "http-referrer": refer = v; break;
                    }
                }
                if (end + 1 < s.Length && s[(end + 1)..].Trim().Length > 0) name = s[(end + 1)..].Trim();
            }
            else if (s.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase)) group = s[8..].Trim();
            else if (s.StartsWith("#EXTVLCOPT:http-user-agent=", StringComparison.OrdinalIgnoreCase)) agent = s.Split('=', 2)[1];
            else if (s.StartsWith("#EXTVLCOPT:http-referrer=", StringComparison.OrdinalIgnoreCase)) refer = s.Split('=', 2)[1];
            else if (s[0] != '#')
            {
                if (pending && !Web(s) && Web(source) && Uri.TryCreate(new Uri(source), s, out var rel)) s = rel.AbsoluteUri;
                pending = false;
                int pipe = s.IndexOf('|');
                if (pipe > 0)
                {
                    foreach (var header in s[(pipe + 1)..].Split('&'))
                    {
                        var kv = header.Split('=', 2);
                        if (kv.Length != 2) continue;
                        var value = WebUtility.UrlDecode(kv[1]);
                        if (kv[0].Equals("User-Agent", StringComparison.OrdinalIgnoreCase)) agent = value;
                        if (kv[0].Equals("Referer", StringComparison.OrdinalIgnoreCase)) refer = value;
                    }
                    s = s[..pipe];
                }
                if (agent.Any(char.IsControl) || refer.Any(char.IsControl)) { agent = refer = ""; }
                if (Web(s)) items.Add(new(name == "" ? "Canal " + (items.Count + 1) : name, group == "" ? "Sin grupo" : group, s, agent, refer));
                group = name = agent = refer = "";
            }
        }
        return items;
    }
    static readonly HttpClient http = new(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 160 * 1024 * 1024 };
    public static async Task<Library> Fetch(string source, CancellationToken cancel)
    {
        byte[] bytes;
        if (Web(source))
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, source);
            req.Headers.UserAgent.ParseAdd("BrisaTV/1.2");
            using var res = await http.SendAsync(req, cancel);
            res.EnsureSuccessStatusCode();
            bytes = await res.Content.ReadAsByteArrayAsync(cancel);
        }
        else if (File.Exists(source)) bytes = await File.ReadAllBytesAsync(source, cancel);
        else throw new InvalidDataException();
        string data;
        try { data = new UTF8Encoding(false, true).GetString(bytes); } catch (DecoderFallbackException) { data = Encoding.Latin1.GetString(bytes); }
        var list = Parse(data, source);
        if (list.Count == 0) throw new InvalidDataException();
        return new() { Source = source, Items = list, Updated = DateTime.Now };
    }
    public static string Expert()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\2242VelocityAppsTeam.TiviMate_v313ts49xh8we\LocalCache\Roaming\iptv.expert.player\cleaniptv\shared_preferences.json");
        using var prefs = JsonDocument.Parse(File.ReadAllText(path));
        var root = prefs.RootElement;
        using var profiles = JsonDocument.Parse(root.GetProperty("flutter.profiles").GetString());
        var id = root.GetProperty("flutter.selected_profile_id").GetString();
        var url = profiles.RootElement.EnumerateArray().Single(p => p.GetProperty("id").GetString() == id).GetProperty("url").GetString();
        if (!Web(url)) throw new InvalidDataException();
        return url;
    }
}
class Prefs
{
    public HashSet<string> Stars { get; set; } = new();
    public List<string> Recent { get; set; } = new();
    public int Volume { get; set; } = 65;
    public int Buffer { get; set; } = 1800;
    public bool PreferVlc { get; set; }
    public bool Hardware { get; set; } = true;
    public string Group { get; set; } = null;
}
static class Vault
{
    static string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BrisaTV");
    static string PathFor<T>() => Path.Combine(folder, typeof(T).Name + ".bin");
    public static T Read<T>() where T : new()
    {
        if (!File.Exists(PathFor<T>())) return new();
        return JsonSerializer.Deserialize<T>(ProtectedData.Unprotect(File.ReadAllBytes(PathFor<T>()), null, DataProtectionScope.CurrentUser)) ?? new();
    }
    public static void Save<T>(T value)
    {
        Directory.CreateDirectory(folder);
        var path = PathFor<T>();
        File.WriteAllBytes(path + ".tmp", ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(value), null, DataProtectionScope.CurrentUser));
        File.Move(path + ".tmp", path, true);
    }
    public static void Clear()
    {
        foreach (var file in new[] { PathFor<Library>(), PathFor<Prefs>() })
        {
            File.Delete(file); File.Delete(file + ".tmp");
        }
    }
}
