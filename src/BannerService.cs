using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace AnrFgManager
{
    // Banners de jogos buscados na internet (SteamGridDB, loja da Steam, Wikipedia) e guardados em cache local.
    public static class BannerService
    {
        private static readonly object Lock = new object();
        private static Dictionary<string, string[]> map;   // chave do jogo -> { arquivo, origem, ticks }

        public static string ImgDir
        {
            get
            {
                string d = Path.Combine(AppSettings.GetDataDir(), "img");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        private static string MapFile { get { return Path.Combine(AppSettings.GetDataDir(), "banners.tsv"); } }

        private static void LoadMap()
        {
            if (map != null) return;
            map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(MapFile)) return;
                string[] lines = File.ReadAllLines(MapFile, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] f = lines[i].Split('\t');
                    if (f.Length >= 4) map[f[0]] = new string[] { f[1], f[2], f[3] };
                }
            }
            catch { }
        }

        private static void SaveMap()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, string[]> kv in map)
                    sb.Append(Clean(kv.Key)).Append('\t').Append(Clean(kv.Value[0])).Append('\t').Append(Clean(kv.Value[1])).Append('\t').Append(Clean(kv.Value[2])).Append('\n');
                File.WriteAllText(MapFile, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        // arquivo do banner guardado para este jogo (null se nao houver ou se o arquivo sumiu)
        public static string Lookup(string key)
        {
            lock (Lock)
            {
                LoadMap();
                string[] e;
                if (!map.TryGetValue(key, out e)) return null;
                if (e[1] == "none" || e[1] == "removed") return null;
                return File.Exists(e[0]) ? e[0] : null;
            }
        }

        // ja procuramos e nao achamos (repete so depois de 7 dias), ou o usuario removeu o banner
        public static bool RecentMiss(string key)
        {
            lock (Lock)
            {
                LoadMap();
                string[] e;
                if (!map.TryGetValue(key, out e)) return false;
                if (e[1] == "removed") return true;
                if (e[1] != "none") return false;
                long ticks;
                if (!long.TryParse(e[2], out ticks)) return false;
                return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalDays < 7;
            }
        }

        private static void Put(string key, string file, string source)
        {
            lock (Lock)
            {
                LoadMap();
                map[key] = new string[] { file ?? "", source, DateTime.UtcNow.Ticks.ToString() };
                SaveMap();
            }
        }

        public static void SaveFound(string key, string file, string source) { Put(key, file, source); }
        public static void SaveMiss(string key) { Put(key, "", "none"); }
        public static void SaveRemoved(string key) { Put(key, "", "removed"); }

        public static string SourceName(string source)
        {
            switch (source)
            {
                case "steamgriddb": return "SteamGridDB";
                case "steam": return "loja da Steam";
                case "wikipedia": return "Wikipédia";
                case "arquivo": return "arquivo escolhido";
            }
            return source ?? "";
        }

        // copia uma imagem escolhida pelo usuario para o cache
        public static string ImportFile(string key, string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") ext = ".png";
            string dest = Path.Combine(ImgDir, "b_" + Hash(key) + ext);
            using (Image test = Image.FromFile(path)) { if (test.Width < 50) throw new InvalidOperationException("Imagem muito pequena."); }
            File.Copy(path, dest, true);
            SaveFound(key, dest, "arquivo");
            return dest;
        }

        private static string Hash(string s)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(s ?? ""));
                return BitConverter.ToString(h).Replace("-", "").ToLowerInvariant();
            }
        }

        // ---------------------------------------------------------------- busca na internet
        // Tenta, em ordem: SteamGridDB (se houver chave), loja da Steam e Wikipedia.
        // Devolve o arquivo baixado (ou null) e de onde veio.
        public static string Search(string name, string sgdbKey, string key, out string source, out string error)
        {
            source = null;
            error = null;
            if (string.IsNullOrEmpty(name)) { error = "Sem nome do jogo para buscar."; return null; }
            StringBuilder errs = new StringBuilder();
            string url = null;

            if (!string.IsNullOrEmpty(sgdbKey))
            {
                try { url = FindSteamGridDb(name, sgdbKey); if (url != null) source = "steamgriddb"; }
                catch (WebException wex)
                {
                    HttpWebResponse hr = wex.Response as HttpWebResponse;
                    if (hr != null && (hr.StatusCode == HttpStatusCode.Unauthorized || hr.StatusCode == HttpStatusCode.Forbidden))
                        errs.Append("Chave do SteamGridDB recusada. ");
                    else errs.Append("SteamGridDB: " + wex.Message + " ");
                }
                catch (Exception ex) { errs.Append("SteamGridDB: " + ex.Message + " "); }
            }
            if (url == null)
            {
                try { url = FindSteamStore(name); if (url != null) source = "steam"; }
                catch (Exception ex) { errs.Append("Steam: " + ex.Message + " "); }
            }
            if (url == null)
            {
                try { url = FindWikipedia(name); if (url != null) source = "wikipedia"; }
                catch (Exception ex) { errs.Append("Wikipédia: " + ex.Message + " "); }
            }
            if (url == null)
            {
                error = "Não encontrei imagem para \"" + name + "\". " + errs.ToString().Trim();
                return null;
            }
            string file = Download(url, key, out error);
            if (file == null) source = null;
            return file;
        }

        private static string HttpGet(string url, string bearer)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "ANR-FG-Manager/" + PackageStore.AppVersion;
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;
            if (!string.IsNullOrEmpty(bearer)) req.Headers["Authorization"] = "Bearer " + bearer;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static bool UrlExists(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "HEAD";
                req.UserAgent = "ANR-FG-Manager/" + PackageStore.AppVersion;
                req.Timeout = 8000;
                using (WebResponse resp = req.GetResponse()) { return true; }
            }
            catch { return false; }
        }

        private static string Norm(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        // o nome encontrado e parecido o bastante com o procurado? (evita banner de outro jogo)
        private static bool Similar(string wanted, string found)
        {
            string a = Norm(wanted);
            string b = Norm(found);
            if (a.Length == 0 || b.Length == 0) return false;
            if (a == b) return true;
            if (a.IndexOf(b, StringComparison.Ordinal) >= 0 || b.IndexOf(a, StringComparison.Ordinal) >= 0)
                return (double)Math.Min(a.Length, b.Length) / Math.Max(a.Length, b.Length) >= 0.6;
            return false;
        }

        private static bool IsImageUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            string u = url.ToLowerInvariant();
            int q = u.IndexOf('?');
            if (q >= 0) u = u.Substring(0, q);
            return u.EndsWith(".png") || u.EndsWith(".jpg") || u.EndsWith(".jpeg");
        }

        private static string FirstImageUrl(string endpoint, string apiKey)
        {
            Dictionary<string, object> d = JsonHelper.ParseObject(HttpGet(endpoint, apiKey));
            List<object> data = JsonHelper.GetList(d, "data");
            if (data == null) return null;
            for (int i = 0; i < data.Count; i++)
            {
                Dictionary<string, object> item = data[i] as Dictionary<string, object>;
                string url = JsonHelper.GetString(item, "url", "");
                if (IsImageUrl(url)) return url;
            }
            return null;
        }

        private static string FindSteamGridDb(string name, string apiKey)
        {
            Dictionary<string, object> d = JsonHelper.ParseObject(HttpGet("https://www.steamgriddb.com/api/v2/search/autocomplete/" + Uri.EscapeDataString(name), apiKey));
            List<object> data = JsonHelper.GetList(d, "data");
            if (data == null) return null;
            int gameId = -1;
            for (int i = 0; i < data.Count; i++)
            {
                Dictionary<string, object> g = data[i] as Dictionary<string, object>;
                if (g != null && Similar(name, JsonHelper.GetString(g, "name", ""))) { gameId = JsonHelper.GetInt(g, "id", -1); break; }
            }
            if (gameId < 0) return null;
            string mimes = "mimes=image%2Fpng,image%2Fjpeg";
            string u = FirstImageUrl("https://www.steamgriddb.com/api/v2/heroes/game/" + gameId + "?" + mimes, apiKey);
            if (u == null) u = FirstImageUrl("https://www.steamgriddb.com/api/v2/grids/game/" + gameId + "?" + mimes + "&dimensions=920x430,460x215", apiKey);
            if (u == null) u = FirstImageUrl("https://www.steamgriddb.com/api/v2/grids/game/" + gameId + "?" + mimes, apiKey);
            return u;
        }

        // procura o jogo na loja da Steam (sem chave) e usa o banner dela
        private static string FindSteamStore(string name)
        {
            Dictionary<string, object> d = JsonHelper.ParseObject(HttpGet("https://store.steampowered.com/api/storesearch/?l=english&cc=us&term=" + Uri.EscapeDataString(name), null));
            List<object> items = JsonHelper.GetList(d, "items");
            if (items == null) return null;
            for (int i = 0; i < items.Count; i++)
            {
                Dictionary<string, object> it = items[i] as Dictionary<string, object>;
                if (it == null) continue;
                int id = JsonHelper.GetInt(it, "id", -1);
                if (id <= 0 || !Similar(name, JsonHelper.GetString(it, "name", ""))) continue;
                string hero = "https://cdn.cloudflare.steamstatic.com/steam/apps/" + id + "/library_hero.jpg";
                if (UrlExists(hero)) return hero;
                return "https://cdn.cloudflare.steamstatic.com/steam/apps/" + id + "/header.jpg";
            }
            return null;
        }

        // imagem principal da pagina do jogo na Wikipedia (capa), sem chave
        private static string FindWikipedia(string name)
        {
            string json = HttpGet("https://en.wikipedia.org/w/api.php?action=query&format=json&redirects=1&generator=search&gsrlimit=4&prop=pageimages&piprop=original&pilicense=any&gsrsearch="
                + Uri.EscapeDataString(name + " video game"), null);
            Dictionary<string, object> d = JsonHelper.ParseObject(json);
            Dictionary<string, object> q = JsonHelper.GetDict(d, "query");
            Dictionary<string, object> pages = JsonHelper.GetDict(q, "pages");
            if (pages == null) return null;
            string best = null;
            int bestIdx = int.MaxValue;
            foreach (KeyValuePair<string, object> kv in pages)
            {
                Dictionary<string, object> page = kv.Value as Dictionary<string, object>;
                if (page == null) continue;
                string title = JsonHelper.GetString(page, "title", "");
                int paren = title.IndexOf(" (", StringComparison.Ordinal);
                if (paren > 0) title = title.Substring(0, paren);
                if (!Similar(name, title)) continue;
                string src = JsonHelper.GetString(JsonHelper.GetDict(page, "original"), "source", "");
                if (!IsImageUrl(src)) continue;
                int idx = JsonHelper.GetInt(page, "index", 99);
                if (idx < bestIdx) { bestIdx = idx; best = src; }
            }
            return best;
        }

        private static string Download(string url, string key, out string error)
        {
            error = null;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) { error = "Endereço de imagem inválido."; return null; }
            string host = u.Host.ToLowerInvariant();
            if (!(host.EndsWith(".steamgriddb.com") || host == "steamgriddb.com" || host.EndsWith(".steamstatic.com") || host.EndsWith(".wikimedia.org")))
            {
                error = "Endereço de imagem não permitido: " + host;
                return null;
            }
            string ext = Path.GetExtension(u.AbsolutePath).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") ext = ".jpg";
            string file = Path.Combine(ImgDir, "b_" + Hash(key) + ext);
            string tmp = file + ".tmp";
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "ANR-FG-Manager/" + PackageStore.AppVersion);
                    wc.DownloadFile(url, tmp);
                }
                using (Image test = Image.FromFile(tmp))
                {
                    if (test.Width < 300) { error = "Imagem muito pequena."; try { File.Delete(tmp); } catch { } return null; }
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(tmp, file);
                return file;
            }
            catch (Exception ex)
            {
                error = "Falha ao baixar a imagem: " + ex.Message;
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return null;
            }
        }
    }
}
