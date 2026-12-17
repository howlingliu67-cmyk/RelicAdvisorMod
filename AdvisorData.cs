using System;
using System.Collections.Generic;
using System.IO;

namespace RelicAdvisorMod
{
    internal sealed class ChipData
    {
        public string Name;
        public string Rarity;
        public int Base;
        public int? GrowthRound;
        public string School;
        public string Group;
        public string Effect;
        public bool Granted;
        public List<string> Tags = new List<string>();
        public Dictionary<string, int> ClassPoints = new Dictionary<string, int>();
        public HashSet<string> Fit = new HashSet<string>();
        public HashSet<string> FitMinor = new HashSet<string>();
        public List<string> Maps = new List<string>();
        public List<string> Pools = new List<string>();
    }

    internal sealed class RuleData
    {
        public List<string> Chips = new List<string>();
        public double Score;
        public string Reason = "";
        public string Short = "";
        public string Origin = "";
        public HashSet<string> Maps = new HashSet<string>();
        public HashSet<string> NeedsOwned = new HashSet<string>();
        public int? MaxRound;
        public int? MinRound;
        public string Difficulty;
        public string NeedsSource;
        public string WithoutSource;
        public HashSet<string> HeroGroups = new HashSet<string>();
        public bool OwnSchool;
        public Dictionary<string, string> Net = new Dictionary<string, string>();
    }

    internal sealed class ComboData
    {
        public string Name = "";
        public List<string> Owned = new List<string>();
        public HashSet<string> OwnedSet = new HashSet<string>();
        public List<string> Chips = new List<string>();
        public double Score;
        public string Reason = "";
        public HashSet<string> Heroes = new HashSet<string>();
        public HashSet<string> Traits = new HashSet<string>();
        public HashSet<string> Exclude = new HashSet<string>();
        public HashSet<string> ExcludeTraits = new HashSet<string>();

        public bool AppliesTo(string hero, HashSet<string> traits)
        {
            if (hero != null && Exclude.Contains(hero)) return false;
            if (Heroes.Count > 0 && (hero == null || !Heroes.Contains(hero))) return false;
            if (Traits.Count > 0 && !AdvisorDatabase.Intersects(Traits, traits)) return false;
            if (ExcludeTraits.Count > 0 && AdvisorDatabase.Intersects(ExcludeTraits, traits)) return false;
            return true;
        }
    }

    internal sealed class HeroData
    {
        public int Id;
        public string Name = "";
        public string Group = "";
        public string DisplayName = "";
        public Dictionary<string, int> Weights = new Dictionary<string, int>();
        public List<string> Aliases = new List<string>();
    }

    internal sealed class SynergyData
    {
        public List<string> Traits = new List<string>();
        public List<string> Schools = new List<string>();
        public string Why = "";
        public bool KeepAll;
        public List<string> KeepList = new List<string>();
        public double? KeepPenalty;
        public List<string> SchoolSkip = new List<string>();
        public List<RuleData> Rules = new List<RuleData>();
        public List<RuleData> BigdataRules = new List<RuleData>();
    }

    internal sealed class SeriesPairData
    {
        public string Low = "";
        public string High = "";
        public bool Strict;
        public string LowGain = "";
        public string HighGain = "";
        public string Tip = "";
    }

    internal sealed class SourceData
    {
        public HashSet<string> Chips = new HashSet<string>();
        public HashSet<string> Heroes = new HashSet<string>();
    }

    internal sealed class MapInfoData
    {
        public string Name = "";
        public double ChipTasks;
        public int? ProgressCap;
        public Dictionary<string, int> ProgressCaps = new Dictionary<string, int>();
        public int? ExtremeCap;
        public double? ExtremeTasks;
        public List<KeyValuePair<int, double>> TaskLevels; // null 表示地图资料没写任务等级
        public Dictionary<string, List<KeyValuePair<int, double>>> TaskLevelsByDifficulty =
            new Dictionary<string, List<KeyValuePair<int, double>>>();
        public bool Limited;
        public bool Ended;
        public string Until;
        public string Hant = "";
    }

    internal sealed class TeammateRuleData
    {
        public HashSet<string> Chips = new HashSet<string>();
        public string Who = "any";
        public double Per;
        public double? Cap;
        public string Reason = "";
        public HashSet<string> Traits = new HashSet<string>();
        public HashSet<string> Heroes = new HashSet<string>();
        public int MinCount = 1;
        public HashSet<string> SelfHeroes = new HashSet<string>();
        public HashSet<string> SelfTraits = new HashSet<string>();
        public string Short = "";
    }

    internal sealed class NeedGiveData
    {
        public HashSet<string> Chips = new HashSet<string>();
        public HashSet<string> SelfTraits = new HashSet<string>();
    }

    internal sealed class NeedData
    {
        public string Hero = "";
        public string What = "";
        public string Why = "";
        public List<NeedGiveData> Gives = new List<NeedGiveData>();
    }

    internal sealed class HealKnifeData
    {
        public HashSet<string> Traits = new HashSet<string>();
        public HashSet<string> Knives = new HashSet<string>();
        public HashSet<string> Combos = new HashSet<string>();
        public double PerLayer;
        public double AnticipationFactor = 1.0;
        public Dictionary<string, double> Layers = new Dictionary<string, double>();
        public HashSet<string> HealerTraits = new HashSet<string>();
        public HashSet<string> ExcludeTraits = new HashSet<string>();
    }

    internal sealed class SurvivalConfig
    {
        public string Trait = "";
        public double Factor;
        public HashSet<string> FighterTraits = new HashSet<string>();
        public HashSet<string> FighterChips = new HashSet<string>();
        public double FighterFactor;
        public HashSet<string> NightmareChips = new HashSet<string>();
        public double NightmareFactor;
        public double NightmareTraitFactor;
        public Dictionary<string, HashSet<string>> SkipMaps = new Dictionary<string, HashSet<string>>();
    }

    internal sealed class AdvisorDatabase
    {
        public string DataDate = "";
        public Dictionary<string, ChipData> Chips = new Dictionary<string, ChipData>();
        public Dictionary<string, string> ChipAliases = new Dictionary<string, string>();
        public Dictionary<string, HeroData> Heroes = new Dictionary<string, HeroData>();
        public Dictionary<string, string> HeroAliases = new Dictionary<string, string>();
        public Dictionary<string, SynergyData> HeroSynergy = new Dictionary<string, SynergyData>();
        public Dictionary<string, RuleData[]> GeneralRulesByChip = new Dictionary<string, RuleData[]>();
        public Dictionary<string, RuleData[]> BigdataByChip = new Dictionary<string, RuleData[]>();
        public List<ComboData> Combos = new List<ComboData>();
        public Dictionary<string, List<ComboData>> CombosByChip = new Dictionary<string, List<ComboData>>();
        public List<SeriesPairData> Series = new List<SeriesPairData>();
        public Dictionary<string, string> Traits = new Dictionary<string, string>();
        public Dictionary<string, string> TraitShorts = new Dictionary<string, string>();
        public Dictionary<string, SourceData> Sources = new Dictionary<string, SourceData>();
        public SurvivalConfig Survival = new SurvivalConfig();
        public Dictionary<string, double> SurvivalValues = new Dictionary<string, double>();
        public HealKnifeData HealKnife = new HealKnifeData();

        // rules.toml 的 [synergy] / [pool] / [softmax] / [extreme]
        public double SchoolScore;
        public double KeepSchoolsPenalty;
        public double LockSchoolScore;
        public double CoreScore = 110.0;
        public double CoreLead = 30.0;
        public double ExtraRuleFactor;
        public double SynergyCap;
        public int MaxSchools = 2;
        public double RecommendTotal = 35.0;
        public double SeriesNear = 3.0;
        public double SoftmaxTemperature = 18.0;
        public string ExtremeDifficulty = "极限";
        public Dictionary<string, double> ExtremeChips = new Dictionary<string, double>();
        public Dictionary<string, string> ExtremeReasons = new Dictionary<string, string>();

        // 循环往复估值 / 筹码池分布用到的规则参数
        public string EndlessChip = "循环往复";
        public Dictionary<string, int> EndlessDelay = new Dictionary<string, int>();
        public int EndlessDelayDefault = 3;
        public double EndlessStarRate = 0.25;
        public double EndlessWeight = 0.3;
        public List<int[]> RarityRows = new List<int[]>();
        public List<int[]> RarityNormal = new List<int[]>();
        public List<string> RarityFixed = new List<string>();
        public double KeywordBoost = 2.0;
        public string Leftmost = "class_tag";
        public string RerollLeftmost = "class_tag";
        public bool AccumulateClassPoints = true;
        public int EndRound = 11;
        public double TaskRate = 1.0;
        public double ShopValue = 1.0;
        public double DefaultTasks = 3.5;
        public int DefaultCap = 16;
        public double LateRate = 0.2;
        public double LateFrom = 0.5;
        public int RerollInitial = 2;
        public int RerollPerStar = 1;
        public int RerollEndlessCycle = 3;
        public double RerollCostGain = 13.0;
        // rules.toml [scheme]
        public double SchemeMust = 110.0;
        public double SchemeRecommend = 80.0;
        public double SchemeOptional = 40.0;
        public double SchemeSkip = -60.0;
        public double SchemeTarget = 25.0;
        public double SchemeLock = -60.0;
        public double SchemeUnmarkedLookahead = 10.0;
        public double SchemeSameTierNear = 3.0;
        public double SchemeIncomeDemote = 0.5;
        public double SchemeLostMinChance = 0.2;
        public int SchemeLostChanceMinStar = 2;
        public double LookaheadWeight = 0.5;
        public double LookaheadTierWeight = 1.0;
        public int LookaheadRoundAdvance = 3;
        public double[] LookaheadPicks = { 2.0, 2.0, 1.5, 1.0 };
        public double LookaheadHighValue = 51.0;
        public List<double> Reach = new List<double>();
        public double ReachTail = 0.4;
        // [income]
        public int RewardEvery = 3;
        public double AfterMaxStar = 0.5;
        public string EconomyTrait = "经济";
        public HashSet<string> ExemptTraits = new HashSet<string>();
        public double ExemptFactor = 0.5;
        public List<KeyValuePair<string, string>> ExemptOwned = new List<KeyValuePair<string, string>>();
        public Dictionary<string, int> Late = new Dictionary<string, int>();
        public double LateFactor = 0.5;
        public Dictionary<string, double> Starlight = new Dictionary<string, double>();
        public Dictionary<string, double> Coins = new Dictionary<string, double>();
        // [school_build]
        public HashSet<string> SchoolBuildSchools = new HashSet<string>();
        public double SchoolBuildFactor = 0.5;
        // [[teammates]] / [[need]]
        public List<TeammateRuleData> TeammateRules = new List<TeammateRuleData>();
        public List<NeedData> Needs = new List<NeedData>();
        public Dictionary<string, NeedData> NeedsByHero = new Dictionary<string, NeedData>();
        public Dictionary<string, MapInfoData> MapInfos = new Dictionary<string, MapInfoData>();
        public Dictionary<string, string> MapAliases = new Dictionary<string, string>();
        public List<string> MapOrder = new List<string>();

        private readonly Dictionary<string, Dictionary<string, RuleData[]>> _heroRules =
            new Dictionary<string, Dictionary<string, RuleData[]>>();
        private readonly Dictionary<string, Dictionary<string, RuleData[]>> _heroBigdata =
            new Dictionary<string, Dictionary<string, RuleData[]>>();

        public static bool Intersects(HashSet<string> a, HashSet<string> b)
        {
            if (a == null || b == null) return false;
            if (a.Count <= b.Count) { foreach (var x in a) if (b.Contains(x)) return true; }
            else { foreach (var x in b) if (a.Contains(x)) return true; }
            return false;
        }

        private static HashSet<string> ToSet(List<string> list)
        {
            var s = new HashSet<string>();
            if (list != null) for (int i = 0; i < list.Count; i++) s.Add(list[i]);
            return s;
        }

        private static RuleData ParseRule(Dictionary<string, object> d)
        {
            var r = new RuleData();
            r.Chips = d.StrList("chips");
            r.Score = d.Num("score");
            r.Reason = d.Str("reason");
            r.Short = d.Str("short");
            r.Origin = d.Str("origin");
            r.Maps = ToSet(d.StrList("maps"));
            r.NeedsOwned = ToSet(d.StrList("needsOwned"));
            r.MaxRound = d.NullableInt("maxRound");
            r.MinRound = d.NullableInt("minRound");
            r.Difficulty = d.Has("difficulty") ? d.Str("difficulty") : null;
            r.NeedsSource = d.Has("needsSource") ? d.Str("needsSource") : null;
            r.WithoutSource = d.Has("withoutSource") ? d.Str("withoutSource") : null;
            r.HeroGroups = ToSet(d.StrList("heroGroups"));
            r.OwnSchool = d.Bool("ownSchool");
            var net = d.Sub("net");
            foreach (var kv in net)
            {
                if (kv.Value is string) r.Net[kv.Key] = (string)kv.Value;
            }
            return r;
        }

        private static Dictionary<string, RuleData[]> IndexRules(List<RuleData> rules)
        {
            var tmp = new Dictionary<string, List<RuleData>>();
            for (int i = 0; i < rules.Count; i++)
            {
                var r = rules[i];
                for (int c = 0; c < r.Chips.Count; c++)
                {
                    List<RuleData> list;
                    if (!tmp.TryGetValue(r.Chips[c], out list))
                    {
                        list = new List<RuleData>();
                        tmp[r.Chips[c]] = list;
                    }
                    list.Add(r);
                }
            }
            var result = new Dictionary<string, RuleData[]>();
            foreach (var kv in tmp) result[kv.Key] = kv.Value.ToArray();
            return result;
        }

        public RuleData[] AutoRulesFor(string hero, string chip)
        {
            Dictionary<string, RuleData[]> idx = null;
            if (hero != null) _heroRules.TryGetValue(hero, out idx);
            if (idx == null) idx = GeneralRulesByChip;
            RuleData[] arr;
            return idx.TryGetValue(chip, out arr) ? arr : null;
        }

        public RuleData[] HeroBigdataFor(string hero, string chip)
        {
            if (hero == null) return null;
            Dictionary<string, RuleData[]> idx;
            if (!_heroBigdata.TryGetValue(hero, out idx)) return null;
            RuleData[] arr;
            return idx.TryGetValue(chip, out arr) ? arr : null;
        }

        public RuleData[] BigdataFor(string chip)
        {
            RuleData[] arr;
            return BigdataByChip.TryGetValue(chip, out arr) ? arr : null;
        }

        public List<ComboData> CombosFor(string chip)
        {
            List<ComboData> list;
            return CombosByChip.TryGetValue(chip, out list) ? list : null;
        }

        public string ResolveChip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string t = name.Trim();
            if (Chips.ContainsKey(t)) return t;
            string canonical;
            if (ChipAliases.TryGetValue(t, out canonical) && Chips.ContainsKey(canonical)) return canonical;
            return null;
        }

        public string ResolveHero(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string t = name.Trim();
            if (Heroes.ContainsKey(t)) return t;
            string canonical;
            if (HeroAliases.TryGetValue(t, out canonical) && Heroes.ContainsKey(canonical)) return canonical;
            return null;
        }

        public string ResolveMap(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string t = name.Trim();
            if (MapInfos.ContainsKey(t)) return t;
            if (MapAliases.TryGetValue(t, out var canonical) && MapInfos.ContainsKey(canonical)) return canonical;
            return t;
        }

        public SynergyData SynergyFor(string hero)
        {
            if (hero == null) return null;
            SynergyData s;
            return HeroSynergy.TryGetValue(hero, out s) ? s : null;
        }

        public static AdvisorDatabase Load(string path)
        {
            string text = File.ReadAllText(path);
            var root = JsonExt.AsDict(MiniJson.Parse(text));
            var db = new AdvisorDatabase();

            var meta = root.Sub("meta");
            db.DataDate = meta.Str("dataDate");

            var rules = root.Sub("rules");
            var syn = rules.Sub("synergy");
            db.SchoolScore = syn.Num("school", 15.0);
            db.KeepSchoolsPenalty = syn.Num("keepSchools", -40.0);
            db.LockSchoolScore = syn.Num("lockSchool", 0.0);
            db.CoreScore = syn.Num("core", 110.0);
            db.CoreLead = syn.Num("coreLead", 30.0);
            db.ExtraRuleFactor = syn.Num("extraRuleFactor", 0.3);
            db.SynergyCap = syn.Num("cap", 120.0);
            var advCfg = rules.Sub("advice");
            db.RecommendTotal = advCfg.Num("recommendTotal", 35.0);
            db.SeriesNear = advCfg.Num("seriesNear", 3.0);
            db.MaxSchools = rules.Sub("pool").Int("maxSchools", 2);
            db.SoftmaxTemperature = rules.Sub("softmax").Num("temperature", 18.0);
            var ext = rules.Sub("extreme");
            db.ExtremeDifficulty = ext.Str("difficulty", "极限");
            var extChips = ext.Sub("chips");
            foreach (var kv in extChips) if (kv.Value is double) db.ExtremeChips[kv.Key] = (double)kv.Value;
            var extReasons = ext.Sub("reasons");
            foreach (var kv in extReasons) if (kv.Value is string) db.ExtremeReasons[kv.Key] = (string)kv.Value;

            var ec = rules.Sub("endlessCycle");
            db.EndlessChip = ec.Str("chip", "循环往复");
            db.EndlessStarRate = ec.Num("starRate", 0.25);
            db.EndlessWeight = ec.Num("weight", 0.3);
            object ecDelay;
            if (ec.TryGetValue("delay", out ecDelay))
            {
                if (ecDelay is double) db.EndlessDelayDefault = (int)Math.Round((double)ecDelay);
                else
                {
                    var dd = ecDelay as Dictionary<string, object>;
                    if (dd != null)
                        foreach (var kv in dd)
                        {
                            if (kv.Value is double) db.EndlessDelay[kv.Key] = (int)Math.Round((double)kv.Value);
                            if ((int)Math.Round((double)kv.Value) > db.EndlessDelayDefault) db.EndlessDelayDefault = (int)Math.Round((double)kv.Value);
                        }
                }
            }
            db.RarityRows = ParseRows(rules.Sub("rarity").TryGetValue("rows", out var rr) ? rr : null);
            db.RarityNormal = ParseRows(rules.Sub("rarity").TryGetValue("normal", out var rn) ? rn : null);
            db.RarityFixed = rules.Sub("rarity").StrList("fixed");
            var pcfg = rules.Sub("pool");
            db.KeywordBoost = pcfg.Num("keywordBoost", 2.0);
            db.Leftmost = pcfg.Str("leftmost", "class_tag");
            db.RerollLeftmost = pcfg.Str("rerollLeftmost", "class_tag");
            db.AccumulateClassPoints = pcfg.Bool("accumulateClassPoints", true);
            var pk = rules.Sub("picks");
            db.EndRound = pk.Int("endRound", 11);
            db.TaskRate = pk.Num("taskRate", 1.0);
            db.ShopValue = pk.Num("shop", 1.0);
            db.DefaultTasks = pk.Num("defaultTasks", 3.5);
            db.DefaultCap = pk.Int("defaultCap", 16);
            db.LateRate = pk.Num("lateRate", 0.2);
            db.LateFrom = pk.Num("lateFrom", 0.5);
            var reachArr = pk.TryGetValue("reach", out var reachObj) ? reachObj as List<object> : null;
            if (reachArr != null)
                for (int i = 0; i < reachArr.Count; i++)
                    if (reachArr[i] is double) db.Reach.Add((double)reachArr[i]);
            db.ReachTail = pk.Num("reachTail", 0.4);
            var rerCfg = rules.Sub("reroll");
            db.RerollInitial = rerCfg.Int("initial", 2);
            db.RerollPerStar = rerCfg.Int("perStar", 1);
            db.RerollEndlessCycle = rerCfg.Int("endlessCycle", 3);
            db.RerollCostGain = rules.Sub("rerollCost").Num("gain", 13.0);
            var schemeCfg = rules.Sub("scheme");
            db.SchemeMust = schemeCfg.Num("must", 110.0);
            db.SchemeRecommend = schemeCfg.Num("recommend", 80.0);
            db.SchemeOptional = schemeCfg.Num("optional", 40.0);
            db.SchemeSkip = schemeCfg.Num("skip", -60.0);
            db.SchemeTarget = schemeCfg.Num("target", 25.0);
            db.SchemeLock = schemeCfg.Num("lock", -60.0);
            db.SchemeUnmarkedLookahead = schemeCfg.Num("unmarkedLookahead", 10.0);
            db.SchemeSameTierNear = schemeCfg.Num("sameTierNear", 3.0);
            db.SchemeIncomeDemote = schemeCfg.Num("incomeDemote", 0.5);
            db.SchemeLostMinChance = schemeCfg.Num("lostMinChance", 0.2);
            db.SchemeLostChanceMinStar = schemeCfg.Int("lostChanceMinStar", 2);
            var laCfg = rules.Sub("lookahead");
            db.LookaheadWeight = laCfg.Num("weight", 0.5);
            db.LookaheadTierWeight = laCfg.Num("tierWeight", 1.0);
            db.LookaheadRoundAdvance = laCfg.Int("roundAdvance", 3);
            db.LookaheadHighValue = laCfg.Num("highValue", 51.0);
            var laArr = laCfg.TryGetValue("picks", out var laObj) ? laObj as List<object> : null;
            if (laArr != null && laArr.Count > 0)
            {
                var arr = new double[laArr.Count];
                for (int i = 0; i < laArr.Count; i++) arr[i] = laArr[i] is double ? (double)laArr[i] : 0.0;
                db.LookaheadPicks = arr;
            }

            var inc = rules.Sub("income");
            db.RewardEvery = inc.Int("rewardEvery", 3);
            db.AfterMaxStar = inc.Num("afterMaxStar", 0.5);
            db.EconomyTrait = inc.Str("economyTrait", "经济");
            db.ExemptTraits = ToSet(inc.StrList("exemptTraits"));
            db.ExemptFactor = inc.Num("exemptFactor", 0.5);
            db.LateFactor = inc.Num("lateFactor", 0.5);
            var exOwned = inc.TryGetValue("exemptOwned", out var exo) ? exo as List<object> : null;
            if (exOwned != null)
                for (int i = 0; i < exOwned.Count; i++)
                {
                    var od = exOwned[i] as Dictionary<string, object>;
                    if (od == null) continue;
                    db.ExemptOwned.Add(new KeyValuePair<string, string>(od.Str("chip"), od.Str("why")));
                }
            foreach (var kv in inc.Sub("late")) if (kv.Value is double) db.Late[kv.Key] = (int)Math.Round((double)kv.Value);
            foreach (var kv in inc.Sub("starlight")) if (kv.Value is double) db.Starlight[kv.Key] = (double)kv.Value;
            foreach (var kv in inc.Sub("coins")) if (kv.Value is double) db.Coins[kv.Key] = (double)kv.Value;

            var sbCfg = rules.Sub("schoolBuild");
            db.SchoolBuildSchools = ToSet(sbCfg.StrList("schools"));
            db.SchoolBuildFactor = sbCfg.Num("factor", 0.5);

            var surv = rules.Sub("survival");
            db.Survival.Trait = surv.Str("trait");
            db.Survival.Factor = surv.Num("factor");
            db.Survival.FighterFactor = surv.Num("fighterFactor");
            db.Survival.NightmareFactor = surv.Num("nightmareFactor");
            db.Survival.NightmareTraitFactor = surv.Num("nightmareTraitFactor");
            db.Survival.FighterTraits = ToSet(surv.StrList("fighterTraits"));
            db.Survival.FighterChips = ToSet(surv.StrList("fighterChips"));
            db.Survival.NightmareChips = ToSet(surv.StrList("nightmareChips"));
            var skipMaps = surv.Sub("skipMaps");
            foreach (var kv in skipMaps)
            {
                var arr = kv.Value as List<object>;
                var set = new HashSet<string>();
                if (arr != null) for (int i = 0; i < arr.Count; i++) { var s = arr[i] as string; if (s != null) set.Add(s); }
                db.Survival.SkipMaps[kv.Key] = set;
            }
            var sv = surv.Sub("values");
            foreach (var kv in sv) if (kv.Value is double) db.SurvivalValues[kv.Key] = (double)kv.Value;

            var hk = rules.Sub("healKnife");
            db.HealKnife.Traits = ToSet(hk.StrList("traits"));
            db.HealKnife.Knives = ToSet(hk.StrList("knives"));
            db.HealKnife.Combos = ToSet(hk.StrList("combos"));
            db.HealKnife.PerLayer = hk.Num("perLayer");
            db.HealKnife.AnticipationFactor = hk.Num("anticipationFactor", 1.0);
            db.HealKnife.HealerTraits = ToSet(hk.StrList("healerTraits"));
            db.HealKnife.ExcludeTraits = ToSet(hk.StrList("excludeTraits"));
            var layers = hk.Sub("layers");
            foreach (var kv in layers) if (kv.Value is double) db.HealKnife.Layers[kv.Key] = (double)kv.Value;

            var sources = rules.Sub("sources");
            foreach (var kv in sources)
            {
                var sd = kv.Value as Dictionary<string, object>;
                if (sd == null) continue;
                var s = new SourceData();
                s.Chips = ToSet(sd.StrList("chips"));
                s.Heroes = ToSet(sd.StrList("heroes"));
                db.Sources[kv.Key] = s;
            }

            var chips = root.Sub("chips");
            foreach (var kv in chips)
            {
                var d = JsonExt.AsDict(kv.Value);
                var c = new ChipData();
                c.Name = kv.Key;
                c.Rarity = d.Str("rarity");
                c.Base = d.Int("base");
                c.GrowthRound = d.NullableInt("growthRound");
                c.School = d.Has("school") ? d.Str("school") : null;
                c.Group = d.Str("group");
                c.Effect = d.Str("effect");
                c.Granted = d.Bool("granted");
                c.Tags = d.StrList("tags");
                c.Fit = ToSet(d.StrList("fit"));
                c.FitMinor = ToSet(d.StrList("fitMinor"));
                c.Maps = d.StrList("maps");
                c.Pools = d.StrList("pools");
                var cp = d.Sub("classPoints");
                foreach (var p in cp) if (p.Value is double) c.ClassPoints[p.Key] = (int)Math.Round((double)p.Value);
                db.Chips[c.Name] = c;
            }
            var chipAliases = root.Sub("chipAliases");
            foreach (var kv in chipAliases) if (kv.Value is string) db.ChipAliases[kv.Key] = (string)kv.Value;

            var heroes = root.Sub("heroes");
            foreach (var kv in heroes)
            {
                var d = JsonExt.AsDict(kv.Value);
                var h = new HeroData();
                h.Name = kv.Key;
                h.Id = d.Int("id");
                h.Group = d.Str("group");
                h.DisplayName = d.Str("displayName", kv.Key);
                h.Aliases = d.StrList("aliases");
                var w = d.Sub("weights");
                foreach (var p in w) if (p.Value is double) h.Weights[p.Key] = (int)Math.Round((double)p.Value);
                db.Heroes[h.Name] = h;
            }
            var heroAliases = root.Sub("heroAliases");
            foreach (var kv in heroAliases) if (kv.Value is string) db.HeroAliases[kv.Key] = (string)kv.Value;

            var syns = root.Sub("heroSynergy");
            foreach (var kv in syns)
            {
                var d = JsonExt.AsDict(kv.Value);
                var s = new SynergyData();
                s.Traits = d.StrList("traits");
                s.Schools = d.StrList("schools");
                s.Why = d.Str("why");
                object keepObj;
                if (d.TryGetValue("keepSchools", out keepObj))
                {
                    if (keepObj is bool) s.KeepAll = (bool)keepObj;
                    else if (keepObj is List<object>)
                    {
                        var arr = (List<object>)keepObj;
                        for (int i = 0; i < arr.Count; i++) { var x = arr[i] as string; if (x != null) s.KeepList.Add(x); }
                    }
                }
                s.KeepPenalty = d.NullableNum("keepSchoolsPenalty");
                s.SchoolSkip = d.StrList("schoolSkip");
                var ruleList = d.TryGetValue("rules", out var ro) ? ro as List<object> : null;
                if (ruleList != null)
                    for (int i = 0; i < ruleList.Count; i++)
                    {
                        var rd = ruleList[i] as Dictionary<string, object>;
                        if (rd != null) s.Rules.Add(ParseRule(rd));
                    }
                var bl = d.TryGetValue("bigdataRules", out var bo) ? bo as List<object> : null;
                if (bl != null)
                    for (int i = 0; i < bl.Count; i++)
                    {
                        var rd = bl[i] as Dictionary<string, object>;
                        if (rd != null) s.BigdataRules.Add(ParseRule(rd));
                    }
                db.HeroSynergy[kv.Key] = s;
                db._heroRules[kv.Key] = IndexRules(s.Rules);
                db._heroBigdata[kv.Key] = IndexRules(s.BigdataRules);
            }

            var generalList = new List<RuleData>();
            var gl = root.TryGetValue("generalRules", out var go) ? go as List<object> : null;
            if (gl != null)
                for (int i = 0; i < gl.Count; i++)
                {
                    var rd = gl[i] as Dictionary<string, object>;
                    if (rd != null) generalList.Add(ParseRule(rd));
                }
            db.GeneralRulesByChip = IndexRules(generalList);

            var bigList = new List<RuleData>();
            var bl2 = root.TryGetValue("bigdataRules", out var bo2) ? bo2 as List<object> : null;
            if (bl2 != null)
                for (int i = 0; i < bl2.Count; i++)
                {
                    var rd = bl2[i] as Dictionary<string, object>;
                    if (rd != null) bigList.Add(ParseRule(rd));
                }
            db.BigdataByChip = IndexRules(bigList);

            var combos = root.TryGetValue("combos", out var co) ? co as List<object> : null;
            if (combos != null)
                for (int i = 0; i < combos.Count; i++)
                {
                    var d = combos[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    var c = new ComboData();
                    c.Name = d.Str("name");
                    c.Owned = d.StrList("owned");
                    c.OwnedSet = ToSet(c.Owned);
                    c.Chips = d.StrList("chips");
                    c.Score = d.Num("score");
                    c.Reason = d.Str("reason");
                    c.Heroes = ToSet(d.StrList("heroes"));
                    c.Traits = ToSet(d.StrList("traits"));
                    c.Exclude = ToSet(d.StrList("exclude"));
                    c.ExcludeTraits = ToSet(d.StrList("excludeTraits"));
                    db.Combos.Add(c);
                    for (int k = 0; k < c.Chips.Count; k++)
                    {
                        List<ComboData> list;
                        if (!db.CombosByChip.TryGetValue(c.Chips[k], out list))
                        {
                            list = new List<ComboData>();
                            db.CombosByChip[c.Chips[k]] = list;
                        }
                        list.Add(c);
                    }
                }

            var series = root.TryGetValue("series", out var so) ? so as List<object> : null;
            if (series != null)
                for (int i = 0; i < series.Count; i++)
                {
                    var d = series[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    var p = new SeriesPairData();
                    p.Low = d.Str("low");
                    p.High = d.Str("high");
                    p.Strict = d.Bool("strict");
                    p.LowGain = d.Str("lowGain");
                    p.HighGain = d.Str("highGain");
                    p.Tip = d.Str("tip");
                    db.Series.Add(p);
                }

            var traits = root.Sub("traits");
            foreach (var kv in traits) if (kv.Value is string) db.Traits[kv.Key] = (string)kv.Value;
            var tshort = root.Sub("traitShorts");
            foreach (var kv in tshort) if (kv.Value is string) db.TraitShorts[kv.Key] = (string)kv.Value;

            var tRules = root.TryGetValue("teammateRules", out var tro) ? tro as List<object> : null;
            if (tRules != null)
                for (int i = 0; i < tRules.Count; i++)
                {
                    var d = tRules[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    var t = new TeammateRuleData();
                    t.Chips = ToSet(d.StrList("chips"));
                    t.Who = d.Str("who", "any");
                    t.Per = d.Num("per");
                    t.Cap = d.NullableNum("max");
                    t.Reason = d.Str("reason");
                    t.Traits = ToSet(d.StrList("traits"));
                    t.Heroes = ToSet(d.StrList("heroes"));
                    t.MinCount = d.Int("minCount", 1);
                    t.SelfHeroes = ToSet(d.StrList("selfHeroes"));
                    t.SelfTraits = ToSet(d.StrList("selfTraits"));
                    t.Short = d.Str("short");
                    db.TeammateRules.Add(t);
                }

            var needsArr = root.TryGetValue("needs", out var nro) ? nro as List<object> : null;
            if (needsArr != null)
                for (int i = 0; i < needsArr.Count; i++)
                {
                    var d = needsArr[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    var n = new NeedData();
                    n.Hero = d.Str("hero");
                    n.What = d.Str("what");
                    n.Why = d.Str("why");
                    var gArr = d.TryGetValue("gives", out var givesObj) ? givesObj as List<object> : null;
                    if (gArr != null)
                        for (int k = 0; k < gArr.Count; k++)
                        {
                            var gd = gArr[k] as Dictionary<string, object>;
                            if (gd == null) continue;
                            var g = new NeedGiveData();
                            g.Chips = ToSet(gd.StrList("chips"));
                            g.SelfTraits = ToSet(gd.StrList("selfTraits"));
                            n.Gives.Add(g);
                        }
                    if (string.IsNullOrEmpty(n.Hero)) continue;
                    db.Needs.Add(n);
                    db.NeedsByHero[n.Hero] = n;
                }

            var mapInfo = root.Sub("mapInfo");
            foreach (var kv in mapInfo)
            {
                var d = JsonExt.AsDict(kv.Value);
                var mi = new MapInfoData();
                mi.Name = kv.Key;
                mi.Hant = d.Str("hant");
                mi.ChipTasks = d.Num("chipTasks");
                mi.ProgressCap = d.NullableInt("progressCap");
                foreach (var pc in d.Sub("progressCaps"))
                    if (pc.Value is double) mi.ProgressCaps[pc.Key] = (int)Math.Round((double)pc.Value);
                mi.ExtremeCap = d.NullableInt("extremeCap");
                mi.ExtremeTasks = d.NullableNum("extremeTasks");
                mi.Limited = d.Bool("limited");
                mi.Ended = d.Bool("ended");
                mi.Until = d.Has("until") ? d.Str("until") : null;
                if (d.Has("taskLevels"))
                {
                    var arr = d["taskLevels"] as List<object>;
                    if (arr != null)
                    {
                        mi.TaskLevels = ParseTaskLevels(arr);
                    }
                }
                foreach (var dl in d.Sub("taskLevelsByDifficulty"))
                {
                    var arr = dl.Value as List<object>;
                    if (arr == null) continue;
                    var lv = ParseTaskLevels(arr);
                    if (lv != null) mi.TaskLevelsByDifficulty[dl.Key] = lv;
                }
                db.MapInfos[kv.Key] = mi;
                db.MapOrder.Add(kv.Key);
            }
            var mapAliases = root.Sub("mapAliases");
            foreach (var kv in mapAliases) if (kv.Value is string) db.MapAliases[kv.Key] = (string)kv.Value;
            for (int i = 0; i < db.MapOrder.Count; i++)
            {
                string m = db.MapOrder[i];
                MapInfoData mi;
                if (db.MapInfos.TryGetValue(m, out mi) && !string.IsNullOrEmpty(mi.Hant) && mi.Hant != m && !db.MapAliases.ContainsKey(mi.Hant))
                    db.MapAliases[mi.Hant] = m;
            }

            return db;
        }

        private static List<KeyValuePair<int, double>> ParseTaskLevels(List<object> arr)
        {
            var list = new List<KeyValuePair<int, double>>();
            for (int i = 0; i < arr.Count; i++)
            {
                var td = arr[i] as Dictionary<string, object>;
                if (td == null) continue;
                list.Add(new KeyValuePair<int, double>(td.Int("level"), td.Num("share")));
            }
            return list;
        }

        private static List<int[]> ParseRows(object o)
        {
            var rows = new List<int[]>();
            var arr = o as List<object>;
            if (arr == null) return rows;
            for (int i = 0; i < arr.Count; i++)
            {
                var rowArr = arr[i] as List<object>;
                if (rowArr == null) continue;
                var row = new int[rowArr.Count];
                for (int k = 0; k < rowArr.Count; k++)
                    if (rowArr[k] is double) row[k] = (int)Math.Round((double)rowArr[k]);
                rows.Add(row);
            }
            return rows;
        }
    }
}
