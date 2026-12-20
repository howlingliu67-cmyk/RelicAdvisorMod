using System;
using System.Collections.Generic;
using System.Text;

namespace RelicAdvisorMod
{
    internal sealed class ChipPreset
    {
        public string Id = "";
        public string Name = "";
        public string Hero = "";
        public string Author = "";
        public string Note = "";
        public List<string> Core = new List<string>();
        public List<string> First = new List<string>();
        public List<string> Second = new List<string>();
        public List<string> Avoid = new List<string>();

        public List<string> TierList(string tier)
        {
            if (tier == "core") return Core;
            if (tier == "first") return First;
            if (tier == "second") return Second;
            if (tier == "avoid") return Avoid;
            return null;
        }

        public string TierOf(string chip)
        {
            if (Core.Contains(chip)) return "core";
            if (First.Contains(chip)) return "first";
            if (Second.Contains(chip)) return "second";
            if (Avoid.Contains(chip)) return "avoid";
            return "";
        }

        public bool RemoveChip(string chip)
        {
            bool removed = false;
            if (Core.Remove(chip)) removed = true;
            if (First.Remove(chip)) removed = true;
            if (Second.Remove(chip)) removed = true;
            if (Avoid.Remove(chip)) removed = true;
            return removed;
        }

        public void SetTier(string chip, string tier)
        {
            if (string.IsNullOrEmpty(chip)) return;
            RemoveChip(chip);
            var list = TierList(tier);
            if (list != null && !list.Contains(chip)) list.Add(chip);
        }

        public int ChipCount { get { return Core.Count + First.Count + Second.Count + Avoid.Count; } }
    }

    internal sealed class PresetImportResult
    {
        public ChipPreset Preset;
        public string Error = "";
        public List<string> Warnings = new List<string>();
    }

    /// <summary>玩家筹码预设库：预设存在模组目录 presets.json；「官方预设」不落盘，表示沿用官方推荐规则。</summary>
    internal sealed class PresetStore
    {
        public const string OfficialName = "官方预设";
        private const int NameMax = 24;
        private const int AuthorMax = 24;
        private const int NoteMax = 120;

        private readonly string _path;
        private readonly AdvisorDatabase _db;
        public readonly List<ChipPreset> Presets = new List<ChipPreset>();
        public string LoadError = "";

        public PresetStore(string dir, AdvisorDatabase db)
        {
            _db = db;
            if (!string.IsNullOrEmpty(dir))
                _path = dir.TrimEnd('\\', '/') + "/presets.json";
            Load();
        }

        public static string TierWord(string tier)
        {
            if (tier == "core") return "必选";
            if (tier == "first") return "推荐";
            if (tier == "second") return "可选";
            if (tier == "avoid") return "不选";
            return "";
        }

        public static string TierFromWord(string word)
        {
            switch ((word ?? "").Trim())
            {
                case "必选": return "core";
                case "推荐": return "first";
                case "可选": return "second";
                case "不选": return "avoid";
            }
            return "";
        }

        public ChipPreset FindByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < Presets.Count; i++)
                if (string.Equals(Presets[i].Name, name, StringComparison.Ordinal)) return Presets[i];
            return null;
        }

        public ChipPreset FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Presets.Count; i++)
                if (string.Equals(Presets[i].Id, id, StringComparison.Ordinal)) return Presets[i];
            return null;
        }

        public string UniqueName(string wanted, string exceptId = null)
        {
            string baseName = CleanField(wanted, NameMax);
            if (string.IsNullOrEmpty(baseName)) baseName = "未命名方案";
            baseName = baseName.Replace('【', '〔').Replace('】', '〕');
            string name = baseName;
            int n = 2;
            while (true)
            {
                bool taken = false;
                for (int i = 0; i < Presets.Count; i++)
                {
                    var p = Presets[i];
                    if (exceptId != null && p.Id == exceptId) continue;
                    if (string.Equals(p.Name, name, StringComparison.Ordinal)) { taken = true; break; }
                }
                if (!taken) return name;
                name = baseName + "（" + n + "）";
                n++;
            }
        }

        public ChipPreset NewPreset(string name = null)
        {
            var p = new ChipPreset
            {
                Id = "p" + DateTime.UtcNow.Ticks.ToString(),
                Name = UniqueName(string.IsNullOrEmpty(name) ? "我的预设" : name),
            };
            Presets.Add(p);
            Save();
            return p;
        }

        public bool Delete(ChipPreset p)
        {
            if (p == null) return false;
            bool removed = Presets.Remove(p);
            if (removed) Save();
            return removed;
        }

        private static string CleanField(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < 32) continue;
                sb.Append(c);
                if (sb.Length >= max) break;
            }
            return sb.ToString().Trim();
        }

        // ------------------------------------------------------------------ 文件读写

        public void Load()
        {
            Presets.Clear();
            LoadError = "";
            if (string.IsNullOrEmpty(_path)) { LoadError = "无法定位模组目录"; return; }
            string text;
            try { text = System.IO.File.ReadAllText(_path); }
            catch { return; } // 首次运行没有预设文件
            try
            {
                var root = MiniJson.Parse(text) as Dictionary<string, object>;
                if (root == null) return;
                var list = JsonExt.AsList(root.ContainsKey("presets") ? root["presets"] : null);
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    var p = new ChipPreset
                    {
                        Id = d.Str("id").Trim(),
                        Name = CleanField(d.Str("name"), NameMax),
                        Hero = CleanField(d.Str("hero"), 24),
                        Author = CleanField(d.Str("author"), AuthorMax),
                        Note = CleanField(d.Str("note"), NoteMax),
                    };
                    if (string.IsNullOrEmpty(p.Id)) p.Id = "p" + i + "_" + DateTime.UtcNow.Ticks.ToString();
                    if (string.IsNullOrEmpty(p.Name)) p.Name = UniqueName("未命名方案");
                    AddResolvedChips(p.Core, d.StrList("core"));
                    AddResolvedChips(p.First, d.StrList("first"));
                    AddResolvedChips(p.Second, d.StrList("second"));
                    AddResolvedChips(p.Avoid, d.StrList("avoid"));
                    var seen = new HashSet<string>();
                    foreach (var tier in new[] { p.Core, p.First, p.Second, p.Avoid })
                    {
                        for (int k = tier.Count - 1; k >= 0; k--)
                        {
                            if (!seen.Add(tier[k])) tier.RemoveAt(k);
                        }
                    }
                    p.Name = UniqueName(p.Name, p.Id);
                    Presets.Add(p);
                }
            }
            catch (Exception ex)
            {
                LoadError = "presets.json 读取失败：" + ex.Message;
            }
        }

        private void AddResolvedChips(List<string> target, List<string> raw)
        {
            if (raw == null) return;
            for (int i = 0; i < raw.Count; i++)
            {
                string chip = ResolveChip(raw[i]);
                if (chip != null && !target.Contains(chip)) target.Add(chip);
            }
        }

        private string ResolveChip(string name)
        {
            if (_db == null || string.IsNullOrEmpty(name)) return null;
            try { return _db.ResolveChip(name); }
            catch { return null; }
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(_path)) return;
            try
            {
                System.IO.File.WriteAllText(_path, BuildStoreJson());
            }
            catch (Exception ex)
            {
                LoadError = "presets.json 保存失败：" + ex.Message;
            }
        }

        private string BuildStoreJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"version\": 1,\n  \"presets\": [");
            for (int i = 0; i < Presets.Count; i++)
            {
                var p = Presets[i];
                if (i > 0) sb.Append(',');
                sb.Append("\n    {\"id\": ").Append(JsonStr(p.Id))
                  .Append(", \"name\": ").Append(JsonStr(p.Name))
                  .Append(", \"hero\": ").Append(JsonStr(p.Hero))
                  .Append(", \"author\": ").Append(JsonStr(p.Author))
                  .Append(", \"note\": ").Append(JsonStr(p.Note))
                  .Append(",\n     \"core\": ").Append(JsonList(p.Core))
                  .Append(", \"first\": ").Append(JsonList(p.First))
                  .Append(", \"second\": ").Append(JsonList(p.Second))
                  .Append(", \"avoid\": ").Append(JsonList(p.Avoid))
                  .Append('}');
            }
            if (Presets.Count > 0) sb.Append('\n');
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private static string JsonList(List<string> items)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(JsonStr(items[i]));
            }
            sb.Append(']');
            return sb.ToString();
        }

        public static string JsonStr(string s)
        {
            var sb = new StringBuilder();
            sb.Append('"');
            if (s != null)
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else sb.Append(c);
                            break;
                    }
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ 引擎方案

        public static string BuildSchemeJson(ChipPreset p)
        {
            if (p == null) return null;
            var sb = new StringBuilder();
            sb.Append("{\"hero\":").Append(JsonStr(p.Hero ?? ""))
              .Append(",\"name\":").Append(JsonStr(p.Name ?? ""))
              .Append(",\"must\":").Append(JsonList(p.Core))
              .Append(",\"recommend\":").Append(JsonList(p.First))
              .Append(",\"optional\":").Append(JsonList(p.Second))
              .Append(",\"avoid\":").Append(JsonList(p.Avoid))
              .Append('}');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ 分享 / 导入

        private static string EscapeField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('【', '〖').Replace('】', '〗')
                .Replace('｜', '丨').Replace('|', '丨')
                .Replace('\r', ' ').Replace('\n', ' ');
        }

        private static string UnescapeField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('〖', '【').Replace('〗', '】').Replace('丨', '｜');
        }

        public string ExportText(ChipPreset p)
        {
            if (p == null) return "";
            var parts = new List<string>();
            parts.Add("【" + p.Name + "】筹码方案 v2");
            parts.Add(string.IsNullOrEmpty(p.Hero) ? "通用" : p.Hero);
            AppendTierPart(parts, "必选", p.Core);
            AppendTierPart(parts, "推荐", p.First);
            AppendTierPart(parts, "可选", p.Second);
            AppendTierPart(parts, "不选", p.Avoid);
            if (!string.IsNullOrEmpty(p.Note)) parts.Add("说明：" + EscapeField(p.Note));
            if (!string.IsNullOrEmpty(p.Author)) parts.Add("作者：" + EscapeField(p.Author));
            return string.Join("｜", parts.ToArray());
        }

        private static void AppendTierPart(List<string> parts, string label, List<string> chips)
        {
            if (chips == null || chips.Count == 0) return;
            parts.Add(label + "：" + string.Join("、", chips.ToArray()));
        }

        public PresetImportResult ImportText(string raw, bool overwriteExisting = false)
        {
            var result = new PresetImportResult();
            string text = (raw ?? "").Trim();
            if (text.Length == 0) { result.Error = "请先粘贴分享文本或方案 JSON"; return result; }
            if (text.StartsWith("{")) return ImportLegacyJson(text, overwriteExisting);

            int start = text.IndexOf('【');
            if (start < 0) { result.Error = "没找到【方案名】，请粘贴完整的分享文本"; return result; }
            int nameEnd = text.IndexOf('】', start + 1);
            if (nameEnd < 0) { result.Error = "分享文本缺少【】结尾"; return result; }
            string name = CleanField(text.Substring(start + 1, nameEnd - start - 1), NameMax);
            string rest = text.Substring(nameEnd + 1);
            // 去掉「筹码方案 v2/v3」头部，定位第一个分隔符
            int head = rest.IndexOf("筹码方案", StringComparison.Ordinal);
            if (head >= 0)
            {
                int sep = FindSep(rest, head);
                if (sep < 0) { result.Error = "分享文本缺少角色段"; return result; }
                rest = rest.Substring(sep + 1);
            }
            else
            {
                // 也接受直接「【名称】角色｜必选：...」的简化写法
                rest = rest.TrimStart(' ', '\t', '：', ':', '｜', '|');
            }
            int next = rest.IndexOf('【');
            if (next >= 0) rest = rest.Substring(0, next);
            rest = rest.Trim();

            var fields = SplitBySep(rest);
            if (fields.Count == 0) { result.Error = "分享文本内容为空"; return result; }

            if (string.IsNullOrEmpty(name)) name = "导入的方案";
            var p = new ChipPreset { Id = "p" + DateTime.UtcNow.Ticks.ToString(), Name = name };
            string heroRaw = fields[0].Trim();
            if (IsUniversalHero(heroRaw)) p.Hero = "";
            else
            {
                string resolved = ResolveHero(heroRaw);
                if (resolved != null) p.Hero = resolved;
                else
                {
                    p.Hero = CleanField(heroRaw, 24);
                    result.Warnings.Add("角色「" + p.Hero + "」未收录，方案只会在角色名匹配时生效");
                }
            }
            for (int i = 1; i < fields.Count; i++)
            {
                string field = fields[i].Trim();
                if (field.Length == 0) continue;
                int colon = FindColon(field);
                if (colon <= 0) { result.Warnings.Add("已忽略无法识别的段：" + field); continue; }
                string label = NormalizeLabel(field.Substring(0, colon));
                string value = field.Substring(colon + 1).Trim();
                string tier = TierFromWord(label);
                if (tier.Length > 0)
                {
                    var names = SplitList(value);
                    for (int k = 0; k < names.Count; k++)
                    {
                        string chip = ResolveChip(names[k]);
                        if (chip == null)
                        {
                            result.Warnings.Add("未识别筹码「" + names[k] + "」已跳过");
                            continue;
                        }
                        if (p.TierOf(chip) != tier)
                        {
                            p.SetTier(chip, tier);
                        }
                    }
                }
                else if (label == "说明") p.Note = CleanField(UnescapeField(value), NoteMax);
                else if (label == "作者") p.Author = CleanField(UnescapeField(value), AuthorMax);
                else if (label == "地图") { /* 本模组不认识地图归属，忽略 */ }
                else if (label == "目标流派") { /* v1 旧格式，忽略 */ }
                else result.Warnings.Add("已忽略未知段：" + label);
            }
            if (p.ChipCount == 0 && result.Warnings.Count == 0) result.Warnings.Add("方案里没有筹码，只设置了角色/信息");
            FinishImport(p, overwriteExisting, result);
            return result;
        }

        private void FinishImport(ChipPreset p, bool overwriteExisting, PresetImportResult result)
        {
            if (overwriteExisting)
            {
                var existing = FindByName(p.Name);
                if (existing != null)
                {
                    existing.Hero = p.Hero;
                    existing.Author = p.Author;
                    existing.Note = p.Note;
                    existing.Core = p.Core;
                    existing.First = p.First;
                    existing.Second = p.Second;
                    existing.Avoid = p.Avoid;
                    Save();
                    result.Preset = existing;
                    return;
                }
            }
            p.Name = UniqueName(p.Name);
            Presets.Add(p);
            Save();
            result.Preset = p;
        }

        private PresetImportResult ImportLegacyJson(string text, bool overwriteExisting)
        {
            var result = new PresetImportResult();
            try
            {
                var root = MiniJson.Parse(text) as Dictionary<string, object>;
                if (root == null) { result.Error = "方案 JSON 格式不正确"; return result; }
                string rawName = CleanField(root.Str("name", "导入的方案"), NameMax);
                if (string.IsNullOrEmpty(rawName)) rawName = "导入的方案";
                var p = new ChipPreset
                {
                    Id = "p" + DateTime.UtcNow.Ticks.ToString(),
                    Name = rawName,
                    Hero = CleanField(root.Str("hero", ""), 24),
                    Note = CleanField(root.Str("note", ""), NoteMax),
                    Author = CleanField(root.Str("author", ""), AuthorMax),
                };
                AddResolvedChips(p.Core, root.StrList("must"));
                AddResolvedChips(p.First, root.StrList("recommend"));
                AddResolvedChips(p.Second, root.StrList("optional"));
                AddResolvedChips(p.Avoid, root.StrList("avoid"));
                if (!string.IsNullOrEmpty(p.Hero))
                {
                    string resolved = ResolveHero(p.Hero);
                    if (resolved != null) p.Hero = resolved;
                    else result.Warnings.Add("角色「" + p.Hero + "」未收录，方案只会在角色名匹配时生效");
                }
                FinishImport(p, overwriteExisting, result);
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "方案 JSON 解析失败：" + ex.Message;
                return result;
            }
        }

        private string ResolveHero(string name)
        {
            if (_db == null || string.IsNullOrEmpty(name)) return null;
            try { return _db.ResolveHero(name); }
            catch { return null; }
        }

        private static bool IsUniversalHero(string s)
        {
            string t = (s ?? "").Trim();
            return t.Length == 0 || t == "通用" || t == "全部" || t == "所有角色" || t == "通用（所有角色）" || t == "通用(所有角色)" || t == "全角色";
        }

        private static int FindSep(string s, int from)
        {
            for (int i = from; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '｜' || c == '|') return i;
                if (c == '\n' || c == '\r') return -1;
            }
            return -1;
        }

        private static int FindColon(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '：' || c == ':') return i;
            }
            return -1;
        }

        private static string NormalizeLabel(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static List<string> SplitBySep(string s)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '｜' || c == '|' || c == '\n' || c == '\r')
                {
                    list.Add(sb.ToString());
                    sb.Length = 0;
                }
                else sb.Append(c);
            }
            list.Add(sb.ToString());
            return list;
        }

        private static List<string> SplitList(string s)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '、' || c == '，' || c == ',' || c == ';' || c == '；')
                {
                    string item = sb.ToString().Trim();
                    if (item.Length > 0) list.Add(item);
                    sb.Length = 0;
                }
                else sb.Append(c);
            }
            string last = sb.ToString().Trim();
            if (last.Length > 0) list.Add(last);
            return list;
        }
    }
}
