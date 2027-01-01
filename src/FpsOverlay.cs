using System;
using System.Collections.Generic;
using System.IO;

namespace AnrFgManager
{
    // descreve uma opcao do overlay de FPS do OptiScaler.ini (secao [Menu])
    public class FpsOption
    {
        public string Key;
        public string Label;
        public string Kind;          // "choice" | "number" | "key"
        public string Hint = "";
        public string DefaultName = "";   // nome da tecla padrao (Kind = "key")
        public string[] Values;      // valores gravados no .ini (sem o "auto")
        public string[] Labels;      // textos mostrados para cada valor
        public bool Advanced;

        public FpsOption(string key, string label, string kind, bool advanced)
        {
            Key = key;
            Label = label;
            Kind = kind;
            Advanced = advanced;
        }
    }

    // leitura, gravacao e preservacao das opcoes de overlay de FPS (e das teclas) no OptiScaler.ini
    public static class FpsOverlay
    {
        public const string Section = "Menu";
        public static readonly FpsOption[] Options = Build();

        private static FpsOption Bool(string key, string label, bool adv)
        {
            FpsOption o = new FpsOption(key, label, "choice", adv);
            o.Values = new string[] { "true", "false" };
            o.Labels = new string[] { "Ligado", "Desligado" };
            return o;
        }

        private static FpsOption Choice(string key, string label, string[] values, string[] labels, bool adv)
        {
            FpsOption o = new FpsOption(key, label, "choice", adv);
            o.Values = values;
            o.Labels = labels;
            return o;
        }

        private static FpsOption Number(string key, string label, string hint, bool adv)
        {
            FpsOption o = new FpsOption(key, label, "number", adv);
            o.Hint = hint;
            return o;
        }

        private static FpsOption KeyOpt(string key, string label, string defaultName, bool adv)
        {
            FpsOption o = new FpsOption(key, label, "key", adv);
            o.DefaultName = defaultName;
            return o;
        }

        private static FpsOption[] Build()
        {
            List<FpsOption> l = new List<FpsOption>();
            l.Add(Bool("ShowFps", "Mostrar o overlay de FPS", false));
            l.Add(Choice("FpsOverlayType", "Tipo de overlay",
                new string[] { "0", "1", "2", "3", "4", "5", "6", "7" },
                new string[] { "Só FPS", "Simples", "Detalhado", "Detalhado + gráfico", "Completo", "Completo + gráfico", "Tempos de baixa latência", "Personalizado" }, false));
            l.Add(Choice("FpsOverlayPos", "Posição na tela",
                new string[] { "0", "1", "2", "3", "4", "5", "6" },
                new string[] { "Topo à esquerda", "Topo à direita", "Base à esquerda", "Base à direita", "Topo ao centro", "Base ao centro", "Personalizada (X / Y)" }, false));
            l.Add(Number("FpsScale", "Tamanho (escala)", "ex.: 0,5 a 3", false));
            l.Add(Number("FpsOverlayAlpha", "Opacidade do fundo", "0 a 1", false));
            l.Add(Bool("FpsOverlayHorizontal", "Layout horizontal", false));
            l.Add(Bool("FpsOverlayShowRatio", "Mostrar a proporção do upscale", false));
            l.Add(KeyOpt("FpsShortcutKey", "Tecla: mostrar / esconder", "Page Up", false));
            l.Add(KeyOpt("FpsCycleShortcutKey", "Tecla: trocar o tipo", "Page Down", false));

            l.Add(Number("FpsOverlayPosX", "Posição X (se personalizada)", "0 a 1", true));
            l.Add(Number("FpsOverlayPosY", "Posição Y (se personalizada)", "0 a 1", true));
            l.Add(Bool("FpsOverlayCompactLabels", "Rótulos compactos", true));
            l.Add(Bool("FpsOverlayHideAverages", "Ocultar as médias", true));
            l.Add(Number("FpsOverlayFontSize", "Tamanho da fonte", "8 a 48", true));
            l.Add(Number("FpsOverlayUpdateInterval", "Intervalo de atualização (ms)", "0 a 1000", true));
            l.Add(Number("FpsOverlayRounding", "Arredondamento dos cantos", "0 a 16", true));
            l.Add(Choice("FpsOverlayShadow", "Sombra do texto",
                new string[] { "0", "1", "2" },
                new string[] { "Desligada", "Sombra", "Contorno" }, true));
            l.Add(KeyOpt("FGShortcutKey", "Tecla: Frame Generation liga/desliga", "End", true));
            return l.ToArray();
        }

        // chaves que o usuario costuma ajustar e que a reinstalacao (que copia o .ini do pacote) apagaria
        public static bool IsPreservedKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return key.Equals("ShortcutKey", StringComparison.OrdinalIgnoreCase)
                || key.Equals("ShowFps", StringComparison.OrdinalIgnoreCase)
                || key.Equals("FGShortcutKey", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("Fps", StringComparison.OrdinalIgnoreCase);
        }

        // copia das chaves de overlay/atalhos que o usuario mudou (valor diferente de "auto")
        public static Dictionary<string, string> Snapshot(string iniPath)
        {
            Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(iniPath)) return r;
                string cur = "";
                string[] lines = File.ReadAllLines(iniPath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string t = lines[i].Trim();
                    if (t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']') { cur = t.Substring(1, t.Length - 2); continue; }
                    if (t.Length == 0 || t[0] == ';') continue;
                    if (!string.Equals(cur, Section, StringComparison.OrdinalIgnoreCase)) continue;
                    int eq = t.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = t.Substring(0, eq).Trim();
                    string v = t.Substring(eq + 1).Trim();
                    if (IsPreservedKey(k) && v.Length > 0 && !v.Equals("auto", StringComparison.OrdinalIgnoreCase)) r[k] = v;
                }
            }
            catch { }
            return r;
        }

        // grava os valores no .ini (so chaves que ja existem na secao, para nao gravar no lugar errado)
        public static void Apply(string iniPath, Dictionary<string, string> values)
        {
            if (values == null || values.Count == 0 || !File.Exists(iniPath)) return;
            List<IniChange> ch = new List<IniChange>();
            foreach (KeyValuePair<string, string> kv in values)
            {
                if (string.IsNullOrEmpty(kv.Key)) continue;
                if (IniHelper.ReadValue(iniPath, Section, kv.Key) == null) continue;
                ch.Add(new IniChange(Section, kv.Key, string.IsNullOrEmpty(kv.Value) ? "auto" : kv.Value));
            }
            if (ch.Count > 0) IniHelper.SaveChanges(iniPath, ch.ToArray());
        }

        // valores atuais das opcoes mostradas na tela ("auto" quando ausente)
        public static Dictionary<string, string> ReadOptions(string iniPath)
        {
            Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Options.Length; i++)
            {
                string v = File.Exists(iniPath) ? IniHelper.ReadValue(iniPath, Section, Options[i].Key) : null;
                r[Options[i].Key] = string.IsNullOrEmpty(v) ? "auto" : v;
            }
            return r;
        }
    }
}
