using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AnrFgManager
{
    // ---------------------------------------------------------------- saude da instalacao
    public static class Health
    {
        public const string None = "";
        public const string Ok = "ok";
        public const string Broken = "broken";
        public const string Outdated = "outdated";

        // verifica uma instalacao feita por este programa: arquivos que faltam ou pacote mais antigo que o atual
        public static string Check(string exeDir, out string detail)
        {
            detail = "";
            if (string.IsNullOrEmpty(exeDir) || !Directory.Exists(exeDir)) return None;
            string bakDir;
            string record = AnrInstaller.FindRecord(Path.Combine(exeDir, "OptiScaler"), out bakDir);
            if (record == null) return None;

            string proxy = "dxgi.dll";
            string recVersion = "";
            try
            {
                Dictionary<string, object> info = JsonHelper.ParseObject(File.ReadAllText(record, Encoding.UTF8));
                string px = JsonHelper.GetString(info, "proxy", "");
                if (!string.IsNullOrEmpty(px)) proxy = px;
                recVersion = JsonHelper.GetString(info, "package_version", "");
            }
            catch { }

            List<string> missing = new List<string>();
            if (!File.Exists(Path.Combine(exeDir, proxy))) missing.Add(proxy);
            if (!File.Exists(Path.Combine(exeDir, "OptiScaler.ini"))) missing.Add("OptiScaler.ini");
            string dl = AnrInstaller.GetDlssgDir(exeDir);
            if (!File.Exists(Path.Combine(dl, "nvngx_dlssg.dll"))) missing.Add("nvngx_dlssg.dll");
            if (!File.Exists(Path.Combine(dl, "nr_fg.ini"))) missing.Add("nr_fg.ini");
            if (missing.Count > 0)
            {
                detail = "Faltando: " + string.Join(", ", missing.ToArray());
                return Broken;
            }

            int cur = AppUpdater.ParsePackageNumber(PackageStore.PackageVersion);
            int had = AppUpdater.ParsePackageNumber(recVersion);
            if (cur > 0 && had > 0 && had < cur)
            {
                detail = "Pacote " + recVersion + " instalado; o atual é " + PackageStore.PackageVersion + ".";
                return Outdated;
            }
            return Ok;
        }
    }

    // ---------------------------------------------------------------- perfis (presets de configuracao)
    public class ProfileDef
    {
        public string Name = "";
        public string Description = "";
        public bool Builtin;
        public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public static class Profiles
    {
        // chaves: "nr:chave" (nr_fg.ini) e "opti:Secao:Chave" (OptiScaler.ini)
        private static ProfileDef Make(string name, string desc, params string[] kv)
        {
            ProfileDef p = new ProfileDef();
            p.Name = name;
            p.Description = desc;
            p.Builtin = true;
            for (int i = 0; i + 1 < kv.Length; i += 2) p.Values[kv[i]] = kv[i + 1];
            return p;
        }

        public static List<ProfileDef> All(AppSettings st)
        {
            List<ProfileDef> l = new List<ProfileDef>();
            l.Add(Make("Qualidade", "2X: 1 quadro gerado por quadro real, menos artefatos. Corte de cena ligado.",
                "nr:max_generated", "1", "nr:scene_cut", "1"));
            l.Add(Make("Equilibrado", "3X: 2 quadros gerados por quadro real. Corte de cena ligado.",
                "nr:max_generated", "2", "nr:scene_cut", "1"));
            l.Add(Make("Desempenho", "Até 6X: o máximo de fluidez do pacote. Corte de cena ligado.",
                "nr:max_generated", "5", "nr:scene_cut", "1"));
            l.Add(Make("Baixa latência", "2X, mais o overlay de FPS no tipo \"tempos de baixa latência\" para acompanhar.",
                "nr:max_generated", "1", "nr:scene_cut", "1",
                "opti:Menu:ShowFps", "true", "opti:Menu:FpsOverlayType", "6"));
            if (st != null && st.Profiles != null)
            {
                foreach (KeyValuePair<string, Dictionary<string, string>> kv in st.Profiles)
                {
                    ProfileDef p = new ProfileDef();
                    p.Name = kv.Key;
                    p.Builtin = false;
                    foreach (KeyValuePair<string, string> v in kv.Value) p.Values[v.Key] = v.Value;
                    p.Description = Describe(p);
                    l.Add(p);
                }
            }
            return l;
        }

        public static string Describe(ProfileDef p)
        {
            List<string> parts = new List<string>();
            string v;
            int mg;
            if (p.Values.TryGetValue("nr:max_generated", out v) && int.TryParse(v, out mg)) parts.Add("até " + (mg + 1) + "X");
            if (p.Values.TryGetValue("nr:path", out v) && v.Length > 0) parts.Add("path " + v);
            if (p.Values.TryGetValue("nr:scene_cut", out v)) parts.Add(v == "0" ? "corte de cena desligado" : "corte de cena ligado");
            if (p.Values.TryGetValue("opti:Menu:ShowFps", out v) && v == "true") parts.Add("overlay de FPS ligado");
            int n = 0;
            foreach (string k in p.Values.Keys) if (k.StartsWith("opti:Menu:Fps", StringComparison.OrdinalIgnoreCase)) n++;
            if (n > 0) parts.Add(n + " ajuste(s) do overlay");
            return parts.Count > 0 ? string.Join("  ·  ", parts.ToArray()) : "(vazio)";
        }

        // le a configuracao atual do jogo (nr_fg.ini + overlay/atalhos do OptiScaler.ini)
        public static Dictionary<string, string> Capture(string gameDir)
        {
            Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string nr = Path.Combine(AnrInstaller.GetDlssgDir(gameDir), "nr_fg.ini");
            string opti = Path.Combine(gameDir, "OptiScaler.ini");
            string[] nrKeys = new string[] { "path", "max_generated", "nits_per_unit", "scene_cut" };
            for (int i = 0; i < nrKeys.Length; i++)
            {
                string v = IniHelper.ReadValue(nr, "", nrKeys[i]);
                if (!string.IsNullOrEmpty(v)) r["nr:" + nrKeys[i]] = v;
            }
            if (File.Exists(opti))
            {
                for (int i = 0; i < FpsOverlay.Options.Length; i++)
                {
                    string k = FpsOverlay.Options[i].Key;
                    string v = IniHelper.ReadValue(opti, "Menu", k);
                    if (!string.IsNullOrEmpty(v)) r["opti:Menu:" + k] = v;
                }
                string sk = IniHelper.ReadValue(opti, "Menu", "ShortcutKey");
                if (!string.IsNullOrEmpty(sk)) r["opti:Menu:ShortcutKey"] = sk;
            }
            return r;
        }

        // aplica o perfil num jogo que ja tem o ANR FG instalado
        public static void Apply(ProfileDef p, string gameDir)
        {
            string nr = Path.Combine(AnrInstaller.GetDlssgDir(gameDir), "nr_fg.ini");
            string opti = Path.Combine(gameDir, "OptiScaler.ini");
            if (!File.Exists(nr)) throw new FileNotFoundException("O ANR FG não está instalado em " + gameDir);

            List<IniChange> nc = new List<IniChange>();
            List<IniChange> oc = new List<IniChange>();
            foreach (KeyValuePair<string, string> kv in p.Values)
            {
                string key = kv.Key;
                if (key.StartsWith("nr:", StringComparison.OrdinalIgnoreCase))
                {
                    nc.Add(new IniChange("", key.Substring(3), kv.Value));
                }
                else if (key.StartsWith("opti:", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = key.Substring(5);
                    int c = rest.IndexOf(':');
                    if (c <= 0) continue;
                    string sec = rest.Substring(0, c);
                    string k = rest.Substring(c + 1);
                    if (File.Exists(opti) && IniHelper.ReadValue(opti, sec, k) != null) oc.Add(new IniChange(sec, k, kv.Value));
                }
            }
            if (nc.Count > 0) IniHelper.SaveChanges(nr, nc.ToArray());
            if (oc.Count > 0) IniHelper.SaveChanges(opti, oc.ToArray());
        }
    }

    // ---------------------------------------------------------------- diagnostico
    public static class DiagReport
    {
        public static string Tail(string path, int maxBytes, int maxLines)
        {
            try
            {
                if (!File.Exists(path)) return "(arquivo não existe)";
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long start = Math.Max(0, fs.Length - maxBytes);
                    fs.Seek(start, SeekOrigin.Begin);
                    byte[] buf = new byte[fs.Length - start];
                    int n = fs.Read(buf, 0, buf.Length);
                    string text = Encoding.UTF8.GetString(buf, 0, n);
                    string[] lines = text.Replace("\r", "").Split('\n');
                    int from = Math.Max(0, lines.Length - maxLines);
                    StringBuilder sb = new StringBuilder();
                    for (int i = from; i < lines.Length; i++) sb.AppendLine(lines[i]);
                    return sb.ToString().TrimEnd();
                }
            }
            catch (Exception ex) { return "(não foi possível ler: " + ex.Message + ")"; }
        }

        public static string Build(GameInfo game, string gameDir)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== ANR FG Manager - diagnóstico ===");
            sb.AppendLine("Data: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Programa: v" + PackageStore.AppVersion);
            string src = PackageStore.UsingOverride ? "importado" : (PackageStore.HasEmbedded ? "embutido" : "ausente");
            sb.AppendLine("Pacote ANR FG: " + (string.IsNullOrEmpty(PackageStore.PackageVersion) ? "(não identificado)" : PackageStore.PackageVersion) + " (" + src + ")");
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " (64 bits)" : " (32 bits)"));
            sb.AppendLine(".NET (CLR): " + Environment.Version);
            try
            {
                GpuInfo gpu = HardwareAdvisor.GetGpuInfo();
                sb.AppendLine("GPU: " + gpu.Name + "  [" + gpu.Vendor + (string.IsNullOrEmpty(gpu.Arch) ? "" : " / " + gpu.Arch) + "]");
                sb.AppendLine("Tela: " + gpu.Width + "x" + gpu.Height);
            }
            catch { sb.AppendLine("GPU: (não foi possível ler)"); }
            string sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
            bool vc = File.Exists(Path.Combine(sys32, "VCRUNTIME140.dll")) && File.Exists(Path.Combine(sys32, "MSVCP140.dll"));
            sb.AppendLine("Visual C++ 2015-2022 x64: " + (vc ? "instalado" : "NÃO encontrado"));
            sb.AppendLine();

            sb.AppendLine("--- Jogo ---");
            if (string.IsNullOrEmpty(gameDir))
            {
                sb.AppendLine("(nenhum jogo selecionado)");
                return sb.ToString();
            }
            if (game != null)
            {
                sb.AppendLine("Nome: " + game.Name);
                sb.AppendLine("Loja: " + game.Store + "   API: " + game.Api + "   Engine: " + game.Engine);
            }
            sb.AppendLine("Pasta do .exe: " + gameDir);
            GameState s = AnrInstaller.GetGameState(gameDir);
            sb.AppendLine("Instalado por este programa: " + (s.Installed ? "sim (" + s.Proxy + ", " + (s.InstalledAt ?? "?") + ")" : "não") + (s.Foreign ? "   [há outro OptiScaler na pasta]" : ""));
            if (s.Installed)
            {
                string detail;
                string h = Health.Check(gameDir, out detail);
                sb.AppendLine("Saúde: " + (h == Health.Ok ? "ok" : (h == Health.Broken ? "PROBLEMA - " + detail : (h == Health.Outdated ? "pacote desatualizado - " + detail : h))));
                sb.AppendLine("Pacote instalado: " + (string.IsNullOrEmpty(s.PackageVersion) ? "(não registrado)" : s.PackageVersion));
            }
            sb.AppendLine();

            string dl = AnrInstaller.GetDlssgDir(gameDir);
            string nr = Path.Combine(dl, "nr_fg.ini");
            string opti = Path.Combine(gameDir, "OptiScaler.ini");
            sb.AppendLine("--- nr_fg.ini ---");
            sb.AppendLine(File.Exists(nr) ? KeyLines(nr, null) : "(não existe)");
            sb.AppendLine();
            sb.AppendLine("--- OptiScaler.ini (chaves principais) ---");
            if (File.Exists(opti))
            {
                string[] pick = new string[] {
                    "FrameGen|Enabled", "FrameGen|FGInput", "FrameGen|FGOutput", "Upscalers|Dx12Upscaler",
                    "Log|LogToFile", "Log|LogLevel", "Menu|ShortcutKey", "Menu|ShowFps", "Menu|FpsOverlayType", "Menu|FpsOverlayPos"
                };
                for (int i = 0; i < pick.Length; i++)
                {
                    string[] sk = pick[i].Split('|');
                    string v = IniHelper.ReadValue(opti, sk[0], sk[1]);
                    sb.AppendLine(sk[1] + " = " + (v ?? "(ausente)"));
                }
            }
            else sb.AppendLine("(não existe)");
            sb.AppendLine();

            string newest = null;
            try
            {
                if (Directory.Exists(dl))
                {
                    FileInfo[] logs = new DirectoryInfo(dl).GetFiles("nr_fg-*.log");
                    DateTime best = DateTime.MinValue;
                    for (int i = 0; i < logs.Length; i++)
                        if (logs[i].LastWriteTimeUtc > best) { best = logs[i].LastWriteTimeUtc; newest = logs[i].FullName; }
                }
            }
            catch { }
            sb.AppendLine("--- Último log do ANR FG (final) ---");
            sb.AppendLine(newest != null ? Path.GetFileName(newest) + "\n" + Tail(newest, 64 * 1024, 60) : "(nenhum log ainda)");
            sb.AppendLine();
            sb.AppendLine("--- OptiScaler.log (final) ---");
            sb.AppendLine(Tail(Path.Combine(gameDir, "OptiScaler.log"), 64 * 1024, 40));
            return sb.ToString();
        }

        private static string KeyLines(string path, string section)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t[0] == ';' || t[0] == '[') continue;
                    sb.AppendLine(t);
                }
            }
            catch (Exception ex) { sb.AppendLine("(erro: " + ex.Message + ")"); }
            return sb.ToString().TrimEnd();
        }
    }

    // ---------------------------------------------------------------- iniciar com o Windows
    public static class StartupReg
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ANR FG Manager";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    return k != null && k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) return;
                    if (on) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" /tray");
                    else k.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- backup das configuracoes
    public static class SettingsBackup
    {
        private static string[] Files()
        {
            return new string[] {
                AppSettings.GetSettingsFile(),
                AppSettings.GetManualFile(),
                AppSettings.GetHiddenFile(),
                Path.Combine(AppSettings.GetDataDir(), "banners.tsv")
            };
        }

        public static int Export(string zipPath)
        {
            int n = 0;
            string[] files = Files();
            using (FileStream fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                for (int i = 0; i < files.Length; i++)
                {
                    if (!File.Exists(files[i])) continue;
                    ZipArchiveEntry e = za.CreateEntry(Path.GetFileName(files[i]), CompressionLevel.Optimal);
                    using (Stream dst = e.Open())
                    {
                        byte[] data = File.ReadAllBytes(files[i]);
                        dst.Write(data, 0, data.Length);
                    }
                    n++;
                }
            }
            return n;
        }

        // restaura so os nomes conhecidos (nada de caminhos arbitrarios do .zip)
        public static int Import(string zipPath)
        {
            int n = 0;
            string[] files = Files();
            using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileName(files[i]);
                    ZipArchiveEntry e = null;
                    for (int j = 0; j < za.Entries.Count; j++)
                    {
                        if (string.Equals(za.Entries[j].FullName, name, StringComparison.OrdinalIgnoreCase)) { e = za.Entries[j]; break; }
                    }
                    if (e == null) continue;
                    using (Stream src = e.Open())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        src.CopyTo(ms);
                        File.WriteAllBytes(files[i], ms.ToArray());
                    }
                    n++;
                }
            }
            return n;
        }
    }

    // ---------------------------------------------------------------- idioma da interface (textos fixos)
    public static class Loc
    {
        public static bool En;
        private static readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> upMap = new Dictionary<string, string>(StringComparer.Ordinal);

        public static void Init(string setting)
        {
            string s = (setting ?? "auto").ToLowerInvariant();
            if (s == "en") En = true;
            else if (s == "pt") En = false;
            else En = !CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase);
            if (En && map.Count == 0) Fill();
        }

        private static void Add(string pt, string en)
        {
            map[pt] = en;
            string up = pt.ToUpperInvariant();
            if (!upMap.ContainsKey(up)) upMap[up] = en;
        }

        public static string T(string s)
        {
            if (!En || string.IsNullOrEmpty(s)) return s;
            string r;
            return map.TryGetValue(s, out r) ? r : s;
        }

        public static void ApplyMenu(ToolStripItemCollection items)
        {
            if (!En || items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                ToolStripItem it = items[i];
                if (it is ToolStripSeparator) continue;
                it.Text = T(it.Text);
                ToolStripMenuItem mi = it as ToolStripMenuItem;
                if (mi != null && mi.HasDropDownItems) ApplyMenu(mi.DropDownItems);
            }
        }

        public static void Apply(Control root, ToolTip tip)
        {
            if (!En || root == null) return;
            Form fm = root as Form;
            if (fm != null) fm.Text = T(fm.Text);
            Walk(root, tip);
        }

        public static void Apply(Control root) { Apply(root, null); }

        private static void Walk(Control c, ToolTip tip)
        {
            if (c is CardPanel)
            {
                CardPanel cp = (CardPanel)c;
                string ct = cp.Title;
                string cr;
                if (!string.IsNullOrEmpty(ct) && upMap.TryGetValue(ct, out cr)) cp.Title = cr;
            }
            else if (c is ComboBox)
            {
                ComboBox cb = (ComboBox)c;
                int sel = cb.SelectedIndex;
                bool any = false;
                object[] items = new object[cb.Items.Count];
                for (int i = 0; i < items.Length; i++)
                {
                    string o = Convert.ToString(cb.Items[i]);
                    string t = T(o);
                    if (!string.Equals(o, t, StringComparison.Ordinal)) any = true;
                    items[i] = t;
                }
                if (any)
                {
                    cb.BeginUpdate();
                    cb.Items.Clear();
                    cb.Items.AddRange(items);
                    if (sel >= 0 && sel < cb.Items.Count) cb.SelectedIndex = sel;
                    cb.EndUpdate();
                }
            }
            else if (c is RoundBox)
            {
                RoundBox rb = (RoundBox)c;
                if (!string.IsNullOrEmpty(rb.CueText)) rb.SetCue(T(rb.CueText));
            }
            else if (c is Label || c is ButtonBase)
            {
                c.Text = T(c.Text);
            }
            if (tip != null)
            {
                string tt = tip.GetToolTip(c);
                if (!string.IsNullOrEmpty(tt))
                {
                    string t2 = T(tt);
                    if (!string.Equals(tt, t2, StringComparison.Ordinal)) tip.SetToolTip(c, t2);
                }
            }
            if (c.ContextMenuStrip != null) ApplyMenu(c.ContextMenuStrip.Items);
            for (int i = 0; i < c.Controls.Count; i++) Walk(c.Controls[i], tip);
        }

        private static void Fill()
        {
            Add("Só D3D12 / Vulkan", "D3D12 / Vulkan only");
            Add("Só instalados", "Installed only");
            Add("Incluir outros programas", "Include other programs");
            Add("Procurar .exe...", "Browse .exe...");
            Add("Atualizar", "Refresh");
            Add("Configurações", "Settings");
            Add("▶   Jogar", "▶   Play");
            Add("Instalar / Atualizar", "Install / Update");
            Add("Desinstalar", "Uninstall");
            Add("Procurar...", "Browse...");
            Add("Abrir pasta", "Open folder");
            Add("Nome com que o OptiScaler será carregado", "File name OptiScaler is loaded as");
            Add("Mantém o nome já usado, se houver instalação.", "Keeps the name already in use, if installed.");
            Add("Redefinir configurações", "Reset settings");
            Add("Reparar instalação", "Repair install");
            Add("Perfis...", "Profiles...");
            Add("Copiar diagnóstico", "Copy diagnostics");
            Add("Saída da instalação", "Install output");
            Add("nr_fg.ini  ·  reinicie o jogo após salvar", "nr_fg.ini  ·  restart the game after saving");
            Add("Caminho de convolução (path)", "Convolution path");
            Add("auto = ordem medida para a sua GPU", "auto = order measured for your GPU");
            Add("Multiplicador de quadros", "Frame multiplier");
            Add("Nits por unidade (HDR10 / PQ)", "Nits per unit (HDR10 / PQ)");
            Add("luminância do 1.0 linear (padrão 80)", "luminance of linear 1.0 (default 80)");
            Add("Não interpolar em cortes de cena (scene_cut)", "Do not interpolate on scene cuts (scene_cut)");
            Add("Modelo", "Model");
            Add("Salvar", "Save");
            Add("Recarregar", "Reload");
            Add("Redefinir ao padrão", "Reset to default");
            Add("OptiScaler.ini  ·  os demais ajustes ficam no menu do OptiScaler, dentro do jogo", "OptiScaler.ini  ·  other settings are in the OptiScaler menu, inside the game");
            Add("auto segue a opção DLSS FG do jogo", "auto follows the game's DLSS FG option");
            Add("Entrada do FG (FGInput)", "FG input (FGInput)");
            Add("Saída do FG (FGOutput)", "FG output (FGOutput)");
            Add("ou uma pasta em 'custom'", "or a folder under 'custom'");
            Add("Gravar OptiScaler.log (LogToFile)", "Write OptiScaler.log (LogToFile)");
            Add("Nível do log (LogLevel)", "Log level (LogLevel)");
            Add("0 Trace, 1 Debug, 2 Info, 3 Aviso, 4 Erro", "0 Trace, 1 Debug, 2 Info, 3 Warning, 4 Error");
            Add("Tecla do menu (ShortcutKey)", "Menu key (ShortcutKey)");
            Add("Padrão", "Default");
            Add("Nenhuma", "None");
            Add("Uma tecla só: o .ini do OptiScaler não aceita combinações como Ctrl+Insert.", "A single key only: OptiScaler's .ini does not accept combinations like Ctrl+Insert.");
            Add("Restaurar cópia", "Restore copy");
            Add("Seu PC", "Your PC");
            Add("GPU", "GPU");
            Add("Arquitetura", "Architecture");
            Add("Tela", "Display");
            Add("Jogo selecionado", "Selected game");
            Add("Jogo", "Game");
            Add("API gráfica", "Graphics API");
            Add("DLL do OptiScaler", "OptiScaler DLL");
            Add("Recomendação", "Recommendation");
            Add("Aplicar recomendação", "Apply recommendation");
            Add("Reanalisar", "Re-analyze");
            Add("● Ao vivo", "● Live");
            Add("Arquivo", "File");
            Add("Seguir o fim", "Follow the end");
            Add("Copiar", "Copy");
            Add("Reunir .zip", "Collect .zip");
            Add("Cancelar", "Cancel");
            Add("Salvar e atualizar", "Save and refresh");
            Add("Pastas de busca  (cada subpasta delas é tratada como um jogo)", "Search folders  (each subfolder is treated as a game)");
            Add("Adicionar...", "Add...");
            Add("Remover", "Remove");
            Add("Pastas excluídas  (nunca são procuradas nem mostradas, com tudo que há dentro)", "Excluded folders  (never searched or shown, with everything inside)");
            Add("Ignorar pastas cujo nome contenha  (separe por vírgula; vale para pastas comuns, Xbox e programas)", "Ignore folders whose name contains  (comma-separated; applies to common folders, Xbox and programs)");
            Add("Procurar também em pastas chamadas Games e Jogos, na raiz dos discos", "Also search folders named Games and Jogos at the root of the drives");
            Add("Minimizar para a bandeja ao iniciar um jogo pelo botão Jogar", "Minimize to the tray when starting a game with the Play button");
            Add("Baixar banners dos jogos da Steam (usa a internet; o cache da Steam é usado primeiro)", "Download banners for Steam games (uses the internet; the Steam cache is used first)");
            Add("Procurar banner na internet quando o jogo não tiver (inclui os adicionados manualmente)", "Search the internet for a banner when the game has none (includes manually added games)");
            Add("Usa o SteamGridDB (com a chave abaixo), a loja da Steam e a Wikipédia. Só o nome do jogo é enviado.", "Uses SteamGridDB (with the key below), the Steam store and Wikipedia. Only the game name is sent.");
            Add("Ao fechar a janela (X), manter o programa na bandeja em segundo plano", "When closing the window (X), keep the program in the tray in the background");
            Add("Sair do programa agora", "Quit the program now");
            Add("Iniciar com o Windows (já na bandeja, em segundo plano)", "Start with Windows (straight to the tray, in the background)");
            Add("Idioma da interface  (vale depois de reiniciar o programa)", "Interface language  (applies after restarting the program)");
            Add("Mensagens de erro e de andamento continuam em português.", "Error and progress messages are still in Portuguese.");
            Add("Backup das configurações", "Settings backup");
            Add("Exportar configurações...", "Export settings...");
            Add("Importar configurações...", "Import settings...");
            Add("Atualizações  ·  canal e versões anteriores", "Updates  ·  channel and previous versions");
            Add("Incluir pré-lançamentos (pre-release) nas atualizações do pacote ANR FG", "Include pre-releases in ANR FG package updates");
            Add("Incluir pré-lançamentos (pre-release) nas atualizações do programa", "Include pre-releases in program updates");
            Add("Versões anteriores do pacote ANR FG...", "Previous ANR FG package versions...");
            Add("Versões anteriores do programa...", "Previous program versions...");
            Add("Jogos ocultos  (para ocultar um: clique com o botão direito no jogo da lista)", "Hidden games  (to hide one: right-click the game in the list)");
            Add("Restaurar", "Restore");
            Add("Fechar", "Close");
            Add("Escolha uma versão e instale. Serve para voltar a uma anterior se a mais nova der problema.", "Pick a version and install it. Use it to go back to an earlier one if the newest has problems.");
            Add("Mostrar pré-lançamentos (pre-release)", "Show pre-releases");
            Add("Aplicar a este jogo", "Apply to this game");
            Add("Aos selecionados", "To selected");
            Add("A todos os instalados", "To all installed");
            Add("Salvar a configuração atual como perfil...", "Save current settings as a profile...");
            Add("Excluir perfil", "Delete profile");
            Add("Perfis  ·  ajustam multiplicador, path e overlay de uma vez", "Profiles  ·  set multiplier, path and overlay at once");
            Add("Pacote ANR FG  ·  atualizações pelo GitHub", "ANR FG package  ·  updates from GitHub");
            Add("Repositório oficial das releases do ANR FG (padrão: apex-compute/ANR).", "Official ANR FG releases repository (default: apex-compute/ANR).");
            Add("Verificar agora", "Check now");
            Add("Baixar e importar", "Download and import");
            Add("Programa (ANR FG Manager)  ·  atualizações pelo GitHub", "Program (ANR FG Manager)  ·  updates from GitHub");
            Add("Releases do próprio programa (padrão: MrFrame20/Mr.Frame-anr-fg-manager).", "The program's own releases (default: MrFrame20/Mr.Frame-anr-fg-manager).");
            Add("Verificar", "Check");
            Add("Token do GitHub (opcional): evita o erro de limite de consultas, ex.: com VPN", "GitHub token (optional): avoids the rate-limit error, e.g. on a VPN");
            Add("Crie em github.com/settings/tokens (token clássico, sem marcar nenhuma permissão). Sobe o limite de 60 para 5000 consultas por hora. Fica só neste PC (e no backup das configurações).", "Create one at github.com/settings/tokens (classic token, no permissions ticked). Raises the limit from 60 to 5000 requests per hour. Stays on this PC (and in the settings backup).");
            Add("Atualizar o programa", "Update the program");
            Add("Verificar atualizações ao abrir o programa", "Check for updates when the program opens");
            Add("Importar pacote manualmente", "Import a package manually");
            Add("Use um .zip de pacote que você já baixou (ex.: anr-fg-V.B21-full.zip).", "Use a package .zip you already downloaded (e.g. anr-fg-V.B21-full.zip).");
            Add("Escolher arquivo .zip...", "Choose .zip file...");
            Add("Voltar ao pacote embutido", "Back to the embedded package");
            Add("Atualizar em todos os jogos instalados", "Update in all installed games");
            Add("Atualizar só os desatualizados", "Update only the outdated ones");
            Add("Onde esta configuração vale", "Where this setting applies");
            Add("Global  ·  todos os jogos", "Global  ·  all games");
            Add("Só este jogo", "This game only");
            Add("Overlay de FPS", "FPS overlay");
            Add("Avançado", "Advanced");
            Add("Salvar e aplicar", "Save and apply");
            Add("Mostrar avançado", "Show advanced");
            Add("Sim", "Yes");
            Add("Não", "No");
            Add("Inclui programas do registro do Windows que não vêm de launchers de jogos", "Includes programs from the Windows registry that do not come from game launchers");
            Add("Filtrar pela plataforma (launcher)", "Filter by platform (launcher)");
            Add("Ordem da lista", "List order");
            Add("Adicionar um jogo manualmente escolhendo o .exe dele", "Add a game manually by picking its .exe");
            Add("Busca completa em todos os discos (mais lenta). Ao abrir, só o que mudou é verificado.", "Full search on all drives (slower). When the program opens, only what changed is checked.");
            Add("Pastas de busca, pastas excluídas, nomes ignorados, bandeja e jogos ocultos", "Search folders, excluded folders, ignored names, tray and hidden games");
            Add("Abre o jogo (pela Steam ou Epic, quando for o caso)", "Opens the game (through Steam or Epic, when applicable)");
            Add("Instala o ANR FG neste jogo, ou atualiza se já estiver instalado", "Installs ANR FG in this game, or updates it if already installed");
            Add("Escolher manualmente a pasta onde fica o .exe do jogo", "Manually choose the folder that holds the game's .exe");
            Add("Abrir esta pasta no Explorer", "Open this folder in Explorer");
            Add("Volta o nr_fg.ini e o OptiScaler.ini deste jogo ao padrão do pacote", "Returns this game's nr_fg.ini and OptiScaler.ini to the package defaults");
            Add("Reinstala os arquivos que faltam (ex.: depois de verificar/atualizar o jogo na Steam), mantendo suas configurações", "Reinstalls missing files (e.g. after verifying/updating the game on Steam), keeping your settings");
            Add("Perfis prontos (Qualidade, Desempenho...) e os seus: aplica multiplicador, path e overlay de uma vez", "Ready-made profiles (Quality, Performance...) and your own: sets multiplier, path and overlay at once");
            Add("Copia para a área de transferência um relatório (GPU, Windows, versões, estado do jogo e final dos logs)", "Copies a report to the clipboard (GPU, Windows, versions, game state and end of the logs)");
            Add("Restaura o nr_fg.ini original do pacote neste jogo", "Restores the package's original nr_fg.ini in this game");
            Add("Clique no campo e pressione a tecla que abre o menu do OptiScaler no jogo", "Click the field and press the key that opens the OptiScaler menu in the game");
            Add("Volta para a tecla padrão (Insert)", "Back to the default key (Insert)");
            Add("Desativa o atalho do menu", "Disables the menu shortcut");
            Add("Restaura o OptiScaler.ini original do pacote neste jogo", "Restores the package's original OptiScaler.ini in this game");
            Add("Volta ao OptiScaler.ini como estava antes da primeira edição por este programa", "Returns to OptiScaler.ini as it was before this program first edited it");
            Add("Acompanha o log em tempo real, enquanto o jogo roda", "Follows the log in real time while the game runs");
            Add("Mostra o arquivo de log como ele está (parado), sem atualizar", "Shows the log file as it is (static), without updating");
            Add("Relê a lista de logs e volta para o mais novo", "Re-reads the log list and goes back to the newest");
            Add("Cria um .zip na Área de Trabalho com o nr_fg-*.log mais recente e o OptiScaler.log", "Creates a .zip on the Desktop with the newest nr_fg-*.log and OptiScaler.log");
            Add("Salva configurações, jogos manuais, jogos ocultos, perfis e banners num .zip (inclui a chave do SteamGridDB, se houver)", "Saves settings, manual games, hidden games, profiles and banners in a .zip (includes the SteamGridDB key, if any)");
            Add("Uma configuração só, aplicada em todos os jogos com o ANR FG instalado", "A single setting, applied to every game with ANR FG installed");
            Add("Configuração própria deste jogo; ele deixa de receber a global", "This game's own setting; it stops receiving the global one");
            Add("Buscar jogo...", "Search game...");
            Add("Filtrar linhas do log...", "Filter log lines...");
            Add("Chave da API do SteamGridDB (opcional)", "SteamGridDB API key (optional)");
            Add("auto (padrão)", "auto (default)");
            Add("Todos os launchers", "All launchers");
            Add("Jogar", "Play");
            Add("Abrir pasta do .exe", "Open .exe folder");
            Add("Abrir pasta do jogo (raiz)", "Open game folder (root)");
            Add("Copiar caminho do .exe", "Copy .exe path");
            Add("Ocultar (não é um jogo)", "Hide (not a game)");
            Add("Remover da lista (só jogos manuais)", "Remove from list (manual games only)");
            Add("Instalar / atualizar o ANR FG nos selecionados", "Install / update ANR FG on selected");
            Add("Desinstalar o ANR FG dos selecionados", "Uninstall ANR FG from selected");
            Add("Aplicar um perfil aos selecionados...", "Apply a profile to selected...");
            Add("Banner: buscar na internet...", "Banner: search the internet...");
            Add("Banner: escolher imagem...", "Banner: choose image...");
            Add("Banner: remover o personalizado", "Banner: remove the custom one");
            Add("Abrir o ANR FG Manager", "Open ANR FG Manager");
            Add("Sair", "Quit");
            Add("Selecione um jogo na lista\r\n\r\nou use  Procurar .exe...  para indicar um que não apareceu.", "Select a game in the list\r\n\r\nor use  Browse .exe...  to point to one that did not show up.");
            Add("Requer o Visual C++ 2015–2022 (x64) · baixar", "Requires Visual C++ 2015–2022 (x64) · download");
            Add("obter chave", "get key");
            Add("atualizações disponíveis", "updates available");
            Add("abrir releases", "open releases");
            Add("Perfis de configuração", "Configuration profiles");
            Add("Atualizações", "Updates");
            Add("Confirmar", "Confirm");
            Add("Nome (A–Z)", "Name (A–Z)");
            Add("Nome (Z–A)", "Name (Z–A)");
            Add("Launcher", "Launcher");
            Add("Instalados primeiro", "Installed first");
            Add("Automático (dxgi.dll, ou winmm.dll em jogos Vulkan)", "Automatic (dxgi.dll, or winmm.dll on Vulkan games)");
            Add("Todos os níveis", "All levels");
            Add("Avisos e erros", "Warnings and errors");
            Add("Só erros", "Errors only");
            Add("Automático (idioma do Windows)", "Automatic (Windows language)");
            Add("Português", "Portuguese");
            Add("Salvar perfil", "Save profile");
            Add("Pasta escolhida manualmente", "Folder chosen manually");
            Add("Pronto para instalar", "Ready to install");
            Add("REPARAR", "REPAIR");
            Add("ATUALIZAR", "UPDATE");
            Add("INSTALADO", "INSTALLED");
            Add("OPTISCALER", "OPTISCALER");
            Add("● FG ativo", "● FG active");
            Add("  ·  até ", "  ·  up to ");
            Add("Pacote ANR FG", "ANR FG package");
            Add("Programa", "Program");
            Add("Versões do pacote ANR FG", "ANR FG package versions");
            Add("Versões do programa", "Program versions");
        }
    }
}
