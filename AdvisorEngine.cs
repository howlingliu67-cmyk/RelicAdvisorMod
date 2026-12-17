using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RelicAdvisorMod
{
    internal sealed class PartData
    {
        public string Label = "";
        public double Score;
        public string Reason = "";
        public string Short = "";
        public string Origin = "";
        public string Net = "";
    }

    internal sealed class OfferItem
    {
        public string Name = "";
        public string Rarity = ""; // 蓝 / 紫 / 金，未知为空
    }

    internal sealed class CandidateResult
    {
        public string Name = "";
        public string InputName = "";
        public double Total;
        public double Percent;
        public int ShownPercent;
        public bool Superseded;
        public string SupersededBy = "";
        public bool Unrecorded;
        public bool IsTop;
        public double Immediate;
        public double Lookahead;
        public string LookaheadReason = "";
        public string LookaheadShort = "";
        public List<PartData> Parts = new List<PartData>();
        public List<string> Tags = new List<string>();
        // 自定义筹码方案（schemeJson）：仅方案生效时填写
        public string SchemeTier = "";    // core / first / second / avoid（标了档位）；unmarked / strayed / locked
        public string TierLabel = "";     // 必选 1 / 推荐 2 / 可选 3 / 不选 1 / 未标记 / 其他流派
        public int TierRank;              // 标了档位时在那一档的顺位（从 1 起）
    }

    internal sealed class RerollInfo
    {
        public bool HasReroll;
        public double Value;
        public double Expected;
        public double Cost;
        public double PBetter;
        public double Percent;
        public int ShownPercent;
        public int Chain = 1;
        public int Kept;
        public int Spare;
        public int Need;
        public bool Known = true;
        public bool IsTop;                // 首推是否为刷新（AdvisorResult.Best == "刷新"）
        public string Reason = "";
        public List<string> Tags = new List<string>();
    }

    internal sealed class HeroRouteInfo
    {
        public bool Known;
        public string Group = "";
        public string Kind = ""; // 主C / 辅助 / 辅C
        public List<string> Schools = new List<string>();
        public List<string> CoreOutputChips = new List<string>();
    }

    internal sealed class AdvisorResult
    {
        public List<CandidateResult> Candidates = new List<CandidateResult>();
        // 默认推荐：参考引擎 Advice.top（刷新拿来比较的候选下标：未被上位替代的候选里总分最高的，
        // 含队友刚需提升；首推是刷新时仍是这张比较对象）。按方案计算时是卡片上排在最前的候选。
        public int TopIndex = -1;
        public string HeroName = "";
        public bool HeroKnown;
        public int Round;
        public string Note = "";
        // 首推：筹码名，或 "刷新"
        public string Best = "";
        public RerollInfo Reroll = new RerollInfo();
        public List<string> Notes = new List<string>();
        // 难度推导结果（ModEntry 展示用）
        public string DifficultyName = "";
        public string DifficultyLevel = "";
        public bool IsNormalDifficulty;
        // 自定义方案（schemeJson）状态
        public bool SchemeActive;
        public string SchemeName = "";
        public List<int> Order = new List<int>(); // 按方案档位排好的候选下标（仅方案生效时填写）
    }

    /// <summary>
    /// 筹码推荐引擎：基于拾星助手（astral-chip-compass）的数据与规则移植：
    /// 自动层（角色专属规则 / 特性 / 其他特性，含净效果 net）、大数据规则、组合、推荐流派（含 keep_schools）、
    /// 锁流派、难度（生存类）、概率型预判（开套预判、美工刀预判、治愈来源提前加分与折算）、队友调分与刚需排第二、
    /// 收入折算、前瞻（总分 = 当前分 + 前瞻分）、同系列严格上位替代与接近时的先后、循环往复估值、
    /// 并按 softmax 温度折算推荐度百分比。
    /// 未移植：刷新行估值（reroll，有刷新次数时推荐度不含「刷新」）、自定义筹码方案、玩家思路层（当前资料无 [[player]]）、
    /// 噩梦/极限等具体难度档位（仅支持普通难度开关）。
    /// </summary>
    internal sealed class AdvisorEngine
    {
        private const int ShortLimit = 18;
        private const int DescLimit = 15;
        private const string GeneralTrait = "通用";
        private const string BigdataLabel = "大数据";

        private readonly AdvisorDatabase _db;

        public AdvisorEngine(AdvisorDatabase db)
        {
            _db = db;
        }

        public AdvisorDatabase Database { get { return _db; } }

        private sealed class Ctx
        {
            public string HeroName;          // 资料库标准名；未收录为 null
            public string HeroGroup;         // 未收录为空
            public HeroData Hero;            // 未收录为 null
            public HashSet<string> Traits = new HashSet<string>();
            public SynergyData Syn;
            public List<string> PrefSchools = new List<string>();
            public HashSet<string> SchoolSkip = new HashSet<string>();
            public List<string> KeptSchools = new List<string>();
            public double KeepPenalty;
            public bool AttackRoute;         // 本局按主C流推荐（首筹码为输出核心且队里无主C倾向）
            public List<string> OwnedOrdered = new List<string>();
            public HashSet<string> OwnedSet = new HashSet<string>();
            public List<string> KnownOwnedOrdered = new List<string>(); // 局面里实际持有的筹码（不随假设拿到的筹码变）
            public int? Round;               // 计算分项用的轮次（假设局面可用推算的轮次）
            public int? StateRound;          // 局面本身的轮次（剩余三选一次数等按它算）
            public string MapName;           // 计算分项用的地图（假设局面可指定单张地图）
            public string StateMap;          // 局面本身的地图（待识别为 null）
            public HashSet<string> HeldSources = new HashSet<string>();
            public HashSet<string> Adopted = new HashSet<string>();
            public bool HealKnifeActive;
            public HealKnifeData HealKnife;
            public bool DifficultyLevelKnown = false;
            public bool IsNormalDifficulty = false;
            public string DifficultyName = null;     // 普通/困难/噩梦/疯狂/极限；未知为 null
            public string DifficultyLevel = null;    // normal / hard_only / nightmare_plus / hard_plus；未知为 null
            public List<Teammate> Teammates = new List<Teammate>();
            public Memo Memo;
            public SchemePlanData Plan;              // 自定义筹码方案（生效时非 null）
            public string RequestedSchemeName = "";  // 解析出的方案名（不一定生效）

            // 循环往复估值用到的局面信息
            public int Star;                  // 0~3 星
            public int Rerolls;               // 剩余刷新次数（<0 未知）
            public bool RerollsKnown;
            public string Source;             // levelup / shop / task；未知为 null
            public List<string> Maps = new List<string>(); // 计算筹码池用的地图（地图待识别时为候选地图）
            public List<string> OfferForLookahead = new List<string>(); // 本次三选一的候选筹码（前瞻说明判断是否本局放弃）
        }

        private sealed class Teammate
        {
            public string Hero; // 资料库标准名；待识别为 null
            public bool Bot;
        }

        private sealed class SchemePlanData
        {
            public string Name = "";
            public string Hero = "";
            public Dictionary<string, string> Marks = new Dictionary<string, string>();
            public Dictionary<string, int> Ranks = new Dictionary<string, int>();
            public List<KeyValuePair<string, string>> Tiers = new List<KeyValuePair<string, string>>();
            public List<string> Listed = new List<string>();
            public List<string> Locked = new List<string>();
            public List<string> Targets = new List<string>();
        }

        private sealed class PlaceInfo
        {
            public string Kind = "unmarked"; // marked / unmarked / strayed / locked
            public string Tier;              // marked: core/first/second/avoid
            public int Rank;                 // marked: 顺位（从 1 起）
            public string School;
        }

        private sealed class RerollEvalData
        {
            public double Expected;
            public double Cost;
            public double Value;
            public double PBetter;
            public double Percent;
            public int ShownPercent;
            public int Chain = 1;
            public int Kept;
            public int Spare;
            public int Need;
            public bool Known = true;
        }

        private sealed class RerollDistData
        {
            public Dictionary<string, double> Left;
            public Dictionary<string, double> General;
            public Dictionary<string, double> Value;
        }

        private sealed class Memo
        {
            public Dictionary<string, double> Score = new Dictionary<string, double>();
            public Dictionary<string, List<PartData>> Parts = new Dictionary<string, List<PartData>>();
            public Dictionary<string, FutureSetup> Setup = new Dictionary<string, FutureSetup>();
            public Dictionary<string, Dictionary<string, double>> Values = new Dictionary<string, Dictionary<string, double>>();
            public Dictionary<string, double> Future = new Dictionary<string, double>();
            public Dictionary<string, double?> Endless = new Dictionary<string, double?>();
            public Dictionary<string, double> Knife = new Dictionary<string, double>();
            public Dictionary<string, double> Heal = new Dictionary<string, double>();
            public Dictionary<string, double> Partner = new Dictionary<string, double>();
            public Dictionary<string, DistResult> Dists = new Dictionary<string, DistResult>();
            public Dictionary<string, LookaheadKeys> LookaheadKeys = new Dictionary<string, LookaheadKeys>();
            public Dictionary<string, double> Lookahead = new Dictionary<string, double>();
            public Dictionary<string, List<RerollDistData>> Reroll = new Dictionary<string, List<RerollDistData>>();
            public PicksInfo PicksCache;
        }

        private sealed class FutureSetup
        {
            public List<ChipData> Pool = new List<ChipData>();
            public List<DistEntry> Dists = new List<DistEntry>();
            public Dictionary<string, double> Value = new Dictionary<string, double>();
        }

        private sealed class DistEntry
        {
            public double Share;
            public Dictionary<string, double> Left;
            public Dictionary<string, double> General;
        }

        private sealed class LookaheadItem
        {
            public string Name;
            public double Q0;
            public double Q1;
        }

        private sealed class LookaheadKeys
        {
            public List<string> LockedAfter;
            public List<string> Locked;
            public List<string> Lost;
            public List<string> LostHere = new List<string>();
            public bool HasDiluted;
            public LookaheadItem Diluted;
            public string School;
            public string Classes;
            public LookaheadItem Drop;
            public bool Pool;
            public LookaheadItem Gain;
        }

        private sealed class PicksInfo
        {
            public double Total;
            public double Levelups;
            public double Extras;
            public bool Capped;
            public int Endless;
        }

        private sealed class DistResult
        {
            public List<ChipData> Pool;
            public Dictionary<string, double> Left;    // 最左格的分布；为 null 表示没有固定格
            public Dictionary<string, double> General; // 其余两格的分布
            public bool IsShared;
        }

        private sealed class SourceEntry
        {
            public double Share;
            public string Source; // levelup / shop / task
            public int Star;
            public int? Tier;
        }

        private static readonly string[] Classes = { "攻击", "卡牌", "辅助", "生存" };
        private static readonly string[] Rarities = { "蓝", "紫", "金" };

        public AdvisorResult Evaluate(string heroNameRaw, IList<string> ownedRaw, int round, int star, int rerolls, string source, IList<OfferItem> offer, string mapName, int maxTags, bool attackRoute = false,
            IList<string> teammates = null, IList<bool> teammatesAreBot = null, bool? isNormalDifficulty = null, string difficultyName = null, string schemeJson = null, string difficultyLevel = null)
        {
            var result = new AdvisorResult();
            result.Round = round;
            var offerCanon = new List<string>();
            if (offer != null)
            {
                for (int i = 0; i < offer.Count; i++)
                {
                    string raw = offer[i] != null ? offer[i].Name : "";
                    string cn = _db.ResolveChip(raw);
                    offerCanon.Add(cn ?? raw ?? "");
                }
            }
            var ctx = BuildContext(heroNameRaw, ownedRaw, round, star, rerolls, source, mapName, offerCanon, teammates, teammatesAreBot,
                isNormalDifficulty, difficultyName, schemeJson, difficultyLevel);
            ctx.AttackRoute = attackRoute;
            result.HeroKnown = ctx.HeroName != null;
            result.HeroName = ctx.HeroName ?? (heroNameRaw ?? "");
            result.DifficultyName = ctx.DifficultyName ?? "";
            result.DifficultyLevel = ctx.DifficultyLevel ?? "";
            result.IsNormalDifficulty = ctx.IsNormalDifficulty;
            result.SchemeActive = ctx.Plan != null;
            result.SchemeName = ctx.Plan != null ? ctx.Plan.Name : "";

            if (offer == null) return result;

            // 1. 各候选的分项、前瞻与总分
            var rareties = new Dictionary<string, double>(); // 稀有度 -> 未收录中性分缓存
            for (int i = 0; i < offer.Count; i++)
            {
                var item = offer[i] ?? new OfferItem();
                var cand = new CandidateResult();
                cand.InputName = item.Name ?? "";
                string canonical = _db.ResolveChip(item.Name);
                var chip = canonical != null ? _db.Chips[canonical] : null;
                if (chip != null)
                {
                    cand.Name = canonical;
                    var parts = PartsOf(ctx, canonical, ctx.KnownOwnedOrdered, ctx.StateRound, ctx.StateMap);
                    var lockPart = ctx.Plan == null ? LockSchoolPart(ctx, canonical, chip) : null;
                    if (lockPart != null) parts.Add(lockPart);
                    cand.Parts = parts;
                    double sum = 0;
                    for (int p = 0; p < parts.Count; p++) sum += parts[p].Score;
                    cand.Immediate = sum;
                    double la = LookaheadValue(ctx, canonical, ctx.KnownOwnedOrdered);
                    string laReason = LookaheadReason(ctx, canonical, ctx.KnownOwnedOrdered, lockPart != null);
                    bool skipLock = lockPart != null && !string.IsNullOrEmpty(laReason);
                    if (lockPart != null && string.IsNullOrEmpty(laReason))
                        laReason = LookaheadReason(ctx, canonical, ctx.KnownOwnedOrdered, false);
                    cand.Lookahead = la;
                    cand.LookaheadReason = laReason;
                    cand.LookaheadShort = LookaheadShort(ctx, canonical, ctx.KnownOwnedOrdered, skipLock);
                    cand.Total = sum + la;
                }
                else
                {
                    cand.Unrecorded = true;
                    cand.Name = cand.InputName;
                    string rarity = string.IsNullOrEmpty(item.Rarity) ? "" : item.Rarity.Trim();
                    double neutral;
                    if (!rareties.TryGetValue(rarity, out neutral))
                    {
                        neutral = NeutralScore(ctx, rarity);
                        rareties[rarity] = neutral;
                    }
                    cand.Immediate = neutral;
                    cand.Total = neutral;
                    cand.Parts.Add(new PartData
                    {
                        Label = "未收录",
                        Score = neutral,
                        Reason = "资料库未收录：按平均水平计算",
                        Short = "未收录：按平均水平",
                        Origin = "unrecorded",
                    });
                }
                result.Candidates.Add(cand);
            }

            // 方案位次（仅方案生效时）
            var places = new List<PlaceInfo>();
            for (int i = 0; i < result.Candidates.Count; i++)
            {
                PlaceInfo p = PlaceOf(ctx, result.Candidates[i]);
                places.Add(p);
                if (p != null)
                {
                    var cand = result.Candidates[i];
                    if (p.Kind == "marked")
                    {
                        cand.SchemeTier = p.Tier;
                        cand.TierRank = p.Rank;
                        cand.TierLabel = SchemeTierWord(p.Tier) + " " + p.Rank;
                    }
                    else if (p.Kind == "locked")
                    {
                        cand.SchemeTier = "locked";
                        cand.TierLabel = "其他流派";
                    }
                    else
                    {
                        cand.SchemeTier = p.Kind;
                        cand.TierLabel = "未标记";
                    }
                }
            }

            // 2. 同系列严格上位替代（按方案计算时，低一级的档位高于高一级时不算替代）
            var offerNames = new HashSet<string>();
            var nameToIdx = new Dictionary<string, int>();
            for (int i = 0; i < result.Candidates.Count; i++)
            {
                if (!result.Candidates[i].Unrecorded)
                {
                    offerNames.Add(result.Candidates[i].Name);
                    nameToIdx[result.Candidates[i].Name] = i;
                }
            }
            for (int i = 0; i < result.Candidates.Count; i++)
            {
                var cand = result.Candidates[i];
                if (cand.Unrecorded) continue;
                string bestHigh = null;
                int bestRank = -1;
                for (int s = 0; s < _db.Series.Count; s++)
                {
                    var pair = _db.Series[s];
                    if (!pair.Strict || pair.Low != cand.Name || pair.High == cand.Name) continue;
                    if (!offerNames.Contains(pair.High)) continue;
                    if (ctx.Plan != null)
                    {
                        int hiIdx = nameToIdx[pair.High];
                        if (PlaceClass(places[hiIdx]) > PlaceClass(places[i])) continue;
                    }
                    int rank = RarityRank(pair.High);
                    if (rank > bestRank)
                    {
                        bestRank = rank;
                        bestHigh = pair.High;
                    }
                }
                if (bestHigh != null)
                {
                    cand.Superseded = true;
                    cand.SupersededBy = bestHigh;
                    cand.Percent = 0;
                }
            }

            // 3. 未被替代的候选
            var active = new List<int>();
            for (int i = 0; i < result.Candidates.Count; i++)
                if (!result.Candidates[i].Superseded) active.Add(i);
            if (active.Count == 0)
                for (int i = 0; i < result.Candidates.Count; i++) active.Add(i);

            if (ctx.Plan != null)
            {
                EvaluateScheme(ctx, result, active, places);
            }
            else if (active.Count > 0)
            {
                var activeObjs = new List<CandidateResult>();
                for (int k = 0; k < active.Count; k++) activeObjs.Add(result.Candidates[active[k]]);

                // 比较对象：未被替代的候选里总分最高的（平局取靠前的）
                int bestIdx = active[0];
                double bestVal = TieKey(result.Candidates[bestIdx].Total);
                for (int k = 1; k < active.Count; k++)
                {
                    double v = TieKey(result.Candidates[active[k]].Total);
                    if (v > bestVal) { bestVal = v; bestIdx = active[k]; }
                }
                var bestEval = result.Candidates[bestIdx];

                // 4. 刷新估值（在没有候选筹码之前先算，队友刚需要把刷新算进选项）
                RerollEvalData re = null;
                if (ctx.Rerolls > 0) re = EvalReroll(ctx, offerCanon, bestEval.Total);

                // 5. 队友刚需排第二（[[need]]）
                CandidateResult lifted = null;
                var needs = MateNeeds(ctx);
                if (needs.Count > 0)
                    lifted = NeedSecond(ctx, activeObjs, needs, re != null ? (double?)re.Value : null);

                int top = bestIdx;
                if (re != null && lifted != null && TieKey(lifted.Total) > TieKey(bestEval.Total))
                {
                    top = result.Candidates.IndexOf(lifted);
                    re.PBetter = RerollPBetter(ctx, offerCanon, lifted.Total);
                }

                // 6. 推荐度：active 候选与刷新一起参与 softmax
                for (int i = 0; i < result.Candidates.Count; i++) result.Candidates[i].Percent = 0;
                int n = active.Count + (re != null ? 1 : 0);
                var vals = new double[n];
                for (int k = 0; k < active.Count; k++) vals[k] = result.Candidates[active[k]].Total;
                if (re != null) vals[n - 1] = re.Value;
                var percents = Softmax(vals, _db.SoftmaxTemperature);
                for (int k = 0; k < active.Count; k++)
                    result.Candidates[active[k]].Percent = percents != null ? percents[k] : 0;
                if (re != null) re.Percent = percents != null ? percents[n - 1] : 0;

                // 7. 同系列接近时对调推荐度（刷新也参与排序；比较对象随之改变时重算 p_better）
                int bestEvalIdx = bestIdx;
                SeriesNear(ctx, result.Candidates, active, re, lifted, offerCanon, ref bestEvalIdx, ref top);

                bool rerollBest = re != null && TieKey(re.Value) > TieKey(result.Candidates[bestEvalIdx].Total);
                result.Best = rerollBest ? "刷新" : result.Candidates[bestEvalIdx].Name;
                result.TopIndex = top;
                if (!rerollBest) result.Candidates[bestEvalIdx].IsTop = true;

                ApplyShownPercents(result.Candidates, active, re);
                if (re != null)
                {
                    FillRerollInfo(ctx, result, re, top, rerollBest);
                }

                if (rerollBest)
                {
                    bool allLow = true;
                    for (int k = 0; k < active.Count; k++)
                        if (result.Candidates[active[k]].Total >= _db.RecommendTotal) { allLow = false; break; }
                    if (allLow) result.Notes.Add("三个候选筹码的适配度均偏低");
                }
                if (ctx.IsNormalDifficulty) result.Notes.Add("筹码概率按普通难度计算");
            }
            else
            {
                if (ctx.IsNormalDifficulty) result.Notes.Add("筹码概率按普通难度计算");
            }

            // 8. 理由标签
            for (int i = 0; i < result.Candidates.Count; i++)
                result.Candidates[i].Tags = BuildTags(result.Candidates[i], maxTags);

            if (!result.HeroKnown)
                result.Note = "未识别角色：按通用规则计算";
            return result;
        }

        private static double TieKey(double v)
        {
            return Math.Round(v, 9, MidpointRounding.ToEven);
        }

        private int RarityRank(string chipName)
        {
            ChipData c;
            if (!_db.Chips.TryGetValue(chipName, out c)) return 0;
            if (c.Rarity == "金") return 3;
            if (c.Rarity == "紫") return 2;
            if (c.Rarity == "蓝") return 1;
            return 0;
        }

        private static void ApplyShownPercents(List<CandidateResult> cands, List<int> active, RerollEvalData reroll)
        {
            int n = active.Count + (reroll != null ? 1 : 0);
            if (n <= 0) return;
            const long unit = 10000000L; // 1% = 1e9 的千万分之一
            var units = new long[n];
            var shown = new int[n];
            long unitSum = 0;
            for (int k = 0; k < n; k++)
            {
                double p = k < active.Count ? cands[active[k]].Percent : reroll.Percent;
                if (p < 0) p = 0;
                long u = (long)Math.Round(TieKey(p) * 1e9, MidpointRounding.ToEven);
                units[k] = u;
                shown[k] = (int)(u / unit);
                unitSum += u;
            }
            int target = (int)Math.Round(unitSum / (double)unit, MidpointRounding.ToEven);
            int sumShown = 0;
            for (int k = 0; k < n; k++) sumShown += shown[k];
            int missing = target - sumShown;
            if (missing < 0) missing = 0;
            if (missing > n) missing = n;

            // 按显示顺序（推荐度从高到低，平局按候选顺序，刷新在后）
            var order = new List<int>();
            for (int k = 0; k < n; k++) order.Add(k);
            StableSort(order, delegate (int a, int b) { return units[a] > units[b]; });
            var rank = new int[n];
            for (int r = 0; r < order.Count; r++) rank[order[r]] = r;

            var byRemainder = new List<int>();
            for (int k = 0; k < n; k++) byRemainder.Add(k);
            var finalUnits = units;
            var finalRank = rank;
            StableSort(byRemainder, delegate (int a, int b)
            {
                long ra = finalUnits[a] % unit;
                long rb = finalUnits[b] % unit;
                if (ra != rb) return ra > rb;
                return finalRank[a] < finalRank[b];
            });
            for (int k = 0; k < missing && k < byRemainder.Count; k++)
                shown[byRemainder[k]]++;

            for (int k = 0; k < active.Count; k++)
                cands[active[k]].ShownPercent = shown[k];
            if (reroll != null) reroll.ShownPercent = shown[active.Count];
        }

        private delegate bool Before(int a, int b);

        private static void StableSort(List<int> list, Before before)
        {
            // 插入排序，天然稳定（n 很小）
            for (int i = 1; i < list.Count; i++)
            {
                int cur = list[i];
                int j = i - 1;
                while (j >= 0 && before(cur, list[j]))
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = cur;
            }
        }

        public static string PercentText(int shown, bool alone)
        {
            if (alone) return shown + "%";
            if (shown <= 0) return "<1%";
            if (shown >= 100) return ">99%";
            return shown + "%";
        }

        private static readonly string[] SchoolOrder = { "星光", "治愈", "标记", "充能" };

        /// <summary>把难度名（简体/繁体）规范成资料库用的简体难度名；不认识时返回 null。</summary>
        public static string NormalizeDifficultyName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string t = raw.Trim();
            switch (t)
            {
                case "普通": return "普通";
                case "困难":
                case "困難": return "困难";
                case "噩梦":
                case "噩夢": return "噩梦";
                case "疯狂":
                case "瘋狂": return "疯狂";
                case "极限":
                case "極限": return "极限";
            }
            return null;
        }

        /// <summary>难度名 → 难度档位（data.LEVEL_*）：普通 normal、困难 hard_only、噩梦/疯狂/极限 nightmare_plus。</summary>
        public static string DeriveDifficultyLevel(string normalizedName)
        {
            if (normalizedName == "普通") return "normal";
            if (normalizedName == "困难") return "hard_only";
            if (normalizedName == "噩梦" || normalizedName == "疯狂" || normalizedName == "极限") return "nightmare_plus";
            return null;
        }

        private static string NormalizeDifficultyLevel(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string t = raw.Trim().ToLowerInvariant();
            if (t == "normal" || t == "hard_only" || t == "nightmare_plus" || t == "hard_plus") return t;
            return null;
        }

        public string ResolveMapName(string raw)
        {
            return _db.ResolveMap(raw);
        }

        private Ctx BuildContext(string heroNameRaw, IList<string> ownedRaw, int round, int star, int rerolls, string source, string mapName, IList<string> offerNames,
            IList<string> teammates, IList<bool> teammatesAreBot, bool? isNormalDifficulty, string difficultyName, string schemeJson, string difficultyLevel)
        {
            var ctx = new Ctx();
            ctx.Memo = new Memo();
            ctx.Round = round > 0 ? (int?)round : null;
            ctx.StateRound = ctx.Round;
            ctx.MapName = _db.ResolveMap(mapName);
            ctx.StateMap = ctx.MapName;
            // 难度：传了 difficultyName 以它为准；否则可用 difficultyLevel 档位；否则 isNormalDifficulty==true 按普通；
            // 都没传时按「困难及以上、难度待识别」计算（与原行为一致）
            string dn = NormalizeDifficultyName(difficultyName);
            if (dn != null)
            {
                ctx.DifficultyName = dn;
                ctx.IsNormalDifficulty = dn == "普通";
                ctx.DifficultyLevel = DeriveDifficultyLevel(dn);
                ctx.DifficultyLevelKnown = true;
            }
            else
            {
                string dl = NormalizeDifficultyLevel(difficultyLevel);
                if (dl != null)
                {
                    ctx.DifficultyLevel = dl;
                    ctx.IsNormalDifficulty = dl == "normal";
                    ctx.DifficultyName = null;
                    ctx.DifficultyLevelKnown = true;
                }
                else if (isNormalDifficulty == true)
                {
                    ctx.DifficultyLevel = "normal";
                    ctx.IsNormalDifficulty = true;
                    ctx.DifficultyName = null;
                    ctx.DifficultyLevelKnown = true;
                }
                else
                {
                    ctx.DifficultyLevel = null;
                    ctx.IsNormalDifficulty = false;
                    ctx.DifficultyName = null;
                    ctx.DifficultyLevelKnown = false;
                }
            }
            ctx.Star = Math.Max(0, Math.Min(3, star));
            ctx.Rerolls = rerolls < 0 ? 0 : rerolls;
            ctx.RerollsKnown = rerolls >= 0;
            ctx.Source = string.IsNullOrEmpty(source) ? null : source;
            ctx.HeroName = _db.ResolveHero(heroNameRaw);
            HeroData hero = null;
            if (ctx.HeroName != null)
            {
                _db.Heroes.TryGetValue(ctx.HeroName, out hero);
                ctx.HeroGroup = hero != null ? hero.Group : "";
            }
            ctx.Hero = hero;
            ctx.Syn = _db.SynergyFor(ctx.HeroName);
            if (ctx.Syn != null)
            {
                for (int i = 0; i < ctx.Syn.Traits.Count; i++) ctx.Traits.Add(ctx.Syn.Traits[i]);
                for (int i = 0; i < ctx.Syn.Schools.Count; i++) ctx.PrefSchools.Add(ctx.Syn.Schools[i]);
                for (int i = 0; i < ctx.Syn.SchoolSkip.Count; i++) ctx.SchoolSkip.Add(ctx.Syn.SchoolSkip[i]);
                if (ctx.Syn.KeepAll)
                {
                    for (int i = 0; i < ctx.PrefSchools.Count; i++) ctx.KeptSchools.Add(ctx.PrefSchools[i]);
                }
                else if (ctx.Syn.KeepList.Count > 0)
                {
                    for (int i = 0; i < ctx.PrefSchools.Count; i++)
                        if (ctx.Syn.KeepList.Contains(ctx.PrefSchools[i])) ctx.KeptSchools.Add(ctx.PrefSchools[i]);
                }
                ctx.KeepPenalty = ctx.Syn.KeepPenalty.HasValue ? ctx.Syn.KeepPenalty.Value : _db.KeepSchoolsPenalty;
            }
            else
            {
                ctx.KeepPenalty = _db.KeepSchoolsPenalty;
            }

            if (ownedRaw != null)
            {
                var seen = new HashSet<string>();
                for (int i = 0; i < ownedRaw.Count; i++)
                {
                    string canonical = _db.ResolveChip(ownedRaw[i]);
                    if (canonical == null) continue;
                    if (seen.Add(canonical))
                    {
                        ctx.OwnedOrdered.Add(canonical);
                        ctx.OwnedSet.Add(canonical);
                    }
                }
            }
            ctx.KnownOwnedOrdered = new List<string>(ctx.OwnedOrdered);

            if (teammates != null)
            {
                for (int i = 0; i < teammates.Count; i++)
                {
                    var t = new Teammate();
                    t.Hero = _db.ResolveHero(teammates[i]);
                    t.Bot = teammatesAreBot != null && i < teammatesAreBot.Count && teammatesAreBot[i];
                    ctx.Teammates.Add(t);
                }
            }

            FillHeldSources(ctx, ctx.OwnedSet, ctx.HeldSources);
            ctx.Adopted = ComputeAdoptedSchools(ctx);

            ctx.HealKnife = _db.HealKnife;
            ctx.HealKnifeActive = ctx.HealKnife != null && AdvisorDatabase.Intersects(ctx.HealKnife.Traits, ctx.Traits);
            if (!string.IsNullOrEmpty(schemeJson))
            {
                var plan = ParseScheme(schemeJson);
                if (plan != null)
                {
                    ctx.RequestedSchemeName = plan.Name;
                    bool match;
                    if (string.IsNullOrEmpty(plan.Hero)) match = true;
                    else
                    {
                        string schemeHero = _db.ResolveHero(plan.Hero);
                        match = schemeHero != null && ctx.HeroName != null && schemeHero == ctx.HeroName;
                    }
                    if (match) ctx.Plan = plan;
                }
            }
            ctx.Maps = ComputeMaps(ctx, offerNames, ctx.OwnedOrdered);
            if (offerNames != null) ctx.OfferForLookahead = new List<string>(offerNames);
            return ctx;
        }

        private SchemePlanData ParseScheme(string json)
        {
            Dictionary<string, object> root;
            try
            {
                root = MiniJson.Parse(json) as Dictionary<string, object>;
            }
            catch
            {
                return null;
            }
            if (root == null) return null;
            var plan = new SchemePlanData();
            plan.Hero = root.Str("hero").Trim();
            plan.Name = root.Str("name").Trim();
            if (string.IsNullOrEmpty(plan.Name)) plan.Name = "我的方案";
            var count = new Dictionary<string, int>();
            AddSchemeTier(plan, count, "core", root.StrList("must"));
            AddSchemeTier(plan, count, "first", root.StrList("recommend"));
            AddSchemeTier(plan, count, "second", root.StrList("optional"));
            AddSchemeTier(plan, count, "avoid", root.StrList("avoid"));
            // 列进方案 / 被锁成不选 / 目标流派：由档位推出来（按 SCHOOLS 顺序）
            for (int s = 0; s < SchoolOrder.Length; s++)
            {
                string sc = SchoolOrder[s];
                bool listed = false, target = false;
                for (int i = 0; i < plan.Tiers.Count; i++)
                {
                    string chip = plan.Tiers[i].Key, tier = plan.Tiers[i].Value;
                    ChipData c;
                    if (!_db.Chips.TryGetValue(chip, out c) || c.School != sc) continue;
                    if (tier == "core" || tier == "first" || tier == "second") listed = true;
                    if (tier == "core" || tier == "first") target = true;
                }
                if (listed) plan.Listed.Add(sc);
                if (target) plan.Targets.Add(sc);
            }
            if (plan.Listed.Count >= _db.MaxSchools)
            {
                for (int s = 0; s < SchoolOrder.Length; s++)
                    if (!plan.Listed.Contains(SchoolOrder[s])) plan.Locked.Add(SchoolOrder[s]);
            }
            return plan;
        }

        private void AddSchemeTier(SchemePlanData plan, Dictionary<string, int> count, string tier, List<string> rawNames)
        {
            if (rawNames == null) return;
            for (int i = 0; i < rawNames.Count; i++)
            {
                string chip = _db.ResolveChip(rawNames[i]);
                if (chip == null || plan.Marks.ContainsKey(chip)) continue;
                plan.Marks[chip] = tier;
                plan.Tiers.Add(new KeyValuePair<string, string>(chip, tier));
                int n;
                count.TryGetValue(tier, out n);
                n++;
                count[tier] = n;
                plan.Ranks[chip] = n;
            }
        }

        private static string SchemeTierWord(string tier)
        {
            if (tier == "core") return "必选";
            if (tier == "first") return "推荐";
            if (tier == "second") return "可选";
            if (tier == "avoid") return "不选";
            return "";
        }

        private static string SchoolOfChip(ChipData chip)
        {
            if (chip == null || string.IsNullOrEmpty(chip.School)) return null;
            for (int i = 0; i < SchoolOrder.Length; i++) if (SchoolOrder[i] == chip.School) return chip.School;
            return null;
        }

        private PlaceInfo PlaceOf(Ctx ctx, CandidateResult cand)
        {
            if (ctx.Plan == null) return null;
            var p = new PlaceInfo();
            if (cand.Unrecorded) return p;
            ChipData chip;
            if (!_db.Chips.TryGetValue(cand.Name, out chip)) return p;
            string tier;
            if (ctx.Plan.Marks.TryGetValue(cand.Name, out tier))
            {
                p.Kind = "marked";
                p.Tier = tier;
                int rank;
                ctx.Plan.Ranks.TryGetValue(cand.Name, out rank);
                p.Rank = rank;
                return p;
            }
            string school = SchoolOfChip(chip);
            if (school != null && ctx.Plan.Locked.Contains(school))
            {
                var entered = OwnedSchools(ctx, ctx.KnownOwnedOrdered);
                p.Kind = entered.Contains(school) ? "strayed" : "locked";
                p.School = school;
                return p;
            }
            return p;
        }

        private static int PlaceClass(PlaceInfo p)
        {
            if (p == null) return 3;
            if (p.Kind == "marked")
            {
                if (p.Tier == "core") return 0;
                if (p.Tier == "first") return 1;
                if (p.Tier == "second") return 2;
                if (p.Tier == "avoid") return 4;
                return 3;
            }
            if (p.Kind == "locked") return 5;
            return 3; // unmarked / strayed
        }

        private static int PlaceLevel(PlaceInfo p)
        {
            if (p == null) return 1;
            if (p.Kind == "marked")
            {
                if (p.Tier == "core") return 4;
                if (p.Tier == "first") return 3;
                if (p.Tier == "second") return 2;
                return 0; // avoid
            }
            if (p.Kind == "locked") return 0;
            return 1;
        }

        private void FillHeldSources(Ctx ctx, HashSet<string> ownedSet, HashSet<string> target)
        {
            target.Clear();
            foreach (var kv in _db.Sources)
            {
                bool innate = ctx.HeroName != null && kv.Value.Heroes.Contains(ctx.HeroName);
                if (!innate)
                {
                    for (int i = 0; i < ctx.Teammates.Count; i++)
                    {
                        var t = ctx.Teammates[i];
                        if (t.Hero != null && kv.Value.Heroes.Contains(t.Hero)) { innate = true; break; }
                    }
                }
                if (innate || AdvisorDatabase.Intersects(kv.Value.Chips, ownedSet)) target.Add(kv.Key);
            }
        }

        private List<string> ActiveMaps()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            var list = new List<string>();
            for (int i = 0; i < _db.MapOrder.Count; i++)
            {
                string name = _db.MapOrder[i];
                MapInfoData mi;
                if (!_db.MapInfos.TryGetValue(name, out mi)) continue;
                if (mi.Ended) continue;
                if (mi.Limited && !string.IsNullOrEmpty(mi.Until) && string.CompareOrdinal(today, mi.Until) > 0) continue;
                list.Add(name);
            }
            return list;
        }

        private List<string> ComputeMaps(Ctx ctx, IList<string> offerNames, List<string> ownedNames)
        {
            if (!string.IsNullOrEmpty(ctx.MapName))
            {
                var one = new List<string>();
                one.Add(ctx.MapName);
                return one;
            }
            var cands = ActiveMaps();
            if (cands.Count == 0) cands = new List<string>(_db.MapOrder);
            bool fixedMap = false;
            var all = new List<string>(offerNames != null ? offerNames : new List<string>());
            if (ownedNames != null) all.AddRange(ownedNames);
            for (int i = 0; i < all.Count; i++)
            {
                string canonical = _db.ResolveChip(all[i]);
                if (canonical == null) continue;
                ChipData chip = _db.Chips[canonical];
                if (chip.Maps.Count == 0) continue;
                var narrowed = new List<string>();
                for (int k = 0; k < cands.Count; k++) if (chip.Maps.Contains(cands[k])) narrowed.Add(cands[k]);
                if (narrowed.Count == 0 && !fixedMap)
                {
                    for (int k = 0; k < _db.MapOrder.Count; k++)
                        if (chip.Maps.Contains(_db.MapOrder[k])) narrowed.Add(_db.MapOrder[k]);
                }
                if (narrowed.Count > 0)
                {
                    cands = narrowed;
                    fixedMap = true;
                }
            }
            if (cands.Count == 0) cands.Add(null);
            return cands;
        }

        private List<string> OwnedSchools(Ctx ctx, IEnumerable<string> names)
        {
            var seen = new List<string>();
            foreach (var n in names)
            {
                ChipData c;
                if (!_db.Chips.TryGetValue(n, out c) || string.IsNullOrEmpty(c.School)) continue;
                if (!seen.Contains(c.School)) seen.Add(c.School);
                if (seen.Count >= _db.MaxSchools) break;
            }
            return seen;
        }

        private HashSet<string> ComputeAdoptedSchools(Ctx ctx)
        {
            var adopted = new HashSet<string>();
            if (ctx.KeptSchools.Count == 0) return adopted;
            var before = OwnedSchools(ctx, ctx.OwnedOrdered);
            var others = new List<string>();
            for (int i = 0; i < before.Count; i++)
                if (!ctx.PrefSchools.Contains(before[i])) others.Add(before[i]);
            if (others.Count == 0) return adopted;
            var missing = new List<string>();
            for (int i = 0; i < ctx.KeptSchools.Count; i++)
                if (!before.Contains(ctx.KeptSchools[i])) missing.Add(ctx.KeptSchools[i]);
            int left = _db.MaxSchools - before.Count;
            if (left >= missing.Count) return adopted;
            if (left <= 0 && missing.Count == ctx.KeptSchools.Count) return adopted;
            for (int i = 0; i < others.Count; i++) adopted.Add(others[i]);
            return adopted;
        }

        private List<PartData> ComputeParts(Ctx ctx, string chipName, ChipData chip)
        {
            var parts = new List<PartData>();

            // 自动层 + 大数据（循环往复走专属估值）；按方案计算时，标了档位的筹码只记方案档位那一项
            List<PartData> heal = null;
            string schemeTier = null;
            if (ctx.Plan != null) ctx.Plan.Marks.TryGetValue(chipName, out schemeTier);
            if (schemeTier != null)
            {
                double tierScore;
                if (schemeTier == "core") tierScore = _db.SchemeMust;
                else if (schemeTier == "first") tierScore = _db.SchemeRecommend;
                else if (schemeTier == "second") tierScore = _db.SchemeOptional;
                else tierScore = _db.SchemeSkip;
                string word = SchemeTierWord(schemeTier);
                parts.Add(new PartData
                {
                    Label = "方案",
                    Score = tierScore,
                    Reason = "筹码方案「" + ctx.Plan.Name + "」：" + word,
                    Short = "筹码方案：" + word,
                    Origin = "scheme_" + schemeTier,
                });
            }
            else if (chipName == _db.EndlessChip)
            {
                parts.Add(EndlessPart(ctx, chipName));
            }
            else
            {
                var auto = AutoParts(ctx, chipName, out heal);
                parts.AddRange(auto);
                AddBigdataParts(ctx, chipName, chip, parts);
            }

            // 组合规则（含未持有美工刀时的预判）
            AddComboParts(ctx, chipName, parts);

            // 开套预判
            var schoolAnt = SchoolAnticipationPart(ctx, chipName, chip);
            if (schoolAnt != null) parts.Add(schoolAnt);

            // 美工刀按「还没有治愈来源」算的两项，排在组合与开套预判之后
            if (heal != null) parts.AddRange(heal);

            // 队友调分
            AddTeammateParts(ctx, chipName, parts);

            // 难度：生存类筹码（困难及以上默认）
            AddSurvivalParts(ctx, chipName, parts);

            // 极限难度（难度名未知时不生效）
            AddExtremePart(ctx, chipName, parts);

            // 推荐流派 / 已进入流派 / 要保的推荐流派（按方案计算时改成目标流派倾向、锁定保护、被锁流派按不选）
            if (ctx.Plan != null) AddSchemeSchoolParts(ctx, chipName, chip, parts);
            else AddSynergySchoolParts(ctx, chipName, chip, parts);

            // 主C流：攻击类筹码按攻击权重加分（自定义路由，非参考引擎分项）
            if (ctx.AttackRoute)
            {
                double atkBonus = 0;
                int cpAtk;
                if (chip.ClassPoints.TryGetValue("攻击", out cpAtk) && cpAtk > 0) atkBonus = cpAtk;
                else if (chip.Tags.Contains("攻击")) atkBonus = 20;
                if (atkBonus > 0)
                {
                    parts.Add(new PartData
                    {
                        Label = "主C流",
                        Score = atkBonus,
                        Reason = "本局按主C流推荐：攻击类筹码按攻击权重加分",
                        Short = "主C流：攻击类筹码",
                        Origin = "route_c",
                    });
                }
            }

            // 收入折算（看到前面所有分项）
            var income = IncomePart(ctx, chip, parts);
            if (income != null) parts.Add(income);

            return parts;
        }

        private List<PartData> AutoParts(Ctx ctx, string chipName, out List<PartData> heal)
        {
            heal = null;
            var parts = new List<PartData>();
            var rules = _db.AutoRulesFor(ctx.HeroName, chipName);
            if (rules == null) return parts;
            var hits = new List<RuleData>();
            for (int i = 0; i < rules.Length; i++)
            {
                if (ctx.AttackRoute && rules[i].Origin == "不靠战斗") continue;
                if (Applies(ctx, rules[i])) hits.Add(rules[i]);
            }
            var positive = new List<RuleData>();
            for (int i = 0; i < hits.Count; i++)
                if (hits[i].Score > 0) positive.Add(hits[i]);
            var shares = new Dictionary<RuleData, double>();
            RuleData top = null;
            if (positive.Count > 0)
            {
                // 稳定降序
                var sorted = new List<RuleData>();
                while (positive.Count > 0)
                {
                    int bi = 0;
                    for (int i = 1; i < positive.Count; i++)
                        if (positive[i].Score > positive[bi].Score) bi = i;
                    sorted.Add(positive[bi]);
                    positive.RemoveAt(bi);
                }
                top = sorted[0];
                string topShort = !string.IsNullOrEmpty(top.Short) ? top.Short : FreeShort(top.Reason, top.Origin);
                parts.Add(new PartData
                {
                    Label = top.Origin == "角色" ? "角色专属规则" : "特性",
                    Score = top.Score,
                    Reason = top.Reason,
                    Short = topShort,
                    Origin = top.Origin,
                });
                shares[top] = top.Score;
                if (sorted.Count > 1)
                {
                    double sumRest = 0;
                    for (int i = 1; i < sorted.Count; i++) sumRest += sorted[i].Score;
                    double extra = Math.Min(_db.ExtraRuleFactor * sumRest, _db.SynergyCap - top.Score);
                    if (extra > 0)
                    {
                        var names = new List<string>();
                        var shorts = new List<string>();
                        var origins = new List<string>();
                        for (int i = 1; i < sorted.Count; i++)
                        {
                            string ot = OriginText(sorted[i]);
                            if (!names.Contains(ot)) names.Add(ot);
                            string os = OriginShort(sorted[i]);
                            if (!shorts.Contains(os)) shorts.Add(os);
                            if (!origins.Contains(sorted[i].Origin)) origins.Add(sorted[i].Origin);
                        }
                        double rounded = Math.Round(extra, MidpointRounding.ToEven);
                        string reason = "另符合：" + string.Join("；", names.ToArray());
                        string sh = "另符合：" + shorts[0] + (shorts.Count > 1 ? "等" : "");
                        if (sh.Length > ShortLimit) sh = FreeShort(reason, "");
                        parts.Add(new PartData
                        {
                            Label = "其他特性",
                            Score = rounded,
                            Reason = reason,
                            Short = sh,
                            Origin = string.Join("、", origins.ToArray()),
                        });
                        double total = 0;
                        for (int i = 1; i < sorted.Count; i++) total += sorted[i].Score;
                        if (total > 0)
                        {
                            for (int i = 1; i < sorted.Count; i++)
                                shares[sorted[i]] = rounded * sorted[i].Score / total;
                        }
                    }
                }
                // 正向规则列表交给美工刀折算（按分值降序）
                positive.AddRange(sorted);
            }
            for (int i = 0; i < hits.Count; i++)
            {
                var r = hits[i];
                if (r.Score >= 0) continue;
                string sh = !string.IsNullOrEmpty(r.Short) ? r.Short : FreeShort(r.Reason, r.Origin);
                var part = new PartData
                {
                    Label = r.Origin == "角色" ? "角色专属规则" : "特性",
                    Score = r.Score,
                    Reason = r.Reason,
                    Short = sh,
                    Origin = r.Origin,
                };
                if (top != null && r.Net != null)
                {
                    string net;
                    if (r.Net.TryGetValue(top.Origin, out net) && !string.IsNullOrEmpty(net) && string.IsNullOrEmpty(parts[0].Net))
                    {
                        parts[0].Net = net;
                        part.Net = net;
                    }
                }
                parts.Add(part);
            }
            heal = HealParts(ctx, chipName, positive, shares);
            return parts;
        }

        private void AddBigdataParts(Ctx ctx, string chipName, ChipData chip, List<PartData> parts)
        {
            var gbd = _db.BigdataFor(chipName);
            if (gbd != null)
            {
                for (int i = 0; i < gbd.Length; i++)
                {
                    var r = gbd[i];
                    if (!FitsHero(ctx, r, chip)) continue;
                    if (!Applies(ctx, r)) continue;
                    parts.Add(BigdataPart(r));
                }
            }
            var hbd = _db.HeroBigdataFor(ctx.HeroName, chipName);
            if (hbd != null)
            {
                for (int i = 0; i < hbd.Length; i++)
                    if (Applies(ctx, hbd[i])) parts.Add(BigdataPart(hbd[i]));
            }
        }

        private void AddComboParts(Ctx ctx, string chipName, List<PartData> parts)
        {
            var combos = _db.CombosFor(chipName);
            if (combos == null) return;
            for (int i = 0; i < combos.Count; i++)
            {
                var combo = combos[i];
                if (!combo.AppliesTo(ctx.HeroName, ctx.Traits)) continue;
                bool scaled = ctx.HealKnifeActive && ctx.HealKnife.Combos.Contains(combo.Name);
                var hit = new List<string>();
                for (int k = 0; k < combo.Owned.Count; k++)
                    if (ctx.OwnedSet.Contains(combo.Owned[k])) hit.Add(combo.Owned[k]);
                if (hit.Count == 0)
                {
                    if (scaled)
                    {
                        var kp = KnifeAnticipationPart(ctx, chipName, combo, ctx.HealKnife);
                        if (kp != null) parts.Add(kp);
                    }
                    continue;
                }
                double score = scaled ? LayerValue(chipName, hit.Count, ctx.HealKnife, combo.Score) : combo.Score;
                var quoted = new StringBuilder();
                for (int k = 0; k < hit.Count; k++) quoted.Append('「').Append(hit[k]).Append('」');
                string reason = combo.Reason.Replace("「{owned}」", quoted.ToString()).Replace("{owned}", string.Join("、", hit.ToArray()));
                string who = hit[0] + (hit.Count > 1 ? "等" : "");
                parts.Add(new PartData
                {
                    Label = "组合",
                    Score = score,
                    Reason = reason,
                    Short = score >= 0 ? ("组合：" + who) : ("与" + who + "冲突"),
                    Origin = combo.Name,
                });
            }
        }

        private void AddExtremePart(Ctx ctx, string chipName, List<PartData> parts)
        {
            if (!ctx.IsNormalDifficulty && ctx.DifficultyName != null && ctx.DifficultyName == _db.ExtremeDifficulty)
            {
                double extScore;
                string extReason;
                if (_db.ExtremeChips.TryGetValue(chipName, out extScore) && _db.ExtremeReasons.TryGetValue(chipName, out extReason) && extScore != 0)
                {
                    parts.Add(new PartData { Label = "难度", Score = extScore, Reason = extReason, Short = "难度：极限", Origin = "extreme" });
                }
            }
        }

        private void AddSchemeSchoolParts(Ctx ctx, string chipName, ChipData chip, List<PartData> parts)
        {
            if (ctx.Plan == null) return;
            if (ctx.Plan.Marks.ContainsKey(chipName)) return;
            string school = SchoolOfChip(chip);
            if (school == null) return;
            var before = OwnedSchools(ctx, ctx.OwnedOrdered);
            if (ctx.Plan.Locked.Contains(school) && !before.Contains(school))
            {
                parts.Add(new PartData { Label = "方案", Score = _db.SchemeSkip, Reason = "", Short = "", Origin = "scheme_locked" });
                return;
            }
            if (ctx.Plan.Targets.Contains(school))
            {
                parts.Add(new PartData
                {
                    Label = "方案",
                    Score = _db.SchemeTarget,
                    Reason = "「" + school + "」是筹码方案「" + ctx.Plan.Name + "」的目标流派",
                    Short = "筹码方案：" + school + "流派",
                    Origin = "scheme_target",
                });
                return;
            }
            int limit = _db.MaxSchools;
            if (before.Contains(school) || before.Count >= limit) return;
            var afterNames = new List<string>(ctx.OwnedOrdered);
            afterNames.Add(chipName);
            var after = OwnedSchools(ctx, afterNames);
            if (after.Count < limit) return;
            bool allTargets = true;
            for (int i = 0; i < ctx.Plan.Targets.Count; i++)
                if (!after.Contains(ctx.Plan.Targets[i])) { allTargets = false; break; }
            if (allTargets) return;
            parts.Add(new PartData { Label = "方案", Score = _db.SchemeLock, Reason = "", Short = "", Origin = "scheme_lock" });
        }

        private void AddSynergySchoolParts(Ctx ctx, string chipName, ChipData chip, List<PartData> parts)
        {
            if (!string.IsNullOrEmpty(chip.School))
            {
                if (ctx.PrefSchools.Contains(chip.School) && !ctx.SchoolSkip.Contains(chipName))
                {
                    parts.Add(new PartData
                    {
                        Label = "推荐流派",
                        Score = _db.SchoolScore,
                        Reason = "「" + chip.School + "」是该角色的推荐流派",
                        Short = "推荐流派：" + chip.School,
                        Origin = "synergy_school",
                    });
                }
                else if (ctx.Adopted.Contains(chip.School))
                {
                    parts.Add(AdoptedPart(ctx, chip.School));
                }
            }
            var keep = KeepSchoolsPart(ctx, chipName, chip);
            if (keep != null) parts.Add(keep);
        }

        // ------------------------------------------------------------------ 流派识别

        private static bool GroupIsAttack(string group)
        {
            if (string.IsNullOrEmpty(group)) return false;
            if (group.Contains("辅C")) return true;
            return group.Contains("主C") || group.Contains("法术C");
        }

        private static bool GroupIsSupportDefault(string group)
        {
            if (string.IsNullOrEmpty(group)) return false;
            if (group.Contains("辅C")) return false;
            return group.Contains("辅");
        }

        public bool IsSupportDefaultHero(string heroNameRaw)
        {
            string hero = _db.ResolveHero(heroNameRaw);
            if (hero == null) return false;
            HeroData h;
            if (!_db.Heroes.TryGetValue(hero, out h) || h == null) return false;
            return GroupIsSupportDefault(h.Group);
        }

        public bool IsHeroAttackTendency(string heroNameRaw)
        {
            string hero = _db.ResolveHero(heroNameRaw);
            if (hero == null) return false;
            HeroData h;
            if (!_db.Heroes.TryGetValue(hero, out h) || h == null) return false;
            return GroupIsAttack(h.Group);
        }

        public bool IsAttackLeaningChip(string chipNameRaw)
        {
            string chip = _db.ResolveChip(chipNameRaw);
            if (chip == null) return false;
            ChipData c;
            if (!_db.Chips.TryGetValue(chip, out c) || c == null) return false;
            return c.Tags.Contains("攻击");
        }

        public HeroRouteInfo DescribeHero(string heroNameRaw)
        {
            var info = new HeroRouteInfo();
            string hero = _db.ResolveHero(heroNameRaw);
            if (hero == null) return info;
            HeroData h;
            if (!_db.Heroes.TryGetValue(hero, out h) || h == null) return info;
            info.Known = true;
            info.Group = h.Group ?? "";
            if (GroupIsSupportDefault(info.Group)) info.Kind = "辅助";
            else if (info.Group.Contains("辅C")) info.Kind = "辅C";
            else if (GroupIsAttack(info.Group)) info.Kind = "主C";
            var syn = _db.SynergyFor(hero);
            if (syn != null)
            {
                for (int i = 0; i < syn.Schools.Count; i++) info.Schools.Add(syn.Schools[i]);
                for (int r = 0; r < syn.Rules.Count; r++)
                {
                    var rule = syn.Rules[r];
                    if (rule.Origin != "角色" || rule.Score < 45) continue;
                    for (int k = 0; k < rule.Chips.Count; k++)
                    {
                        string chipName = rule.Chips[k];
                        ChipData chip;
                        if (!_db.Chips.TryGetValue(chipName, out chip) || chip == null) continue;
                        if (!IsOutputCoreChip(chip)) continue;
                        if (!info.CoreOutputChips.Contains(chipName)) info.CoreOutputChips.Add(chipName);
                    }
                }
            }
            return info;
        }

        private static bool IsOutputCoreChip(ChipData chip)
        {
            if (chip.Tags.Contains("攻击")) return true;
            string eff = chip.Effect ?? "";
            return eff.Contains("伤害") || eff.Contains("攻击力") || eff.Contains("轨道炮");
        }

        public bool IsHeroOutputCore(string heroNameRaw, string chipNameRaw)
        {
            string chip = _db.ResolveChip(chipNameRaw);
            if (chip == null) return false;
            var info = DescribeHero(heroNameRaw);
            return info.Known && info.CoreOutputChips.Contains(chip);
        }

        private PartData BigdataPart(RuleData r)
        {
            string sh = !string.IsNullOrEmpty(r.Short) ? r.Short : FreeShort(r.Reason, r.Origin);
            return new PartData { Label = BigdataLabel, Score = r.Score, Reason = r.Reason, Short = sh, Origin = BigdataLabel };
        }

        private double LayerValue(string name, int knives, HealKnifeData hk, double def)
        {
            double layers;
            if (!hk.Layers.TryGetValue(name, out layers)) return def;
            return hk.PerLayer * layers * Math.Max(1, knives);
        }

        private void AddSurvivalParts(Ctx ctx, string chipName, List<PartData> parts)
        {
            var cfg = _db.Survival;
            if (cfg == null) return;
            if (ctx.IsNormalDifficulty) return;
            if (ctx.MapName != null)
            {
                HashSet<string> skip;
                if (cfg.SkipMaps.TryGetValue(ctx.MapName, out skip) && skip.Contains(chipName)) return;
            }
            bool hasTrait = ctx.Traits.Contains(cfg.Trait);
            double baseVal;
            if (!_db.SurvivalValues.TryGetValue(chipName, out baseVal)) return;
            // 噩梦及以上（difficulty_level == nightmare_plus）：nightmare_chips（摩托头盔-高级）改按 nightmare_factor 计，
            // 不再另加 fighter_factor；已带该特性的角色按 nightmare_trait_factor
            if (cfg.NightmareChips.Contains(chipName) && !ctx.IsNormalDifficulty && ctx.DifficultyLevel == "nightmare_plus")
            {
                double nmScore = baseVal * (hasTrait ? cfg.NightmareTraitFactor : cfg.NightmareFactor);
                if (nmScore < 0.5) return;
                parts.Add(new PartData
                {
                    Label = "难度",
                    Score = nmScore,
                    Reason = "噩梦及以上难度怪物数值更高，角色被击倒使进度 +1 的代价更大，高级防御力加成对所有角色收益都较高",
                    Short = "难度：噩梦及以上",
                    Origin = "survival_nightmare",
                });
                return;
            }
            if (hasTrait) return;
            bool fighter = cfg.FighterChips.Contains(chipName) && AdvisorDatabase.Intersects(cfg.FighterTraits, ctx.Traits);
            double score = baseVal * (cfg.Factor + (fighter ? cfg.FighterFactor : 0.0));
            if (score < 0.5) return;
            string lead = ctx.DifficultyLevelKnown ? "" : "难度待识别，按困难及以上计算：";
            string subject = ctx.DifficultyLevelKnown ? "困难及以上难度" : "这几档难度";
            string reason = fighter
                ? lead + subject + "怪物数值更高、进度上限更短；该角色经常挑战怪物，防御力可减少受到的反击伤害"
                : lead + subject + "怪物数值更高、进度上限更短，提高生存能力的收益较高";
            parts.Add(new PartData
            {
                Label = "难度",
                Score = score,
                Reason = reason,
                Short = "难度：生存类",
                Origin = fighter ? "survival_fighter" : "survival",
            });
        }

        private PartData AdoptedPart(Ctx ctx, string school)
        {
            var before = OwnedSchools(ctx, ctx.OwnedOrdered);
            var missing = new List<string>();
            for (int i = 0; i < ctx.KeptSchools.Count; i++)
                if (!before.Contains(ctx.KeptSchools[i])) missing.Add(ctx.KeptSchools[i]);
            int left = _db.MaxSchools - before.Count;
            var quoted = new StringBuilder();
            for (int i = 0; i < missing.Count; i++) quoted.Append('「').Append(missing[i]).Append('」');
            string reason;
            if (left > 0)
                reason = "已进入「" + school + "」流派，推荐流派" + quoted + "只能再进入" + CountWord(left) + "个：「" + school + "」流派的筹码同样按推荐流派计算";
            else
                reason = "已进入「" + school + "」流派，推荐流派" + quoted + "的筹码本局不再出现：「" + school + "」流派的筹码同样按推荐流派计算";
            return new PartData
            {
                Label = "推荐流派",
                Score = _db.SchoolScore,
                Reason = reason,
                Short = "推荐流派：" + school + "（已进入）",
                Origin = "synergy_school_adopted",
            };
        }

        private PartData KeepSchoolsPart(Ctx ctx, string chipName, ChipData chip)
        {
            if (ctx.KeptSchools.Count == 0) return null;
            string school = chip.School;
            if (string.IsNullOrEmpty(school) || ctx.KeptSchools.Contains(school)) return null;
            var before = OwnedSchools(ctx, ctx.OwnedOrdered);
            int limit = _db.MaxSchools;
            if (before.Contains(school) || before.Count >= limit) return null;
            var missing = new List<string>();
            for (int i = 0; i < ctx.KeptSchools.Count; i++)
                if (!before.Contains(ctx.KeptSchools[i])) missing.Add(ctx.KeptSchools[i]);
            var afterNames = new List<string>(ctx.OwnedOrdered);
            afterNames.Add(chipName);
            var after = OwnedSchools(ctx, afterNames);
            int left = limit - after.Count;
            if (left >= missing.Count) return null;
            var quoted = new StringBuilder();
            for (int i = 0; i < missing.Count; i++) quoted.Append('「').Append(missing[i]).Append('」');
            string names = string.Join("、", missing.ToArray());
            string reason;
            string shortText;
            if (left > 0)
            {
                string n = CountWord(left);
                reason = "选择后进入「" + school + "」流派，只剩" + n + "个流派名额：推荐流派" + quoted + "只能再进入" + n + "个";
                shortText = "选择后" + names + "只能再进入" + n + "个";
            }
            else
            {
                reason = "选择后进入「" + school + "」流派，流派名额占满：推荐流派" + quoted + "的筹码本局不再出现";
                shortText = "选择后" + names + "流派不再出现";
            }
            return new PartData
            {
                Label = "推荐流派",
                Score = ctx.KeepPenalty,
                Reason = reason,
                Short = shortText,
                Origin = "keep_schools",
            };
        }

        private static string CountWord(int n)
        {
            if (n == 1) return "一";
            if (n == 2) return "两";
            if (n == 3) return "三";
            return " " + n + " ";
        }

        private bool FitsHero(Ctx ctx, RuleData r, ChipData chip)
        {
            if (r.HeroGroups.Count > 0 && (string.IsNullOrEmpty(ctx.HeroGroup) || !r.HeroGroups.Contains(ctx.HeroGroup))) return false;
            if (r.OwnSchool && (chip == null || string.IsNullOrEmpty(chip.School) || !ctx.PrefSchools.Contains(chip.School))) return false;
            return true;
        }

        private bool Applies(Ctx ctx, RuleData r)
        {
            if (r.Maps.Count > 0 && (ctx.MapName == null || !r.Maps.Contains(ctx.MapName))) return false;
            if (r.NeedsOwned.Count > 0 && !AdvisorDatabase.Intersects(r.NeedsOwned, ctx.OwnedSet)) return false;
            if (r.MaxRound.HasValue && ctx.Round.HasValue && ctx.Round.Value > r.MaxRound.Value) return false;
            if (r.MinRound.HasValue && (!ctx.Round.HasValue || ctx.Round.Value < r.MinRound.Value)) return false;
            if (r.Difficulty != null && r.Difficulty != (ctx.IsNormalDifficulty ? "normal" : null)) return false;
            if (r.NeedsSource != null && !ctx.HeldSources.Contains(r.NeedsSource)) return false;
            if (r.WithoutSource != null && ctx.HeldSources.Contains(r.WithoutSource)) return false;
            return true;
        }

        private double NeutralScore(Ctx ctx, string rarity)
        {
            var values = new List<double>();
            var owned = ctx.KnownOwnedOrdered;
            for (int mi = 0; mi < ctx.Maps.Count; mi++)
            {
                string m = ctx.Maps[mi];
                var pool = PlayerPool(ctx, owned, m);
                var same = new List<ChipData>();
                if (!string.IsNullOrEmpty(rarity))
                {
                    for (int i = 0; i < pool.Count; i++)
                        if (pool[i].Rarity == rarity) same.Add(pool[i]);
                }
                if (same.Count == 0) same = pool;
                for (int i = 0; i < same.Count; i++)
                    values.Add(ScoreOf(ctx, same[i].Name, owned, ctx.StateRound, m));
            }
            if (values.Count == 0) return 0.0;
            double sum = 0;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return sum / values.Count;
        }

        private static string SplitFirst(string text, string delimiters)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int cut = text.Length;
            for (int i = 0; i < text.Length; i++)
                if (delimiters.IndexOf(text[i]) >= 0) { cut = i; break; }
            return text.Substring(0, cut);
        }

        private string FreeShort(string reason, string origin)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            if (reason.Length <= ShortLimit) return "";
            string desc;
            if (!string.IsNullOrEmpty(origin) && origin != GeneralTrait && _db.Traits.TryGetValue(origin, out desc) && !string.IsNullOrEmpty(desc))
            {
                string point = SplitFirst(desc, "，；（");
                return point.Length <= DescLimit ? ("特性：" + point) : "";
            }
            string[] heads = { "筹码方案：", "另符合：" };
            for (int h = 0; h < heads.Length; h++)
            {
                string head = heads[h];
                if (!reason.StartsWith(head, StringComparison.Ordinal)) continue;
                string body = reason.Substring(head.Length);
                string first = SplitFirst(body, "，；（");
                string more = (head == "另符合：" && body.IndexOf('；') >= 0) ? "等" : "";
                string text = head + first + more;
                return text.Length <= ShortLimit ? text : "";
            }
            return "";
        }

        private string OriginText(RuleData r)
        {
            if (r.Origin == "角色") return "角色专属规则";
            if (r.Origin == GeneralTrait) return "通用规则";
            string desc;
            return _db.Traits.TryGetValue(r.Origin, out desc) && !string.IsNullOrEmpty(desc) ? desc : "角色特点";
        }

        private string OriginShort(RuleData r)
        {
            if (r.Origin == "角色" || r.Origin == GeneralTrait) return OriginText(r);
            string s;
            if (_db.TraitShorts.TryGetValue(r.Origin, out s) && !string.IsNullOrEmpty(s)) return s;
            return SplitFirst(OriginText(r), "，；（");
        }

        // ------------------------------------------------------------------ 循环往复估值与筹码池分布

        private static double Harmonic(double x)
        {
            if (x <= 0) return 0.0;
            double shift = 0.0;
            while (x < 10) { x += 1; shift += 1 / x; }
            return Math.Log(x) + 0.5772156649015329 + 1 / (2 * x) - 1 / (12 * x * x) - shift;
        }

        private static int PicksNeeding(double total)
        {
            const double eps = 1e-9;
            if (total - eps <= 0) return 0;
            return (int)Math.Ceiling(total - eps);
        }

        private static int KeepCount(int rerolls, double total, bool known)
        {
            rerolls = Math.Max(0, rerolls);
            if (!known) return total > 0 ? rerolls : 0;
            int need = PicksNeeding(total);
            return need > 0 ? Math.Min(rerolls, need + 1) : 0;
        }

        private int RerollKeep(Ctx ctx, int rerolls)
        {
            return KeepCount(rerolls, GetPicks(ctx).Total, ctx.RerollsKnown);
        }

        private static List<KeyValuePair<int, double>> TaskTiers(int star, double rate, double wait)
        {
            double expect = Math.Min(3.0, Math.Max(1.0, Math.Max(0, Math.Min(3, star)) + rate * wait));
            int low = (int)Math.Floor(expect + 1e-9);
            double frac = expect - low;
            var res = new List<KeyValuePair<int, double>>();
            if (frac < 1e-9 || low >= 3)
            {
                res.Add(new KeyValuePair<int, double>(Math.Min(3, low), 1.0));
                return res;
            }
            res.Add(new KeyValuePair<int, double>(low, 1.0 - frac));
            res.Add(new KeyValuePair<int, double>(low + 1, frac));
            return res;
        }

        private int EndlessDelay(Ctx ctx)
        {
            int d;
            if (ctx.Source != null && _db.EndlessDelay.TryGetValue(ctx.Source, out d)) return d;
            return _db.EndlessDelayDefault;
        }

        private double ChipTasksOn(Ctx ctx, string mapName)
        {
            MapInfoData mi;
            if (mapName != null && _db.MapInfos.TryGetValue(mapName, out mi))
            {
                // 极限难度、地图写了极限任务数时按极限那份
                if (ctx.DifficultyName == _db.ExtremeDifficulty && mi.ExtremeTasks.HasValue) return mi.ExtremeTasks.Value;
                return mi.ChipTasks;
            }
            return _db.DefaultTasks;
        }

        private int? MapCap(Ctx ctx, string mapName)
        {
            MapInfoData mi;
            if (mapName != null && _db.MapInfos.TryGetValue(mapName, out mi))
            {
                // data.MapInfo.cap_for：极限取 extreme_cap；知道具体难度（困难/噩梦/疯狂/普通）取那一列；
                // 普通难度退回普通列；其余取 progress_cap（疯狂一列）
                if (ctx.DifficultyName == _db.ExtremeDifficulty && mi.ExtremeCap.HasValue && mi.ExtremeCap.Value != 0)
                    return mi.ExtremeCap.Value;
                if (!string.IsNullOrEmpty(ctx.DifficultyName))
                {
                    int dc;
                    if (mi.ProgressCaps.TryGetValue(ctx.DifficultyName, out dc) && dc != 0) return dc;
                }
                if (ctx.IsNormalDifficulty)
                {
                    int c;
                    if (mi.ProgressCaps.TryGetValue("普通", out c) && c != 0) return c;
                }
                return mi.ProgressCap;
            }
            return null;
        }

        private int CapShown(Ctx ctx)
        {
            var counts = new Dictionary<int, int>();
            for (int i = 0; i < ctx.Maps.Count; i++)
            {
                int? cap = MapCap(ctx, ctx.Maps[i]);
                if (!cap.HasValue) continue;
                int c = cap.Value;
                int n;
                counts.TryGetValue(c, out n);
                counts[c] = n + 1;
            }
            if (counts.Count == 0) return _db.DefaultCap;
            int best = 0, bestCount = -1;
            foreach (var kv in counts)
            {
                if (kv.Value > bestCount || (kv.Value == bestCount && kv.Key < best))
                {
                    best = kv.Key;
                    bestCount = kv.Value;
                }
            }
            return best;
        }

        private double LateRounds(Ctx ctx)
        {
            if (!ctx.StateRound.HasValue) return 0.0;
            int rnd = ctx.StateRound.Value;
            int cap = CapShown(ctx);
            int last = cap - 1;
            if (last <= rnd) return 0.0;
            double start = Math.Min(Math.Max(_db.LateFrom * (cap - 1), rnd), last);
            return (start + last) / 2.0 - rnd;
        }

        private double LateFloor(Ctx ctx)
        {
            return _db.LateRate * (LateRounds(ctx) + 0.5);
        }

        private PicksInfo GetPicks(Ctx ctx)
        {
            if (ctx.Memo.PicksCache != null) return ctx.Memo.PicksCache;
            int star = ctx.Star;
            double levelups = 3 - star;
            int ownedCount = 0;
            for (int i = 0; i < ctx.KnownOwnedOrdered.Count; i++)
            {
                ChipData c;
                if (_db.Chips.TryGetValue(ctx.KnownOwnedOrdered[i], out c) && c.Granted) continue;
                ownedCount++;
            }
            double levelupsDone = (ctx.Source == "levelup" && star > 0) ? star - 1 : star;
            double before = Math.Max(0.0, ownedCount - levelupsDone);
            if (ctx.Source != "levelup") before += 1;
            double tasksSum = 0.0;
            int tasksCount = 0;
            for (int i = 0; i < ctx.Maps.Count; i++)
            {
                string m = ctx.Maps[i];
                if (m != null && _db.MapInfos.ContainsKey(m))
                {
                    tasksSum += ChipTasksOn(ctx, m);
                    tasksCount++;
                }
            }
            double avgTasks = tasksCount > 0 ? tasksSum / tasksCount : _db.DefaultTasks;
            double perGame = avgTasks * _db.TaskRate + _db.ShopValue;
            double extras = Math.Max(0.0, perGame - before);
            int? stateRound = ctx.StateRound;
            bool hasRound = stateRound.HasValue;
            double roundsLeft = 0.0;
            if (hasRound)
            {
                int rnd = stateRound.Value;
                double frac = Math.Min(1.0, Math.Max(0.0, (_db.EndRound - rnd) / (double)Math.Max(1, _db.EndRound - 1)));
                extras = Math.Min(extras, perGame * frac);
                if (star >= 3 && perGame > 0) extras = Math.Max(extras, LateFloor(ctx));
                roundsLeft = Math.Max(0.0, CapShown(ctx) - rnd);
            }
            int endless = 0;
            double total = levelups + extras + endless;
            bool capped = false;
            if (hasRound && total > roundsLeft + endless)
            {
                total = roundsLeft + endless;
                capped = true;
            }
            ctx.Memo.PicksCache = new PicksInfo { Total = total, Levelups = levelups, Extras = extras, Capped = capped, Endless = endless };
            return ctx.Memo.PicksCache;
        }

        private double LevelupsAhead(Ctx ctx)
        {
            var p = GetPicks(ctx);
            if (p.Capped && p.Endless > 0) return Math.Min(p.Levelups, p.Total - p.Endless);
            return p.Levelups;
        }

        private List<SourceEntry> LevelupSources(Ctx ctx)
        {
            var l = new List<SourceEntry>();
            l.Add(new SourceEntry { Share = 1.0, Source = "levelup", Star = Math.Min(3, ctx.Star + 1), Tier = null });
            return l;
        }

        private List<SourceEntry> MixedSources(Ctx ctx, string mapName)
        {
            int star = ctx.Star;
            double task = ChipTasksOn(ctx, mapName) * _db.TaskRate;
            double shop = _db.ShopValue;
            var outp = new List<SourceEntry>();
            if (task + shop <= 0)
            {
                outp.Add(new SourceEntry { Share = 1.0, Source = "shop", Star = star, Tier = null });
                return outp;
            }
            if (task > 0)
            {
                double share = task / (task + shop);
                MapInfoData mi = null;
                List<KeyValuePair<int, double>> levels = null;
                if (mapName != null && _db.MapInfos.TryGetValue(mapName, out mi))
                {
                    // context.task_level_column：知道难度名用那一列；否则普通按普通列、噩梦及以上档位按噩梦列；
                    // 都没有时按困难列（转换数据里的 taskLevels 就是困难列）
                    string col = ctx.DifficultyName;
                    if (string.IsNullOrEmpty(col))
                    {
                        if (ctx.IsNormalDifficulty) col = "普通";
                        else if (ctx.DifficultyLevel == "nightmare_plus") col = "噩梦";
                    }
                    if (!string.IsNullOrEmpty(col)) mi.TaskLevelsByDifficulty.TryGetValue(col, out levels);
                    if (levels == null) levels = mi.TaskLevels;
                }
                if (levels != null && levels.Count > 0)
                {
                    for (int i = 0; i < levels.Count; i++)
                        outp.Add(new SourceEntry { Share = share * levels[i].Value, Source = "task", Star = star, Tier = levels[i].Key });
                }
                else
                {
                    outp.Add(new SourceEntry { Share = share, Source = "task", Star = star, Tier = Math.Max(1, star) });
                }
            }
            if (shop > 0) outp.Add(new SourceEntry { Share = shop / (task + shop), Source = "shop", Star = star, Tier = null });
            return outp;
        }

        private List<SourceEntry> NextSources(Ctx ctx, string mapName)
        {
            if (ctx.Star < 3 && LevelupsAhead(ctx) > 0) return LevelupSources(ctx);
            return MixedSources(ctx, mapName);
        }

        private List<ChipData> PlayerPool(Ctx ctx, List<string> ownedOrdered, string mapName, HashSet<string> exclude = null)
        {
            var ownedSet = new HashSet<string>();
            for (int i = 0; i < ownedOrdered.Count; i++) ownedSet.Add(ownedOrdered[i]);
            var schools = OwnedSchools(ctx, ownedOrdered);
            bool locked = schools.Count >= _db.MaxSchools;
            var pool = new List<ChipData>();
            foreach (var kv in _db.Chips)
            {
                var chip = kv.Value;
                if (chip.Granted || ownedSet.Contains(chip.Name)) continue;
                if (exclude != null && exclude.Contains(chip.Name)) continue;
                if (chip.Maps.Count > 0 && (mapName == null || !chip.Maps.Contains(mapName))) continue;
                if (locked && !string.IsNullOrEmpty(chip.School) && !schools.Contains(chip.School)) continue;
                pool.Add(chip);
            }
            return pool;
        }

        private Dictionary<string, double> ClassWeights(Ctx ctx, List<string> classOwned)
        {
            var weights = new Dictionary<string, double>();
            if (ctx.Hero != null)
            {
                foreach (var kv in ctx.Hero.Weights) weights[kv.Key] = kv.Value;
            }
            else
            {
                for (int i = 0; i < Classes.Length; i++) weights[Classes[i]] = 15.0;
            }
            if (classOwned == null || !_db.AccumulateClassPoints) return weights;
            var seen = new HashSet<string>();
            for (int i = 0; i < classOwned.Count; i++)
            {
                string n = classOwned[i];
                if (!seen.Add(n)) continue;
                ChipData c;
                if (!_db.Chips.TryGetValue(n, out c)) continue;
                foreach (var kv in c.ClassPoints)
                {
                    double w;
                    weights.TryGetValue(kv.Key, out w);
                    weights[kv.Key] = w + kv.Value;
                }
            }
            return weights;
        }

        private static List<string> ClassTags(ChipData chip)
        {
            var list = new List<string>();
            for (int i = 0; i < chip.Tags.Count; i++)
            {
                string t = chip.Tags[i];
                if (Array.IndexOf(Classes, t) >= 0 && !list.Contains(t)) list.Add(t);
            }
            return list;
        }

        private string LeftmostMode(bool reroll)
        {
            string mode = reroll ? _db.RerollLeftmost : _db.Leftmost;
            if (mode == "class_tag" || mode == "class_pool" || mode == "rarity" || mode == "random") return mode;
            return "class_pool";
        }

        private DistResult SlotDists(Ctx ctx, List<ChipData> pool, List<string> schools, int star, string source, int? tier, bool reroll, List<string> classOwned)
        {
            star = Math.Max(0, Math.Min(3, star));
            var rows = (ctx.IsNormalDifficulty && _db.RarityNormal.Count > 0) ? _db.RarityNormal : _db.RarityRows;
            var probs = new double[3];
            string fixedRarity = null;
            if (source == "task")
            {
                int lvl = (tier.HasValue && tier.Value != 0) ? tier.Value : star;
                lvl = Math.Max(1, Math.Min(3, lvl));
                if (lvl >= rows.Count) lvl = rows.Count - 1;
                var row = rows[lvl];
                for (int k = 0; k < 3 && k < row.Length; k++) probs[k] = row[k];
            }
            else
            {
                var row = rows[Math.Min(star, rows.Count - 1)];
                for (int k = 0; k < 3 && k < row.Length; k++) probs[k] = row[k];
                if (star < _db.RarityFixed.Count) fixedRarity = _db.RarityFixed[star];
                if (LeftmostMode(reroll) == "random") fixedRarity = null;
            }
            double total = probs[0] + probs[1] + probs[2];
            if (total > 0) for (int k = 0; k < 3; k++) probs[k] /= total;

            double boost = _db.KeywordBoost;
            var w = new Dictionary<string, double>();
            var byRarity = new Dictionary<string, List<ChipData>>();
            for (int i = 0; i < pool.Count; i++)
            {
                var c = pool[i];
                double cw = (!string.IsNullOrEmpty(c.School) && schools.Contains(c.School)) ? boost : 1.0;
                w[c.Name] = cw;
                List<ChipData> list;
                if (!byRarity.TryGetValue(c.Rarity, out list))
                {
                    list = new List<ChipData>();
                    byRarity[c.Rarity] = list;
                }
                list.Add(c);
            }

            var general = new Dictionary<string, double>();
            for (int k = 0; k < 3; k++)
            {
                List<ChipData> members;
                if (!byRarity.TryGetValue(Rarities[k], out members) || members.Count == 0) continue;
                double sumW = 0;
                for (int i = 0; i < members.Count; i++) sumW += w[members[i].Name];
                if (sumW <= 0) continue;
                double p = probs[k];
                for (int i = 0; i < members.Count; i++)
                    general[members[i].Name] = p * w[members[i].Name] / sumW;
            }
            double mass = 0;
            foreach (var kv in general) mass += kv.Value;
            if (mass > 0)
            {
                var keys = new List<string>(general.Keys);
                for (int i = 0; i < keys.Count; i++) general[keys[i]] = general[keys[i]] / mass;
            }

            if (fixedRarity == null) return new DistResult { Left = null, General = general };
            List<ChipData> fixedMembers;
            if (!byRarity.TryGetValue(fixedRarity, out fixedMembers) || fixedMembers.Count == 0)
                return new DistResult { Left = null, General = general };

            var left = new Dictionary<string, double>();
            string lmode = LeftmostMode(reroll);
            if (lmode == "rarity")
            {
                for (int i = 0; i < fixedMembers.Count; i++) left[fixedMembers[i].Name] = w[fixedMembers[i].Name];
            }
            else
            {
                var weights = ClassWeights(ctx, classOwned);
                var byClass = new Dictionary<string, List<ChipData>>();
                for (int i = 0; i < fixedMembers.Count; i++)
                {
                    var c = fixedMembers[i];
                    List<string> clsList = lmode == "class_tag" ? ClassTags(c) : Distinct(c.Pools);
                    for (int k = 0; k < clsList.Count; k++)
                    {
                        List<ChipData> list;
                        if (!byClass.TryGetValue(clsList[k], out list))
                        {
                            list = new List<ChipData>();
                            byClass[clsList[k]] = list;
                        }
                        list.Add(c);
                    }
                }
                for (int ci = 0; ci < Classes.Length; ci++)
                {
                    List<ChipData> members;
                    if (!byClass.TryGetValue(Classes[ci], out members) || members.Count == 0) continue;
                    double sumW = 0;
                    for (int i = 0; i < members.Count; i++) sumW += w[members[i].Name];
                    if (sumW <= 0) continue;
                    double classWeight;
                    weights.TryGetValue(Classes[ci], out classWeight);
                    for (int i = 0; i < members.Count; i++)
                    {
                        string n = members[i].Name;
                        double cur;
                        left.TryGetValue(n, out cur);
                        left[n] = cur + classWeight * w[n] / sumW;
                    }
                }
            }
            double lmass = 0;
            foreach (var kv in left) lmass += kv.Value;
            if (lmass <= 0) return new DistResult { Left = null, General = general };
            var lkeys = new List<string>(left.Keys);
            for (int i = 0; i < lkeys.Count; i++) left[lkeys[i]] = left[lkeys[i]] / lmass;
            return new DistResult { Left = left, General = general };
        }

        private static List<string> Distinct(List<string> src)
        {
            var list = new List<string>();
            if (src == null) return list;
            for (int i = 0; i < src.Count; i++)
                if (!list.Contains(src[i])) list.Add(src[i]);
            return list;
        }

        private static double ExpectedBest(Dictionary<string, double> left, Dictionary<string, double> general, Dictionary<string, double> value)
        {
            return ExpectedCore(left, general, value, 0.0, false);
        }

        private static double ExpectedMaxWith(Dictionary<string, double> left, Dictionary<string, double> general, Dictionary<string, double> value, double floor)
        {
            return ExpectedCore(left, general, value, floor, true);
        }

        private static double ExpectedCore(Dictionary<string, double> left, Dictionary<string, double> general, Dictionary<string, double> value, double floor, bool useFloor)
        {
            var names = new List<string>();
            if (general != null) foreach (var kv in general) names.Add(kv.Key);
            if (left != null) foreach (var kv in left) if (general == null || !general.ContainsKey(kv.Key)) names.Add(kv.Key);
            var vals = new Dictionary<string, double>();
            for (int i = 0; i < names.Count; i++)
            {
                double v;
                value.TryGetValue(names[i], out v);
                vals[names[i]] = v;
            }
            // 按 (分值, 名称) 升序（与参考实现的 sorted 键一致）
            names.Sort(delegate (string a, string b)
            {
                double va = vals[a], vb = vals[b];
                if (va < vb) return -1;
                if (va > vb) return 1;
                return string.CompareOrdinal(a, b);
            });
            double total = 0.0, prev = 0.0, fLeft = 0.0, fGen = 0.0;
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i];
                double v = vals[n];
                double pGen, pLeft;
                if (general != null && general.TryGetValue(n, out pGen)) fGen += pGen;
                double g;
                if (left == null) g = fGen * fGen * fGen;
                else
                {
                    if (left.TryGetValue(n, out pLeft)) fLeft += pLeft;
                    g = fLeft * fGen * fGen;
                }
                double used = useFloor ? Math.Max(v, floor) : v;
                total += used * (g - prev);
                prev = g;
            }
            return total;
        }

        private Ctx CloneCtx(Ctx b, List<string> ownedOrdered, int? round, string mapName)
        {
            var c = new Ctx();
            c.HeroName = b.HeroName;
            c.HeroGroup = b.HeroGroup;
            c.Hero = b.Hero;
            c.Syn = b.Syn;
            c.Traits = b.Traits;
            c.PrefSchools = b.PrefSchools;
            c.SchoolSkip = b.SchoolSkip;
            c.KeptSchools = b.KeptSchools;
            c.KeepPenalty = b.KeepPenalty;
            c.AttackRoute = b.AttackRoute;
            c.DifficultyLevelKnown = b.DifficultyLevelKnown;
            c.IsNormalDifficulty = b.IsNormalDifficulty;
            c.DifficultyName = b.DifficultyName;
            c.DifficultyLevel = b.DifficultyLevel;
            c.Plan = b.Plan;
            c.RequestedSchemeName = b.RequestedSchemeName;
            c.Teammates = b.Teammates;
            c.Memo = b.Memo;
            c.Star = b.Star;
            c.Rerolls = b.Rerolls;
            c.RerollsKnown = b.RerollsKnown;
            c.Source = b.Source;
            c.Maps = b.Maps;
            c.StateRound = b.StateRound;
            c.StateMap = b.StateMap;
            c.KnownOwnedOrdered = b.KnownOwnedOrdered;
            c.OfferForLookahead = b.OfferForLookahead;
            c.Round = round;
            c.MapName = mapName;
            c.OwnedOrdered = ownedOrdered;
            c.OwnedSet = new HashSet<string>();
            for (int i = 0; i < ownedOrdered.Count; i++) c.OwnedSet.Add(ownedOrdered[i]);
            c.HeldSources = new HashSet<string>();
            FillHeldSources(c, c.OwnedSet, c.HeldSources);
            c.Adopted = ComputeAdoptedSchools(c);
            c.HealKnife = _db.HealKnife;
            c.HealKnifeActive = c.HealKnife != null && AdvisorDatabase.Intersects(c.HealKnife.Traits, c.Traits);
            return c;
        }

        private double ScoreWith(Ctx baseCtx, List<string> ownedOrdered, int? round, string mapName, string chipName)
        {
            return ScoreOf(baseCtx, chipName, ownedOrdered, round, mapName);
        }

        private List<KeyValuePair<double, List<double>>> EndlessChain(Ctx ctx, string mapName, int count)
        {
            var after = new List<string>(ctx.KnownOwnedOrdered);
            if (!after.Contains(_db.EndlessChip)) after.Add(_db.EndlessChip);
            var pool = PlayerPool(ctx, after, mapName);
            var outp = new List<KeyValuePair<double, List<double>>>();
            if (pool.Count == 0) return outp;
            int? rnd = ctx.StateRound.HasValue ? (int?)(ctx.StateRound.Value + _db.LookaheadRoundAdvance) : null;
            var value = new Dictionary<string, double>();
            for (int i = 0; i < pool.Count; i++)
            {
                string n = pool[i].Name;
                value[n] = ScoreOf(ctx, n, ctx.KnownOwnedOrdered, rnd, mapName);
            }
            var schools = OwnedSchools(ctx, after);
            var sources = NextSources(ctx, mapName);
            for (int si = 0; si < sources.Count; si++)
            {
                var src = sources[si];
                var dist = SlotDists(ctx, pool, schools, src.Star, src.Source, src.Tier, true, after);
                var chain = new List<double>();
                chain.Add(ExpectedBest(dist.Left, dist.General, value));
                while (chain.Count < count)
                    chain.Add(ExpectedMaxWith(dist.Left, dist.General, value, chain[chain.Count - 1]));
                outp.Add(new KeyValuePair<double, List<double>>(src.Share, chain));
            }
            return outp;
        }

        private double EndlessChainGain(Ctx ctx, int q, string mapName)
        {
            int rerolls = Math.Max(0, ctx.Rerolls) + _db.RerollEndlessCycle;
            double totalMinus = Math.Max(0.0, GetPicks(ctx).Total - 1.0);
            int keep = KeepCount(rerolls, totalMinus, ctx.RerollsKnown);
            int n = Math.Max(1, q - keep - 1);
            var per = new List<double>();
            var maps = mapName != null ? new List<string> { mapName } : ctx.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                string m = maps[i];
                var chains = EndlessChain(ctx, m, n + 1);
                if (chains.Count == 0) continue;
                double s = 0.0;
                for (int k = 0; k < chains.Count; k++)
                {
                    var ch = chains[k].Value;
                    s += chains[k].Key * (ch[n] - ch[n - 1]);
                }
                per.Add(s);
            }
            if (per.Count == 0) return 0.0;
            double sumPer = 0.0;
            for (int i = 0; i < per.Count; i++) sumPer += per[i];
            double avg = sumPer / per.Count;
            return Math.Min(1.0, Math.Max(0.0, GetPicks(ctx).Total)) * avg;
        }

        private double EndlessRerolls(Ctx ctx, string mapName)
        {
            double total = GetPicks(ctx).Total;
            if (total <= 0) return 0.0;
            double gain = _db.RerollCostGain;
            int extra = _db.RerollEndlessCycle;
            int r = Math.Max(0, ctx.Rerolls);
            int keep = RerollKeep(ctx, r + extra);
            if (keep <= 0) return 0.0;
            double sum = 0.0;
            for (int j = 1; j <= extra; j++)
            {
                int q = r + j;
                double baseVal = gain * Harmonic(total / q);
                if (q <= keep) sum += baseVal;
                else sum += Math.Min(EndlessChainGain(ctx, q, mapName), baseVal);
            }
            return sum;
        }

        private PartData EndlessPart(Ctx ctx, string chipName)
        {
            return EndlessParts(ctx, chipName, ctx.OwnedOrdered, ctx.Round, ctx.MapName, null, null);
        }

        private PartData EndlessParts(Ctx ctx, string chipName, List<string> ownedArg, int? rnd, string mapName, List<string> gone, string zero)
        {
            int delay = EndlessDelay(ctx);
            int cap = CapShown(ctx);
            bool reached = rnd.HasValue && rnd.Value + delay >= cap;
            double pickValue = 0.0;
            if (!reached)
            {
                var maps = mapName != null ? new List<string> { mapName } : ctx.Maps;
                int? later = rnd.HasValue ? (int?)(rnd.Value + delay) : null;
                var tiers = TaskTiers(ctx.Star, _db.EndlessStarRate, delay);
                var after = new List<string>(ownedArg);
                after.Add(chipName);
                if (gone != null) after.AddRange(gone);
                var perMap = new List<double>();
                for (int mi = 0; mi < maps.Count; mi++)
                {
                    string m = maps[mi];
                    var pool = PlayerPool(ctx, after, m);
                    if (pool.Count == 0) continue;
                    var value = new Dictionary<string, double>();
                    for (int i = 0; i < pool.Count; i++)
                    {
                        string n = pool[i].Name;
                        value[n] = (zero != null && n == zero) ? 0.0 : ScoreOf(ctx, n, ownedArg, later, m);
                    }
                    var schools = OwnedSchools(ctx, after);
                    double best = 0.0;
                    for (int ti = 0; ti < tiers.Count; ti++)
                    {
                        var dist = SlotDists(ctx, pool, schools, ctx.Star, "task", tiers[ti].Key, false, after);
                        best += tiers[ti].Value * ExpectedBest(dist.Left, dist.General, value);
                    }
                    perMap.Add(best);
                }
                if (perMap.Count > 0)
                {
                    double sum = 0.0;
                    for (int i = 0; i < perMap.Count; i++) sum += perMap[i];
                    pickValue = sum / perMap.Count;
                }
                if (rnd.HasValue)
                {
                    int r = rnd.Value;
                    pickValue *= Math.Max(0, cap - r - delay) / (double)Math.Max(1, cap - r);
                }
            }
            int extra = _db.RerollEndlessCycle;
            double rerollValue = EndlessRerolls(ctx, mapName);
            double points = _db.EndlessWeight * (pickValue + rerollValue);
            string reason, shortText;
            if (reached)
            {
                reason = "增加 " + extra + " 次刷新；" + delay + " 回合后已到进度上限，无法获得额外的筹码三选一";
                shortText = extra + " 次刷新";
            }
            else
            {
                reason = "增加 " + extra + " 次刷新；" + delay + " 回合后获得 1 次筹码三选一";
                shortText = extra + " 次刷新和 1 次三选一";
            }
            return new PartData { Label = "循环往复", Score = points, Reason = reason, Short = shortText, Origin = "endless_cycle" };
        }

        // ------------------------------------------------------------------ 缓存、排序与公共工具

        private const string KeySep = "\u0001";
        private const string KeyNull = "\u0002";

        private static string OwnKey(List<string> ordered)
        {
            return ordered.Count == 0 ? "" : string.Join(KeySep, ordered.ToArray());
        }

        private static string KeyStr(int? n)
        {
            return n.HasValue ? n.Value.ToString(CultureInfo.InvariantCulture) : KeyNull;
        }

        private static List<PartData> ClonePartsList(List<PartData> src)
        {
            var dst = new List<PartData>(src.Count);
            for (int i = 0; i < src.Count; i++)
            {
                var p = src[i];
                dst.Add(new PartData { Label = p.Label, Score = p.Score, Reason = p.Reason, Short = p.Short, Origin = p.Origin, Net = p.Net });
            }
            return dst;
        }

        private List<string> OrderOwned(Ctx ctx, IEnumerable<string> names)
        {
            var want = new HashSet<string>();
            if (names != null)
                foreach (var n in names)
                    if (n != null && _db.Chips.ContainsKey(n)) want.Add(n);
            var res = new List<string>();
            for (int i = 0; i < ctx.KnownOwnedOrdered.Count; i++)
            {
                string n = ctx.KnownOwnedOrdered[i];
                if (want.Remove(n)) res.Add(n);
            }
            var extras = new List<string>();
            foreach (var n in want) extras.Add(n);
            extras.Sort(StringComparer.Ordinal);
            res.AddRange(extras);
            return res;
        }

        private static List<string> FilterChips(AdvisorDatabase db, IEnumerable<string> names)
        {
            var res = new List<string>();
            if (names == null) return res;
            foreach (var n in names)
                if (n != null && db.Chips.ContainsKey(n)) res.Add(n);
            return res;
        }

        private List<PartData> PartsOf(Ctx ctx, string chipName, List<string> owned, int? rnd, string mapName)
        {
            var ordered = OrderOwned(ctx, owned);
            string key = chipName + KeySep + OwnKey(ordered) + KeySep + KeyStr(rnd) + KeySep + (mapName ?? KeyNull);
            List<PartData> cached;
            if (ctx.Memo.Parts.TryGetValue(key, out cached)) return ClonePartsList(cached);
            ChipData chip;
            if (!_db.Chips.TryGetValue(chipName, out chip)) return new List<PartData>();
            var c = CloneCtx(ctx, ordered, rnd, mapName);
            var parts = ComputeParts(c, chipName, chip);
            ctx.Memo.Parts[key] = ClonePartsList(parts);
            return parts;
        }

        private double ScoreOf(Ctx ctx, string chipName, IEnumerable<string> owned, int? rnd, string mapName)
        {
            var ordered = OrderOwned(ctx, owned);
            string key = chipName + KeySep + OwnKey(ordered) + KeySep + KeyStr(rnd) + KeySep + (mapName ?? KeyNull);
            double v;
            if (ctx.Memo.Score.TryGetValue(key, out v)) return v;
            var parts = PartsOf(ctx, chipName, ordered, rnd, mapName);
            double s = 0;
            for (int i = 0; i < parts.Count; i++) s += parts[i].Score;
            ctx.Memo.Score[key] = s;
            return s;
        }

        private void PoolAndDists(Ctx ctx, List<string> ownedOrdered, string mapName, int star, string source, int? tier, bool reroll,
            List<ChipData> existingPool, out List<ChipData> pool, out Dictionary<string, double> left, out Dictionary<string, double> general,
            HashSet<string> exclude = null)
        {
            string exKey = "";
            if (exclude != null)
            {
                var exList = new List<string>(exclude);
                exList.Sort(StringComparer.Ordinal);
                exKey = KeySep + "x" + KeySep + OwnKey(exList);
            }
            string key = (ctx.HeroName ?? KeyNull) + KeySep + OwnKey(ownedOrdered) + KeySep + (mapName ?? KeyNull) + KeySep
                + star.ToString(CultureInfo.InvariantCulture) + KeySep + (source ?? KeyNull) + KeySep + KeyStr(tier) + KeySep
                + (reroll ? "1" : "0") + KeySep + (ctx.IsNormalDifficulty ? "n" : "h") + exKey;
            DistResult hit;
            if (ctx.Memo.Dists.TryGetValue(key, out hit))
            {
                pool = hit.Pool;
                left = hit.Left;
                general = hit.General;
                return;
            }
            pool = existingPool ?? PlayerPool(ctx, ownedOrdered, mapName, exclude);
            var schools = OwnedSchools(ctx, ownedOrdered);
            var dist = SlotDists(ctx, pool, schools, star, source, tier, reroll, ownedOrdered);
            var entry = new DistResult { Pool = pool, Left = dist.Left, General = dist.General, IsShared = true };
            ctx.Memo.Dists[key] = entry;
            left = entry.Left;
            general = entry.General;
        }

        private void SplitPicks(Ctx ctx, double count, out double ups, out double endless, out double rest)
        {
            var p = GetPicks(ctx);
            ups = Math.Min(LevelupsAhead(ctx), count);
            endless = Math.Min(p.Endless, count - ups);
            rest = count - ups - endless;
        }

        private List<SourceEntry> EndlessSources(Ctx ctx)
        {
            int star = Math.Max(0, Math.Min(3, ctx.Star));
            var l = new List<SourceEntry>();
            l.Add(new SourceEntry { Share = 1.0, Source = "task", Star = star, Tier = Math.Max(1, star) });
            return l;
        }

        private List<SourceEntry> SourcesFor(Ctx ctx, string mapName, int kind)
        {
            if (kind == 2) return EndlessSources(ctx);
            if (kind == 1) return MixedSources(ctx, mapName);
            return NextSources(ctx, mapName);
        }

        // ------------------------------------------------------------------ 锁流派

        private PartData LockSchoolPart(Ctx ctx, string chipName, ChipData chip)
        {
            double points = _db.LockSchoolScore;
            if (points == 0 || chip == null || string.IsNullOrEmpty(chip.School)) return null;
            int limit = _db.MaxSchools;
            var before = OwnedSchools(ctx, ctx.KnownOwnedOrdered);
            if (before.Count != 1 || before.Contains(chip.School)) return null;
            var afterNames = new List<string>(ctx.KnownOwnedOrdered);
            afterNames.Add(chipName);
            var after = OwnedSchools(ctx, afterNames);
            if (after.Count != limit) return null;
            for (int i = 0; i < ctx.PrefSchools.Count; i++)
                if (!after.Contains(ctx.PrefSchools[i])) return null;
            double picks = GetPicks(ctx).Total;
            if (picks <= 0) return null;
            int star = Math.Max(0, Math.Min(3, ctx.Star));
            double factor = star <= 1 ? 1.0 : (star == 2 ? 0.5 : 0.0);
            double score = points * factor * Math.Min(1.0, picks / 3.0);
            if (score < 0.5) return null;
            string[] schoolsOrder = { "星光", "治愈", "标记", "充能" };
            var locked = new List<string>();
            for (int i = 0; i < schoolsOrder.Length; i++)
                if (!after.Contains(schoolsOrder[i])) locked.Add(schoolsOrder[i]);
            string quotedAfter = QuoteAll(after);
            string gone = QuoteAll(locked);
            string reason = "选择后锁定" + quotedAfter + "流派，" + gone + "流派的筹码本局不再出现，之后" + quotedAfter + "流派的筹码出现率提高";
            return new PartData { Label = "锁流派", Score = score, Reason = reason, Origin = "lock_school", Short = "能锁定目标流派" };
        }

        private static string QuoteAll(List<string> names)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < names.Count; i++) sb.Append('「').Append(names[i]).Append('」');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ 收入折算

        private static string Fmt1(double v)
        {
            return v.ToString("F1", CultureInfo.InvariantCulture);
        }

        private double ReachRate(int k)
        {
            var t = _db.Reach;
            if (t.Count == 0) return 1.0;
            if (k <= 1) return t[0];
            if (k <= t.Count) return t[k - 1];
            return t[t.Count - 1] * Math.Pow(_db.ReachTail, k - t.Count);
        }

        private double RoundsAhead(int rnd, int cap)
        {
            double ahead = 0;
            for (int k = rnd + 1; k < cap; k++) ahead += ReachRate(k);
            if (ahead == 0) return 0.0;
            return ahead / ReachRate(rnd);
        }

        private double RewardsAhead(int rnd, int cap, int every)
        {
            double ahead = 0;
            for (int k = rnd + 1; k < cap; k++)
                if (k % every == 0) ahead += ReachRate(k);
            if (ahead == 0) return 0.0;
            return ahead / ReachRate(rnd);
        }

        private PartData IncomePart(Ctx ctx, ChipData chip, List<PartData> parts)
        {
            double starShare, coinShare;
            _db.Starlight.TryGetValue(chip.Name, out starShare);
            _db.Coins.TryGetValue(chip.Name, out coinShare);
            if (!(starShare != 0 || coinShare != 0)) return null;
            bool byTrait = AdvisorDatabase.Intersects(_db.ExemptTraits, ctx.Traits);
            bool economy = ctx.Traits.Contains(_db.EconomyTrait);
            var byOwned = new List<string>();
            if (starShare != 0 && !byTrait)
            {
                for (int i = 0; i < _db.ExemptOwned.Count; i++)
                    if (ctx.OwnedSet.Contains(_db.ExemptOwned[i].Key)) byOwned.Add(_db.ExemptOwned[i].Key);
            }
            if (byTrait || byOwned.Count > 0) starShare *= _db.ExemptFactor;
            double baseScore = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p.Score <= 0) continue;
                if (p.Label == "成长分") continue;
                if (p.Label == "玩家思路" && p.Score >= _db.CoreScore) continue;
                if (p.Origin == "scheme_core" || p.Origin == "大数据") continue;
                baseScore += p.Score;
            }
            if (baseScore <= 0) return null;
            int cap = CapShown(ctx);
            int capShown = CapShown(ctx);
            int? rnd = ctx.Round;
            double fStar = 1.0, fCoin = 1.0;
            double left = 0, rest = 0;
            var bits = new List<string>();
            if (rnd.HasValue)
            {
                int every = _db.RewardEvery;
                double refR = RewardsAhead(1, capShown, every);
                left = RewardsAhead(rnd.Value, cap, every);
                fStar = refR > 0 ? Math.Min(1.0, left / refR) : 0.0;
                refR = RoundsAhead(1, capShown);
                rest = RoundsAhead(rnd.Value, cap);
                fCoin = refR > 0 ? Math.Min(1.0, rest / refR) : 0.0;
            }
            if (rnd.HasValue)
            {
                if (starShare != 0) bits.Add("照一局通常的长度估，之后约还有 " + Fmt1(left) + " 次轮次奖励");
                if (coinShare != 0) bits.Add("照一局通常的长度估，之后约还有 " + Fmt1(rest) + " 轮");
                int late;
                if (_db.Late.TryGetValue(chip.Name, out late) && rnd.Value >= late && !economy)
                {
                    fStar *= _db.LateFactor;
                    fCoin *= _db.LateFactor;
                    bits.Add("第 " + late.ToString(CultureInfo.InvariantCulture) + " 轮起获得，星币兑现较晚，收入再减半");
                }
            }
            if (byOwned.Count > 0)
            {
                string why = "";
                for (int i = 0; i < _db.ExemptOwned.Count; i++)
                    if (_db.ExemptOwned[i].Key == byOwned[0]) { why = _db.ExemptOwned[i].Value; break; }
                bits.Add("已持有「" + byOwned[0] + "」，" + why + "，折算幅度减半");
            }
            double m = 1.0;
            if (ctx.Star >= 3 && !economy)
            {
                m = _db.AfterMaxStar;
                bits.Add("已达到 3 星，星币不再用于升星");
            }
            double loss = baseScore * (starShare * (1 - fStar * m) + coinShare * (1 - fCoin * m));
            if (loss < 0.5) return null;
            string kind = starShare != 0 && coinShare != 0 ? "星光和星币收入" : (starShare != 0 ? "星光收入" : "星币收入");
            string head = rnd.HasValue ? kind + "按剩余兑现次数折算：" : kind + "折算：";
            string shortText;
            if (!rnd.HasValue) shortText = "星币不再用于升星";
            else if (coinShare != 0)
            {
                double r1 = double.Parse(Fmt1(rest), CultureInfo.InvariantCulture);
                int n = (int)(r1 + 0.5);
                shortText = "收入约剩 " + n.ToString(CultureInfo.InvariantCulture) + " 轮";
            }
            else
            {
                double l1 = double.Parse(Fmt1(left), CultureInfo.InvariantCulture);
                int n = (int)(l1 + 0.5);
                shortText = "星光约剩 " + n.ToString(CultureInfo.InvariantCulture) + " 次兑现";
            }
            return new PartData
            {
                Label = "收入折算",
                Score = -loss,
                Reason = head + string.Join("；", bits.ToArray()),
                Origin = "income",
                Short = shortText,
            };
        }

        // ------------------------------------------------------------------ 队友调分

        private string MatesText(List<Teammate> matched, bool markBots)
        {
            int n = matched.Count;
            var heroes = new List<string>();
            for (int i = 0; i < matched.Count; i++)
                if (matched[i].Hero != null && !heroes.Contains(matched[i].Hero)) heroes.Add(matched[i].Hero);
            int bots = 0;
            for (int i = 0; i < matched.Count; i++) if (matched[i].Bot) bots++;
            if (heroes.Count > 0 && heroes.Count == n && n <= 2)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < matched.Count; i++)
                {
                    if (i > 0) sb.Append('、');
                    sb.Append(matched[i].Hero);
                    if (markBots && matched[i].Bot) sb.Append("（电脑）");
                }
                return sb.ToString();
            }
            if (markBots && bots > 0)
                return MatesText(matched, false) + (bots == n ? "（电脑）" : "（含电脑）");
            if (heroes.Count > 0) return heroes[0] + "等 " + n.ToString(CultureInfo.InvariantCulture) + " 名";
            return n.ToString(CultureInfo.InvariantCulture) + " 名";
        }

        private string MatesShort(string who, List<Teammate> matched, bool markBots)
        {
            return "配合队友：" + MatesText(matched, markBots) + (who == "bot" ? "（电脑）" : "");
        }

        private string FillMatesShort(string shortText, List<Teammate> matched, bool markBots)
        {
            return shortText.Replace("{mates}", MatesText(matched, markBots))
                .Replace("{n}", matched.Count.ToString(CultureInfo.InvariantCulture));
        }

        private void AddTeammateParts(Ctx ctx, string chipName, List<PartData> parts)
        {
            if (ctx.Teammates == null || ctx.Teammates.Count == 0) return;
            for (int ri = 0; ri < _db.TeammateRules.Count; ri++)
            {
                var rule = _db.TeammateRules[ri];
                if (!rule.Chips.Contains(chipName)) continue;
                if (rule.SelfHeroes.Count > 0 && (ctx.HeroName == null || !rule.SelfHeroes.Contains(ctx.HeroName))) continue;
                if (rule.SelfTraits.Count > 0 && !AdvisorDatabase.Intersects(rule.SelfTraits, ctx.Traits)) continue;
                var matched = new List<Teammate>();
                for (int i = 0; i < ctx.Teammates.Count; i++)
                {
                    var t = ctx.Teammates[i];
                    if (rule.Who == "human" && t.Bot) continue;
                    if (rule.Who == "bot" && !t.Bot) continue;
                    if (rule.Heroes.Count > 0 && (t.Hero == null || !rule.Heroes.Contains(t.Hero))) continue;
                    if (rule.Traits.Count > 0)
                    {
                        var hs = t.Hero != null ? _db.SynergyFor(t.Hero) : null;
                        if (hs == null) continue;
                        var tset = new HashSet<string>(hs.Traits);
                        if (!AdvisorDatabase.Intersects(rule.Traits, tset)) continue;
                    }
                    matched.Add(t);
                }
                int n = matched.Count;
                if (n < rule.MinCount) continue;
                double score = rule.Per * n;
                if (rule.Cap.HasValue)
                {
                    double cap = rule.Cap.Value;
                    score = Math.Max(-cap, Math.Min(cap, score));
                }
                var names = new List<string>();
                for (int i = 0; i < matched.Count; i++)
                {
                    var h = matched[i].Hero;
                    if (h != null && !names.Contains(h)) names.Add(h);
                }
                if (names.Count == 0) names.Add("角色待识别");
                string reason = rule.Reason.Replace("{n}", n.ToString(CultureInfo.InvariantCulture));
                reason = reason.Replace("「{mates}」", QuoteAll(names)).Replace("{mates}", string.Join("、", names.ToArray()));
                bool mark = rule.Who == "any";
                if (mark)
                {
                    mark = false;
                    for (int i = 0; i < matched.Count; i++) if (matched[i].Bot) { mark = true; break; }
                }
                string shortText = !string.IsNullOrEmpty(rule.Short)
                    ? FillMatesShort(rule.Short, matched, mark)
                    : MatesShort(rule.Who, matched, mark);
                parts.Add(new PartData { Label = "队友", Score = score, Reason = reason, Origin = rule.Who, Short = shortText });
            }
        }

        private bool HasHealSource(Ctx ctx, HashSet<string> ownedSet, HealKnifeData cfg)
        {
            foreach (var k in cfg.Layers.Keys)
                if (ownedSet.Contains(k)) return true;
            for (int i = 0; i < ctx.Teammates.Count; i++)
            {
                var t = ctx.Teammates[i];
                var hs = t.Hero != null ? _db.SynergyFor(t.Hero) : null;
                if (hs == null) continue;
                var tset = new HashSet<string>(hs.Traits);
                if (AdvisorDatabase.Intersects(cfg.HealerTraits, tset)) return true;
            }
            return false;
        }

        private List<NeedData> MateNeeds(Ctx ctx)
        {
            var needs = new List<NeedData>();
            for (int i = 0; i < ctx.Teammates.Count; i++)
            {
                var t = ctx.Teammates[i];
                if (t.Hero == null || t.Bot) continue;
                NeedData need;
                if (_db.NeedsByHero.TryGetValue(t.Hero, out need) && !needs.Contains(need)) needs.Add(need);
            }
            return needs;
        }

        private bool CanGive(NeedData need, string chipName, HashSet<string> traits)
        {
            for (int i = 0; i < need.Gives.Count; i++)
            {
                var g = need.Gives[i];
                if (!g.Chips.Contains(chipName)) continue;
                if (g.SelfTraits.Count == 0 || AdvisorDatabase.Intersects(g.SelfTraits, traits)) return true;
            }
            return false;
        }

        private bool LocksUselessSchool(Ctx ctx, string chipName)
        {
            ChipData chip;
            if (!_db.Chips.TryGetValue(chipName, out chip) || string.IsNullOrEmpty(chip.School)) return false;
            var before = OwnedSchools(ctx, ctx.KnownOwnedOrdered);
            if (before.Contains(chip.School)) return false;
            if (ctx.PrefSchools.Contains(chip.School)) return false;
            var afterNames = new List<string>(ctx.KnownOwnedOrdered);
            afterNames.Add(chipName);
            var after = OwnedSchools(ctx, afterNames);
            if (after.Count < _db.MaxSchools) return false;
            for (int i = 0; i < ctx.PrefSchools.Count; i++)
                if (!after.Contains(ctx.PrefSchools[i])) return true;
            return false;
        }

        private CandidateResult NeedSecond(Ctx ctx, List<CandidateResult> active, List<NeedData> needs, double? rerollValue)
        {
            var options = new List<CandidateResult>(active);
            int optionCount = options.Count + (rerollValue.HasValue ? 1 : 0);
            if (optionCount < 3) return null;
            // 按总分稳定降序（平局时按候选先后、刷新在后）
            var sorted = new List<CandidateResult>();
            var pool = new List<CandidateResult>(options);
            double rerollLeft = rerollValue.HasValue ? rerollValue.Value : double.NegativeInfinity;
            bool hasReroll = rerollValue.HasValue;
            while (pool.Count > 0 || hasReroll)
            {
                int bi = -1;
                double bv = 0;
                for (int i = 0; i < pool.Count; i++)
                {
                    double v = TieKey(pool[i].Total);
                    if (bi < 0 || v > bv) { bv = v; bi = i; }
                }
                bool pickReroll = hasReroll && (bi < 0 || TieKey(rerollLeft) > bv);
                if (pickReroll)
                {
                    sorted.Add(null); // 刷新占位
                    hasReroll = false;
                }
                else
                {
                    sorted.Add(pool[bi]);
                    pool.RemoveAt(bi);
                }
            }
            double first = sorted[0] != null ? sorted[0].Total : rerollValue.Value;
            double second = sorted[1] != null ? sorted[1].Total : rerollValue.Value;
            if (first - second < 0.02) return null;
            double line = _db.RecommendTotal;
            CandidateResult bestPick = null;
            double bestOwn = 0;
            List<NeedData> bestGivers = null;
            for (int i = 2; i < sorted.Count; i++)
            {
                var e = sorted[i];
                if (e == null) continue; // 刷新不参与 need_pick
                if (e.Unrecorded) continue;
                var givers = new List<NeedData>();
                for (int k = 0; k < needs.Count; k++)
                    if (CanGive(needs[k], e.Name, ctx.Traits)) givers.Add(needs[k]);
                if (givers.Count == 0) continue;
                double own = e.Total;
                for (int k = 0; k < e.Parts.Count; k++)
                    if (e.Parts[k].Label == "队友" && e.Parts[k].Score > 0) own -= e.Parts[k].Score;
                if (own < line || LocksUselessSchool(ctx, e.Name)) continue;
                if (bestPick == null || TieKey(own) > TieKey(bestOwn))
                {
                    bestPick = e;
                    bestOwn = own;
                    bestGivers = givers;
                }
            }
            if (bestPick == null) return null;
            double lift = second + Math.Min(1.0, (first - second) / 2.0) - bestPick.Total;
            var names = new List<string>();
            for (int i = 0; i < bestGivers.Count; i++) names.Add(bestGivers[i].Hero);
            var whatsList = new List<string>();
            for (int i = 0; i < bestGivers.Count; i++)
                if (!whatsList.Contains(bestGivers[i].What)) whatsList.Add(bestGivers[i].What);
            string whats = string.Join("、", whatsList.ToArray());
            var whys = new List<string>();
            for (int i = 0; i < bestGivers.Count; i++) whys.Add(bestGivers[i].Why);
            string reason = "队友" + QuoteAll(names) + "刚需" + whats + "（" + string.Join("；", whys.ToArray()) + "）；该筹码可提供，排在第二位，第一位仍按自身收益";
            string shortText = "配合队友：" + string.Join("、", names.ToArray()) + "刚需" + whats;
            bestPick.Parts.Add(new PartData { Label = "队友", Score = lift, Reason = reason, Origin = "need", Short = shortText });
            bestPick.Immediate += lift;
            bestPick.Total += lift;
            return bestPick;
        }

        // ------------------------------------------------------------------ 刷新（reroll）与方案排序

        private static List<double> Softmax(double[] values, double temperature)
        {
            var res = new List<double>();
            if (values == null || values.Length == 0) return res;
            if (temperature < 1e-6) temperature = 1e-6;
            double top = double.NegativeInfinity;
            for (int i = 0; i < values.Length; i++) if (values[i] > top) top = values[i];
            var weights = new double[values.Length];
            double total = 0;
            for (int i = 0; i < values.Length; i++)
            {
                weights[i] = Math.Exp((values[i] - top) / temperature);
                total += weights[i];
            }
            for (int i = 0; i < values.Length; i++) res.Add(total > 0 ? weights[i] / total : 0);
            return res;
        }

        private static string Fmt0(double v)
        {
            double r = Math.Round(v, MidpointRounding.ToEven);
            if (r == 0) r = 0; // 避免负零
            return r.ToString("0", CultureInfo.InvariantCulture);
        }

        private void RerollSplit(Ctx ctx, out int kept, out int spare)
        {
            int rerolls = Math.Max(0, ctx.Rerolls);
            kept = KeepCount(rerolls, GetPicks(ctx).Total, ctx.RerollsKnown);
            spare = rerolls - kept;
        }

        private int RerollChain(Ctx ctx)
        {
            int kept, spare;
            RerollSplit(ctx, out kept, out spare);
            return spare >= 1 ? spare : 1;
        }

        private double RerollCost(Ctx ctx)
        {
            if (ctx.Rerolls <= 0 || GetPicks(ctx).Total <= 0) return 0.0;
            int kept, spare;
            RerollSplit(ctx, out kept, out spare);
            if (spare >= 1) return 0.0;
            return _db.RerollCostGain * Harmonic(GetPicks(ctx).Total / (double)ctx.Rerolls);
        }

        private List<RerollDistData> GetRerollDists(Ctx ctx, List<string> offer)
        {
            string key = OwnKey(offer);
            List<RerollDistData> cached;
            if (ctx.Memo.Reroll.TryGetValue(key, out cached)) return cached;
            var ownedOrdered = OrderOwned(ctx, ctx.KnownOwnedOrdered);
            var exclude = new HashSet<string>();
            for (int i = 0; i < offer.Count; i++) exclude.Add(offer[i]);
            string source = ctx.Source != null ? ctx.Source : "levelup";
            var list = new List<RerollDistData>();
            for (int mi = 0; mi < ctx.Maps.Count; mi++)
            {
                string m = ctx.Maps[mi];
                List<ChipData> pool;
                Dictionary<string, double> left, general;
                PoolAndDists(ctx, ownedOrdered, m, ctx.Star, source, null, true, null, out pool, out left, out general, exclude);
                if (pool == null || pool.Count == 0) continue;
                var value = new Dictionary<string, double>();
                for (int i = 0; i < pool.Count; i++)
                {
                    string name = pool[i].Name;
                    value[name] = ScoreOf(ctx, name, ownedOrdered, ctx.StateRound, m) + LookaheadOn(ctx, name, ownedOrdered, m);
                }
                list.Add(new RerollDistData { Left = left, General = general, Value = value });
            }
            ctx.Memo.Reroll[key] = list;
            return list;
        }

        private static double ProbAbove(Dictionary<string, double> left, Dictionary<string, double> general, Dictionary<string, double> value, double threshold)
        {
            var names = new List<string>();
            if (general != null) foreach (var kv in general) names.Add(kv.Key);
            if (left != null) foreach (var kv in left) if (general == null || !general.ContainsKey(kv.Key)) names.Add(kv.Key);
            var vals = new Dictionary<string, double>();
            for (int i = 0; i < names.Count; i++)
            {
                double v;
                value.TryGetValue(names[i], out v);
                vals[names[i]] = v;
            }
            names.Sort(delegate (string a, string b)
            {
                double va = vals[a], vb = vals[b];
                if (va < vb) return -1;
                if (va > vb) return 1;
                return string.CompareOrdinal(a, b);
            });
            double line = TieKey(threshold);
            double prev = 0.0, fLeft = 0.0, fGen = 0.0, below = 0.0;
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i];
                if (TieKey(vals[n]) > line) break;
                double pGen, pLeft;
                if (general != null && general.TryGetValue(n, out pGen)) fGen += pGen;
                double g;
                if (left == null) g = fGen * fGen * fGen;
                else
                {
                    if (left.TryGetValue(n, out pLeft)) fLeft += pLeft;
                    g = fLeft * fGen * fGen;
                }
                below = g;
                prev = g;
            }
            return 1 - below;
        }

        private static double RerollPBetterFrom(List<RerollDistData> dists, double total, int chain)
        {
            if (dists == null || dists.Count == 0) return 0.0;
            double sum = 0.0;
            for (int i = 0; i < dists.Count; i++)
            {
                var d = dists[i];
                double p = ProbAbove(d.Left, d.General, d.Value, total);
                sum += chain == 1 ? p : 1 - Math.Pow(1 - p, chain);
            }
            return Math.Min(1.0, Math.Max(0.0, sum / dists.Count));
        }

        private double RerollPBetter(Ctx ctx, List<string> offer, double total)
        {
            var dists = GetRerollDists(ctx, offer);
            return RerollPBetterFrom(dists, total, RerollChain(ctx));
        }

        private RerollEvalData EvalReroll(Ctx ctx, List<string> offer, double bestTotal)
        {
            if (ctx.Rerolls <= 0) return null;
            int chain = RerollChain(ctx);
            var dists = GetRerollDists(ctx, offer);
            if (dists == null || dists.Count == 0) return null;
            double expected = 0.0;
            for (int i = 0; i < dists.Count; i++)
            {
                var d = dists[i];
                double worth = ExpectedBest(d.Left, d.General, d.Value);
                for (int c = 1; c < chain; c++)
                    worth = ExpectedMaxWith(d.Left, d.General, d.Value, worth);
                expected += worth;
            }
            expected /= dists.Count;
            double cost = RerollCost(ctx);
            double pBetter = RerollPBetterFrom(dists, bestTotal, chain);
            int kept, spare;
            RerollSplit(ctx, out kept, out spare);
            return new RerollEvalData
            {
                Expected = expected,
                Cost = cost,
                Value = expected - cost,
                PBetter = pBetter,
                Chain = chain,
                Kept = kept,
                Spare = spare,
                Need = PicksNeeding(GetPicks(ctx).Total),
                Known = ctx.RerollsKnown,
            };
        }

        private void FillRerollInfo(Ctx ctx, AdvisorResult result, RerollEvalData re, int top, bool rerollBest)
        {
            var info = result.Reroll;
            info.HasReroll = true;
            info.Expected = re.Expected;
            info.Cost = re.Cost;
            info.Value = re.Value;
            info.PBetter = re.PBetter;
            info.Percent = re.Percent;
            info.ShownPercent = re.ShownPercent;
            info.Chain = re.Chain;
            info.Kept = re.Kept;
            info.Spare = re.Spare;
            info.Need = re.Need;
            info.Known = re.Known;
            info.IsTop = rerollBest;

            string chainNote = re.Chain > 1 ? "（按最多连续刷新 " + re.Chain.ToString(CultureInfo.InvariantCulture) + " 次估计）" : "";
            string costNote = "";
            if (re.Kept > 0 && re.Spare > 0)
            {
                int need = re.Need > 0 ? Math.Min(re.Need, re.Kept) : re.Kept;
                string margin = re.Kept > need ? "，另多留 " + (re.Kept - need).ToString(CultureInfo.InvariantCulture) + " 次以防估少" : "";
                costNote = "（之后的三选一按 " + need.ToString(CultureInfo.InvariantCulture) + " 次留刷新" + margin
                    + "，共留 " + re.Kept.ToString(CultureInfo.InvariantCulture) + " 次；多出来的 "
                    + re.Spare.ToString(CultureInfo.InvariantCulture) + " 次不计代价）";
            }
            else if (!re.Known && re.Kept > 0)
            {
                costNote = "（剩余刷新次数没读出来，按一次都没用过估计，不按多出来的刷新算）";
            }
            info.Reason = "刷新后新的三个候选筹码里最高总分的期望值约 " + Fmt0(re.Expected) + chainNote
                + "，扣除刷新代价 " + Fmt0(re.Cost) + costNote + " 后为 " + Fmt0(re.Value);

            var tags = new List<string>();
            CandidateResult bestChip = (top >= 0 && top < result.Candidates.Count) ? result.Candidates[top] : null;
            bool free = re.Cost < 0.5;
            if (bestChip != null)
            {
                string name = bestChip.Name;
                double diff = re.Value - bestChip.Total;
                const double REROLL_EVEN = 0.5;
                string verdict;
                if (diff >= REROLL_EVEN) verdict = "better";
                else if (diff <= -REROLL_EVEN) verdict = "worse";
                else if (TieKey(re.Value) > TieKey(bestChip.Total)) verdict = "even_better";
                else if (TieKey(re.Value) < TieKey(bestChip.Total)) verdict = "even_worse";
                else verdict = "even";
                if (verdict == "better") tags.Add("预计优于" + name);
                else if (verdict == "worse") tags.Add("预计不如" + name);
                else if (verdict == "even_better") tags.Add("与" + name + "相当（略优）");
                else if (verdict == "even_worse") tags.Add("与" + name + "相当（略差）");
                else tags.Add("与" + name + "相当");
                int shown = ShownInt(re.PBetter);
                bool conflict;
                if (diff <= -REROLL_EVEN) conflict = shown >= 50;
                else if (diff >= REROLL_EVEN) conflict = shown < 50;
                else conflict = false;
                bool hidden = conflict || (Math.Abs(diff) < REROLL_EVEN && (shown <= 20 || shown >= 80));
                if (!hidden) tags.Add(ChanceText(re.PBetter) + " 概率刷出优于" + name + "的筹码");
            }
            if (!free) tags.Add("消耗 1 次刷新");
            else if (re.Kept > 0 && re.Spare > 0)
                tags.Add("留 " + re.Kept.ToString(CultureInfo.InvariantCulture) + " 次，多出 " + re.Spare.ToString(CultureInfo.InvariantCulture) + " 次不必留");
            else if (re.Need > 0) tags.Add("之后几乎无需保留刷新");
            else tags.Add("之后无需保留刷新");
            info.Tags = tags;
        }

        private static void SortIndices(List<int> list, Comparison<int> cmp)
        {
            // 插入排序，稳定
            for (int i = 1; i < list.Count; i++)
            {
                int cur = list[i];
                int j = i - 1;
                while (j >= 0 && cmp(cur, list[j]) < 0)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = cur;
            }
        }

        /// <summary>
        /// 自定义筹码方案（简化版）：分值照参考方案口径（档位代替特性/自动层、目标流派、锁定保护、被锁流派按不选，
        /// 前瞻/收入折算/组合/队友/难度照常），先后按档位（必选 > 推荐 > 可选 > 未标记 > 不选 > 被锁的其他流派），
        /// 同档内标了档位的按顺位、未标记按总分。未实现参考 scheme_rank 的：收入降档、同档档位前瞻对调、
        /// 「选了之后拿不到」的往后排、同系列接近对调、队友刚需排第二、刷新行（按档位比较）。
        /// </summary>
        private void EvaluateScheme(Ctx ctx, AdvisorResult result, List<int> active, List<PlaceInfo> places)
        {
            if (active.Count == 0) return;
            var cands = new List<int>(active);
            SortIndices(cands, delegate (int a, int b)
            {
                int ca = PlaceClass(places[a]), cb = PlaceClass(places[b]);
                if (ca != cb) return ca < cb ? -1 : 1;
                var pa = places[a];
                var pb = places[b];
                if (pa.Kind == "marked" && pb.Kind == "marked" && pa.Rank != pb.Rank)
                    return pa.Rank < pb.Rank ? -1 : 1;
                double va = TieKey(result.Candidates[a].Total), vb = TieKey(result.Candidates[b].Total);
                if (va != vb) return va > vb ? -1 : 1;
                return a < b ? -1 : (a > b ? 1 : 0);
            });
            var order = new List<int>(cands);
            for (int i = 0; i < result.Candidates.Count; i++)
                if (!cands.Contains(i)) order.Add(i);
            result.Order = new List<int>(order);
            result.TopIndex = cands[0];
            result.Candidates[cands[0]].IsTop = true;
            result.Best = result.Candidates[cands[0]].Name;

            for (int i = 0; i < result.Candidates.Count; i++) result.Candidates[i].Percent = 0;
            var options = new List<int>();
            for (int i = 0; i < order.Count; i++)
                if (!result.Candidates[order[i]].Superseded) options.Add(order[i]);
            if (options.Count > 0)
            {
                int first = options[0];
                int firstLevel = PlaceLevel(places[first]);
                if (firstLevel == 4)
                {
                    result.Candidates[first].Percent = 1.0;
                }
                else
                {
                    bool allZero = true;
                    for (int i = 0; i < options.Count; i++)
                        if (PlaceLevel(places[options[i]]) != 0) { allZero = false; break; }
                    if (!allZero)
                    {
                        var eligible = new List<int>();
                        for (int i = 0; i < options.Count; i++)
                            if (PlaceLevel(places[options[i]]) > 0) eligible.Add(options[i]);
                        var vals = new double[eligible.Count];
                        for (int i = 0; i < eligible.Count; i++) vals[i] = result.Candidates[eligible[i]].Total;
                        var shares = Softmax(vals, _db.SoftmaxTemperature);
                        shares.Sort(delegate (double x, double y) { return y.CompareTo(x); });
                        for (int i = 0; i < eligible.Count && i < shares.Count; i++)
                            result.Candidates[eligible[i]].Percent = shares[i];
                    }
                }
            }
            var nonSup = new List<int>();
            for (int i = 0; i < result.Candidates.Count; i++)
                if (!result.Candidates[i].Superseded) nonSup.Add(i);
            ApplyShownPercents(result.Candidates, nonSup, null);
            if (ctx.IsNormalDifficulty) result.Notes.Add("筹码概率按普通难度计算");
        }

        // ------------------------------------------------------------------ 概率型预判

        private static int ShownInt(double p)
        {
            return (int)Math.Round(p * 100.0, MidpointRounding.ToEven);
        }

        private static string Pct(double p)
        {
            return ShownInt(p).ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static string ChanceText(double p)
        {
            int s = ShownInt(p);
            if (s <= 0) return "不到 1%";
            if (s >= 100) return "超过 99%";
            return s.ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static string AboutChance(double p)
        {
            int s = ShownInt(p);
            return (s > 0 && s < 100) ? ("约 " + s.ToString(CultureInfo.InvariantCulture) + "%") : ChanceText(p);
        }

        private static double AppearProb(Dictionary<string, double> left, Dictionary<string, double> general, string name)
        {
            double p;
            if (general == null || !general.TryGetValue(name, out p)) p = 0.0;
            if (left == null) return 1 - Math.Pow(1 - p, 3);
            double lv;
            if (!left.TryGetValue(name, out lv)) lv = 0.0;
            return 1 - (1 - lv) * Math.Pow(1 - p, 2);
        }

        private static double AppearProbMix(List<DistEntry> dists, string name)
        {
            if (dists.Count == 1) return AppearProb(dists[0].Left, dists[0].General, name);
            double s = 0;
            for (int i = 0; i < dists.Count; i++) s += dists[i].Share * AppearProb(dists[i].Left, dists[i].General, name);
            return s;
        }

        private static double ExpectedBestMix(List<DistEntry> dists, Dictionary<string, double> value)
        {
            if (dists.Count == 1) return ExpectedBest(dists[0].Left, dists[0].General, value);
            double s = 0;
            for (int i = 0; i < dists.Count; i++) s += dists[i].Share * ExpectedBest(dists[i].Left, dists[i].General, value);
            return s;
        }

        private double TakeChance(Ctx ctx, List<string> owned, List<string> take, List<string> maps)
        {
            double n = GetPicks(ctx).Total;
            if (take == null || take.Count == 0 || n <= 0) return 0.0;
            double ups, endless, rest;
            SplitPicks(ctx, n, out ups, out endless, out rest);
            var per = new List<double>();
            for (int mi = 0; mi < maps.Count; mi++)
            {
                string m = maps[mi];
                var groupCounts = new List<double>();
                var groupSources = new List<List<SourceEntry>>();
                if (ups > 0) { groupCounts.Add(ups); groupSources.Add(LevelupSources(ctx)); }
                if (endless > 0) { groupCounts.Add(endless); groupSources.Add(EndlessSources(ctx)); }
                if (rest > 0) { groupCounts.Add(rest); groupSources.Add(MixedSources(ctx, m)); }
                List<ChipData> pool = null;
                double miss = 1.0;
                bool empty = false;
                for (int gi = 0; gi < groupCounts.Count; gi++)
                {
                    double one = 0.0;
                    var sources = groupSources[gi];
                    for (int si = 0; si < sources.Count; si++)
                    {
                        var src = sources[si];
                        Dictionary<string, double> left, general;
                        PoolAndDists(ctx, owned, m, src.Star, src.Source, src.Tier, false, pool, out pool, out left, out general);
                        if (pool == null || pool.Count == 0) { empty = true; break; }
                        double each = 1.0;
                        for (int k = 0; k < take.Count; k++)
                            each *= 1 - AppearProb(left, general, take[k]);
                        one += src.Share * each;
                    }
                    if (empty) break;
                    miss *= Math.Pow(one, groupCounts[gi]);
                }
                if (empty || pool == null || pool.Count == 0) continue;
                per.Add(1 - miss);
            }
            if (per.Count == 0) return 0.0;
            double sum = 0;
            for (int i = 0; i < per.Count; i++) sum += per[i];
            return sum / per.Count;
        }

        private List<string> ChanceMaps(Ctx ctx, string mapName)
        {
            if (mapName != null)
            {
                var one = new List<string>();
                one.Add(mapName);
                return one;
            }
            return ctx.Maps;
        }

        private double KnifeChance(Ctx ctx, string name, HashSet<string> ownedSet, HealKnifeData cfg, string mapName)
        {
            var maps = ChanceMaps(ctx, mapName);
            var owned = OrderOwned(ctx, ownedSet);
            string mk = (name ?? KeyNull) + KeySep + OwnKey(owned) + KeySep + (mapName ?? KeyNull) + KeySep + OwnKey(OrderOwned(ctx, maps));
            double cached;
            if (ctx.Memo.Knife.TryGetValue(mk, out cached)) return cached;
            double line = _db.RecommendTotal;
            var take = new List<string>();
            var knivesSorted = new List<string>(cfg.Knives);
            knivesSorted.Sort(StringComparer.Ordinal);
            for (int i = 0; i < knivesSorted.Count; i++)
            {
                string k = knivesSorted[i];
                if (!_db.Chips.ContainsKey(k) || ownedSet.Contains(k)) continue;
                var ownedPlus = new List<string>(owned);
                ownedPlus.Add(name);
                if (ScoreOf(ctx, k, ownedPlus, ctx.StateRound, ctx.StateMap) >= line) take.Add(k);
            }
            double p = TakeChance(ctx, owned, take, maps);
            ctx.Memo.Knife[mk] = p;
            return p;
        }

        private double HealChance(Ctx ctx, string name, HashSet<string> ownedSet, string mapName)
        {
            var maps = ChanceMaps(ctx, mapName);
            var owned = OrderOwned(ctx, ownedSet);
            string mk = (name ?? KeyNull) + KeySep + OwnKey(owned) + KeySep + (mapName ?? KeyNull) + KeySep + OwnKey(OrderOwned(ctx, maps));
            double cached;
            if (ctx.Memo.Heal.TryGetValue(mk, out cached)) return cached;
            var cfg = _db.HealKnife;
            var ownedPlus = new List<string>(owned);
            ownedPlus.Add(name);
            double line = _db.RecommendTotal;
            var take = new List<string>();
            var healKeys = new List<string>(cfg.Layers.Keys);
            healKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < healKeys.Count; i++)
            {
                string h = healKeys[i];
                if (!_db.Chips.ContainsKey(h) || ownedPlus.Contains(h)) continue;
                if (ScoreOf(ctx, h, ownedPlus, ctx.StateRound, ctx.StateMap) >= line) take.Add(h);
            }
            double p = TakeChance(ctx, ownedPlus, take, maps);
            ctx.Memo.Heal[mk] = p;
            return p;
        }

        private double PartnerChance(Ctx ctx, string name, HashSet<string> partners, HashSet<string> ownedSet, string mapName)
        {
            var maps = ChanceMaps(ctx, mapName);
            var owned = OrderOwned(ctx, ownedSet);
            var partnerSorted = new List<string>(partners);
            partnerSorted.Sort(StringComparer.Ordinal);
            string mk = (name ?? KeyNull) + KeySep + OwnKey(partnerSorted) + KeySep + OwnKey(owned) + KeySep + (mapName ?? KeyNull) + KeySep + OwnKey(OrderOwned(ctx, maps));
            double cached;
            if (ctx.Memo.Partner.TryGetValue(mk, out cached)) return cached;
            var ownedPlus = new List<string>(owned);
            ownedPlus.Add(name);
            double line = _db.RecommendTotal;
            var take = new List<string>();
            for (int i = 0; i < partnerSorted.Count; i++)
            {
                string k = partnerSorted[i];
                if (!_db.Chips.ContainsKey(k) || ownedSet.Contains(k)) continue;
                if (ScoreOf(ctx, k, ownedPlus, ctx.StateRound, ctx.StateMap) >= line) take.Add(k);
            }
            double p = TakeChance(ctx, ownedPlus, take, maps);
            ctx.Memo.Partner[mk] = p;
            return p;
        }

        private List<PartData> HealParts(Ctx ctx, string chipName, List<RuleData> positive, Dictionary<RuleData, double> shares)
        {
            var res = new List<PartData>();
            var cfg = ctx.HealKnife;
            if (!ctx.HealKnifeActive || cfg == null) return res;
            if (!cfg.Knives.Contains(chipName)) return res;
            if (AdvisorDatabase.Intersects(cfg.ExcludeTraits, ctx.Traits)) return res;
            RuleData rule = null;
            for (int i = 0; i < positive.Count; i++)
            {
                if (cfg.Traits.Contains(positive[i].Origin)) { rule = positive[i]; break; }
            }
            double counted = 0.0;
            if (rule != null) shares.TryGetValue(rule, out counted);
            if (counted <= 0) return res;
            if (HasHealSource(ctx, ctx.OwnedSet, cfg)) return res;
            var adv = HealAdvancePart(ctx, chipName, cfg);
            if (adv != null) res.Add(adv);
            var disc = HealDiscountPart(ctx, chipName, counted, cfg);
            if (disc != null) res.Add(disc);
            return res;
        }

        private PartData HealAdvancePart(Ctx ctx, string chipName, HealKnifeData cfg)
        {
            if (_db.SchoolBuildSchools.Count == 0) return null;
            double maxScore = double.NegativeInfinity;
            bool any = false;
            for (int i = 0; i < _db.Combos.Count; i++)
            {
                var c = _db.Combos[i];
                if (!cfg.Combos.Contains(c.Name)) continue;
                if (!c.Owned.Contains(chipName)) continue;
                if (!c.AppliesTo(ctx.HeroName, ctx.Traits)) continue;
                if (!any || c.Score > maxScore) maxScore = c.Score;
                any = true;
            }
            if (!any) return null;
            double p = HealChance(ctx, chipName, ctx.OwnedSet, ctx.MapName);
            double score = p * maxScore * _db.SchoolBuildFactor;
            if (score < 0.5) return null;
            return new PartData
            {
                Label = "组合",
                Score = score,
                Reason = "预计之后获得治愈来源的概率" + AboutChance(p) + "：美工刀在生命值为满时按治愈层数增加攻击力，治愈来源提供治愈层数",
                Origin = "heal_advance",
                Short = "之后获得治愈来源 " + ChanceText(p),
            };
        }

        private PartData HealDiscountPart(Ctx ctx, string chipName, double counted, HealKnifeData cfg)
        {
            // 要尽量保住推荐流派的角色：美工刀属于要保的流派时，推荐流派的加分一并折算
            if (ctx.KeptSchools.Count > 0 && !ctx.SchoolSkip.Contains(chipName))
            {
                ChipData chip;
                if (_db.Chips.TryGetValue(chipName, out chip) && !string.IsNullOrEmpty(chip.School) && ctx.KeptSchools.Contains(chip.School))
                    counted += _db.SchoolScore;
            }
            double p = HealChance(ctx, chipName, ctx.OwnedSet, ctx.MapName);
            double loss = counted * (1 - p);
            if (loss < 0.5) return null;
            return new PartData
            {
                Label = "组合",
                Score = -loss,
                Reason = "尚未持有治愈来源，之后获得治愈来源的概率" + AboutChance(p) + "：美工刀需生命值为满才生效，收益按该概率折算",
                Origin = "heal_discount",
                Short = "尚无治愈来源，难以保持满血",
            };
        }

        private PartData KnifeAnticipationPart(Ctx ctx, string chipName, ComboData combo, HealKnifeData cfg)
        {
            double p = KnifeChance(ctx, chipName, ctx.OwnedSet, cfg, ctx.MapName);
            double score = p * LayerValue(chipName, 1, cfg, combo.Score) * cfg.AnticipationFactor;
            if (score < 0.5) return null;
            int shown = ShownInt(p);
            string pct = shown.ToString(CultureInfo.InvariantCulture) + "%";
            return new PartData
            {
                Label = "组合",
                Score = score,
                Reason = "预计之后获得美工刀的概率约 " + pct + "：美工刀在生命值为满时按治愈层数增加攻击力，该筹码提供治愈层数",
                Origin = combo.Name,
                Short = "之后获得美工刀 " + pct,
            };
        }

        private PartData SchoolAnticipationPart(Ctx ctx, string chipName, ChipData chip)
        {
            if (_db.SchoolBuildSchools.Count == 0 || chip == null) return null;
            string school = chip.School;
            if (string.IsNullOrEmpty(school) || !_db.SchoolBuildSchools.Contains(school)) return null;
            foreach (var o in ctx.OwnedSet)
            {
                ChipData oc;
                if (_db.Chips.TryGetValue(o, out oc) && oc.School == school) return null;
            }
            var combos = new List<ComboData>();
            for (int i = 0; i < _db.Combos.Count; i++)
            {
                var c = _db.Combos[i];
                if (!c.Owned.Contains(chipName)) continue;
                if (!c.AppliesTo(ctx.HeroName, ctx.Traits)) continue;
                bool ok = false;
                for (int k = 0; k < c.Chips.Count; k++)
                {
                    string x = c.Chips[k];
                    ChipData xc;
                    if (_db.Chips.TryGetValue(x, out xc) && xc.School == school && x != chipName && !ctx.OwnedSet.Contains(x)) { ok = true; break; }
                }
                if (ok) combos.Add(c);
            }
            if (combos.Count == 0) return null;
            double value = double.NegativeInfinity;
            for (int i = 0; i < combos.Count; i++) if (combos[i].Score > value) value = combos[i].Score;
            var partners = new HashSet<string>();
            for (int i = 0; i < combos.Count; i++)
            {
                var c = combos[i];
                for (int k = 0; k < c.Chips.Count; k++)
                {
                    string x = c.Chips[k];
                    ChipData xc;
                    if (_db.Chips.TryGetValue(x, out xc) && xc.School == school && x != chipName && !ctx.OwnedSet.Contains(x))
                        partners.Add(x);
                }
            }
            double p = PartnerChance(ctx, chipName, partners, ctx.OwnedSet, ctx.MapName);
            double score = p * value * _db.SchoolBuildFactor;
            if (score < 0.5) return null;
            return new PartData
            {
                Label = "组合",
                Score = score,
                Reason = "预计之后获得配套" + school + "筹码的概率约 " + Pct(p) + "：持有该筹码后，配套筹码的" + school + "效果可持续触发",
                Origin = "school_build",
                Short = "之后获得配套筹码 " + Pct(p),
            };
        }

        // ------------------------------------------------------------------ 前瞻

        private double LookaheadTimes(Ctx ctx)
        {
            var picks = GetPicks(ctx);
            int star = Math.Max(0, Math.Min(3, ctx.Star));
            double lp = star < _db.LookaheadPicks.Length ? _db.LookaheadPicks[star] : 1.0;
            return Math.Max(0.0, Math.Min(lp, picks.Total));
        }

        private int LookaheadSourceKey(Ctx ctx, bool mixed, bool endless)
        {
            if (!(mixed || endless)) return 0;
            int star = Math.Max(0, Math.Min(3, ctx.Star));
            bool hasEndless = GetPicks(ctx).Endless != 0;
            if (star >= 3 && endless == hasEndless) return 0;
            return endless ? 2 : 1;
        }

        private int? NextRound(Ctx ctx)
        {
            return ctx.StateRound.HasValue ? (int?)(ctx.StateRound.Value + _db.LookaheadRoundAdvance) : null;
        }

        private FutureSetup GetFutureSetup(Ctx ctx, List<string> owned, string mapName, bool mixed, bool endless)
        {
            int kind = LookaheadSourceKey(ctx, mixed, endless);
            var ordered = OrderOwned(ctx, owned);
            string key = OwnKey(ordered) + KeySep + (mapName ?? KeyNull) + KeySep + kind.ToString(CultureInfo.InvariantCulture);
            FutureSetup setup;
            if (ctx.Memo.Setup.TryGetValue(key, out setup)) return setup;
            int? rnd = NextRound(ctx);
            List<ChipData> pool = null;
            var dists = new List<DistEntry>();
            var sources = SourcesFor(ctx, mapName, kind);
            for (int i = 0; i < sources.Count; i++)
            {
                var src = sources[i];
                Dictionary<string, double> left, general;
                PoolAndDists(ctx, ordered, mapName, src.Star, src.Source, src.Tier, false, pool, out pool, out left, out general);
                dists.Add(new DistEntry { Share = src.Share, Left = left, General = general });
            }
            if (pool == null) pool = new List<ChipData>();
            var value = PoolScores(ctx, ctx.KnownOwnedOrdered, rnd, mapName, pool);
            setup = new FutureSetup { Pool = pool, Dists = dists, Value = value };
            ctx.Memo.Setup[key] = setup;
            return setup;
        }

        private Dictionary<string, double> PoolScores(Ctx ctx, List<string> ownedArg, int? rnd, string mapName, List<ChipData> pool)
        {
            var ordered = OrderOwned(ctx, ownedArg);
            string key = (mapName ?? KeyNull) + KeySep + KeyStr(rnd) + KeySep + OwnKey(ordered);
            Dictionary<string, double> table;
            if (!ctx.Memo.Values.TryGetValue(key, out table))
            {
                table = new Dictionary<string, double>();
                ctx.Memo.Values[key] = table;
            }
            var outv = new Dictionary<string, double>();
            for (int i = 0; i < pool.Count; i++)
            {
                string name = pool[i].Name;
                double value;
                if (!table.TryGetValue(name, out value))
                {
                    value = ScoreOf(ctx, name, ordered, rnd, mapName);
                    table[name] = value;
                }
                outv[name] = value;
            }
            return outv;
        }

        private FutureSetup SetupOf(Ctx ctx, List<string> owned, string mapName, int kind)
        {
            if (kind == 2) return GetFutureSetup(ctx, owned, mapName, false, true);
            return GetFutureSetup(ctx, owned, mapName, kind == 1, false);
        }

        private double? EndlessAdjusted(Ctx ctx, List<string> orderedOwned, string zero, string mapName, List<string> gone)
        {
            string key = OwnKey(orderedOwned) + KeySep + (zero ?? KeyNull) + KeySep + (mapName ?? KeyNull);
            double? cached;
            if (ctx.Memo.Endless.TryGetValue(key, out cached)) return cached;
            double? val = EndlessValue(ctx, NextRound(ctx), mapName, gone, zero);
            ctx.Memo.Endless[key] = val;
            return val;
        }

        private double? EndlessValue(Ctx ctx, int? rnd, string mapName, List<string> gone, string zero)
        {
            string endlessChip = _db.EndlessChip;
            var items = PartsOf(ctx, endlessChip, ctx.KnownOwnedOrdered, rnd, mapName);
            int at = -1;
            for (int i = 0; i < items.Count; i++)
                if (items[i].Origin == "endless_cycle") { at = i; break; }
            if (at < 0) return null;
            var replacement = EndlessParts(ctx, endlessChip, ctx.KnownOwnedOrdered, rnd, mapName, gone, zero);
            items[at] = replacement;
            double s = 0;
            for (int i = 0; i < items.Count; i++) s += items[i].Score;
            return s;
        }

        private double Future(Ctx ctx, List<string> owned, string zero, string mapName, bool mixed, bool endless)
        {
            int kind = LookaheadSourceKey(ctx, mixed, endless);
            var ordered = OrderOwned(ctx, owned);
            string key = OwnKey(ordered) + KeySep + (zero ?? KeyNull) + KeySep + (mapName ?? KeyNull) + KeySep + kind.ToString(CultureInfo.InvariantCulture);
            double cached;
            if (ctx.Memo.Future.TryGetValue(key, out cached)) return cached;
            var setup = SetupOf(ctx, ordered, mapName, kind);
            var value = new Dictionary<string, double>(setup.Value);
            double zv;
            if (zero != null && value.TryGetValue(zero, out zv)) value[zero] = 0.0;
            string endlessChip = _db.EndlessChip;
            var knownSet = new HashSet<string>(ctx.KnownOwnedOrdered);
            var gone = new List<string>();
            for (int i = 0; i < ordered.Count; i++)
                if (!knownSet.Contains(ordered[i])) gone.Add(ordered[i]);
            double ev;
            if (value.TryGetValue(endlessChip, out ev) && endlessChip != zero && (gone.Count > 0 || zero != null))
            {
                double? adjusted = EndlessAdjusted(ctx, ordered, zero, mapName, gone);
                if (adjusted.HasValue) value[endlessChip] = adjusted.Value;
            }
            double res = ExpectedBestMix(setup.Dists, value);
            ctx.Memo.Future[key] = res;
            return res;
        }

        private bool LockedOut(Ctx ctx, string name, List<string> owned)
        {
            ChipData chip;
            if (!_db.Chips.TryGetValue(name, out chip) || string.IsNullOrEmpty(chip.School)) return false;
            var before = OwnedSchools(ctx, owned);
            return !before.Contains(chip.School) && before.Count >= _db.MaxSchools;
        }

        private double LookaheadValue(Ctx ctx, string name, List<string> ownedInput)
        {
            var owned = OrderOwned(ctx, ownedInput);
            string lk = name + KeySep + OwnKey(owned);
            double cached;
            if (ctx.Memo.Lookahead.TryGetValue(lk, out cached)) return cached;
            double res = 0.0;
            if (!owned.Contains(name) && _db.Chips.ContainsKey(name) && LookaheadTimes(ctx) > 0 && !LockedOut(ctx, name, owned))
            {
                if (ctx.Maps.Count > 0)
                {
                    double sum = 0;
                    for (int mi = 0; mi < ctx.Maps.Count; mi++)
                        sum += LookaheadOn(ctx, name, owned, ctx.Maps[mi]);
                    res = sum / ctx.Maps.Count;
                }
            }
            ctx.Memo.Lookahead[lk] = res;
            return res;
        }

        private double LookaheadOn(Ctx ctx, string name, List<string> orderedOwned, string mapName)
        {
            double times = LookaheadTimes(ctx);
            if (times <= 0) return 0.0;
            double ups, endless, rest;
            SplitPicks(ctx, times, out ups, out endless, out rest);
            int groups = (ups > 0 ? 1 : 0) + (endless > 0 ? 1 : 0) + (rest > 0 ? 1 : 0);
            var taken = new List<string>(orderedOwned);
            taken.Add(name);
            if (groups <= 1)
            {
                double ch = Future(ctx, taken, null, mapName, false, false) - Future(ctx, orderedOwned, name, mapName, false, false);
                return _db.LookaheadWeight * times * ch;
            }
            double total = 0;
            if (ups > 0)
                total += ups * (Future(ctx, taken, null, mapName, false, false) - Future(ctx, orderedOwned, name, mapName, false, false));
            if (endless > 0)
                total += endless * (Future(ctx, taken, null, mapName, false, true) - Future(ctx, orderedOwned, name, mapName, false, true));
            if (rest > 0)
                total += rest * (Future(ctx, taken, null, mapName, true, false) - Future(ctx, orderedOwned, name, mapName, true, false));
            return _db.LookaheadWeight * total;
        }

        private void AvgProbs(Ctx ctx, List<string> owned, out Dictionary<string, double> probs, out Dictionary<string, double> values)
        {
            probs = new Dictionary<string, double>();
            var totals = new Dictionary<string, double>();
            var counts = new Dictionary<string, int>();
            int n = ctx.Maps.Count;
            for (int mi = 0; mi < ctx.Maps.Count; mi++)
            {
                var setup = GetFutureSetup(ctx, owned, ctx.Maps[mi], false, false);
                for (int i = 0; i < setup.Pool.Count; i++)
                {
                    var c = setup.Pool[i];
                    double cur;
                    probs.TryGetValue(c.Name, out cur);
                    probs[c.Name] = cur + AppearProbMix(setup.Dists, c.Name) / n;
                    double tv, vv;
                    totals.TryGetValue(c.Name, out tv);
                    setup.Value.TryGetValue(c.Name, out vv);
                    totals[c.Name] = tv + vv;
                    int cc;
                    counts.TryGetValue(c.Name, out cc);
                    counts[c.Name] = cc + 1;
                }
            }
            values = new Dictionary<string, double>();
            foreach (var kv in totals)
            {
                int cc = counts[kv.Key];
                values[kv.Key] = cc > 0 ? kv.Value / cc : 0.0;
            }
        }

        private List<KeyValuePair<string, double>> ClassShift(Ctx ctx, string name)
        {
            var res = new List<KeyValuePair<string, double>>();
            ChipData chip;
            if (!_db.Chips.TryGetValue(name, out chip) || !_db.AccumulateClassPoints) return res;
            var picks = GetPicks(ctx);
            if (picks.Endless != 0 && picks.Total <= picks.Endless) return res;
            if (ctx.Star >= 3)
            {
                bool allTask = true;
                for (int mi = 0; mi < ctx.Maps.Count && allTask; mi++)
                {
                    var mixed = MixedSources(ctx, ctx.Maps[mi]);
                    for (int si = 0; si < mixed.Count; si++)
                        if (mixed[si].Source != "task") { allTask = false; break; }
                }
                if (allTask) return res;
            }
            for (int i = 0; i < Classes.Length; i++)
            {
                int v;
                if (chip.ClassPoints.TryGetValue(Classes[i], out v) && v > 0)
                    res.Add(new KeyValuePair<string, double>(Classes[i], v));
            }
            return res;
        }

        private static string ClassesShiftShort(Ctx ctx, AdvisorDatabase db, string classes)
        {
            int star = Math.Max(0, Math.Min(3, ctx.Star));
            if (star >= 3)
            {
                string text = "筹码商店更常出现" + classes + "筹码池的筹码";
                if (("前瞻：" + text).Length <= ShortLimit) return text;
            }
            return "更常出现" + classes + "筹码池的筹码";
        }

        private static void SortItemsDesc(List<LookaheadItem> items, Dictionary<string, double> weights)
        {
            // 按（分值, 名称）降序（模拟 Python 对元组的 reverse 排序）
            items.Sort(delegate (LookaheadItem a, LookaheadItem b)
            {
                double wa = weights[a.Name], wb = weights[b.Name];
                if (wa < wb) return 1;
                if (wa > wb) return -1;
                return string.CompareOrdinal(b.Name, a.Name);
            });
        }

        private string LookaheadReason(Ctx ctx, string name, List<string> ownedInput, bool skipLock)
        {
            var owned = FilterChips(_db, ownedInput);
            if (owned.Contains(name) || !_db.Chips.ContainsKey(name) || LookaheadTimes(ctx) <= 0 || LockedOut(ctx, name, owned))
                return "";
            var chip = _db.Chips[name];
            var before = OwnedSchools(ctx, owned);
            var taken = new List<string>(owned);
            taken.Add(name);
            var after = OwnedSchools(ctx, taken);
            double strong = _db.LookaheadHighValue;
            var bits = new List<string>();
            var keys = new LookaheadKeys();
            var offered = new HashSet<string>();
            // offer 候选名单由调用方上下文提供（此处用当前 ctx 的 offer 记录）
            for (int i = 0; i < ctx.OfferForLookahead.Count; i++) offered.Add(ctx.OfferForLookahead[i]);
            Dictionary<string, double> p0, value0, p1, value1;
            AvgProbs(ctx, owned, out p0, out value0);
            AvgProbs(ctx, taken, out p1, out value1);
            bool newSchool = !string.IsNullOrEmpty(chip.School) && !before.Contains(chip.School);
            int maxSchools = _db.MaxSchools;
            if (newSchool && before.Count >= maxSchools)
            {
                // 已占满流派：不写流派说明
            }
            else if (newSchool)
            {
                if (after.Count >= maxSchools)
                {
                    string[] schoolsOrder = { "星光", "治愈", "标记", "充能" };
                    var locked = new List<string>();
                    for (int i = 0; i < schoolsOrder.Length; i++) if (!after.Contains(schoolsOrder[i])) locked.Add(schoolsOrder[i]);
                    if (!skipLock)
                        bits.Add("选择后锁定" + QuoteAll(after) + "流派，" + QuoteAll(locked) + "流派的筹码本局不再出现");
                    keys.LockedAfter = after;
                    keys.Locked = locked;
                    var lost = new List<string>();
                    foreach (var kv in value0)
                    {
                        ChipData c;
                        if (!_db.Chips.TryGetValue(kv.Key, out c) || c.School == null || !locked.Contains(c.School)) continue;
                        if (kv.Value >= strong) lost.Add(kv.Key);
                    }
                    var lostSorted = new List<string>();
                    var pool = new List<string>(lost);
                    while (pool.Count > 0)
                    {
                        int bi = 0;
                        double bv = value0[pool[0]];
                        for (int i = 1; i < pool.Count; i++)
                            if (value0[pool[i]] > bv) { bv = value0[pool[i]]; bi = i; }
                        lostSorted.Add(pool[bi]);
                        pool.RemoveAt(bi);
                    }
                    if (lostSorted.Count > 0)
                    {
                        var here = new List<string>();
                        var away = new List<string>();
                        for (int i = 0; i < lostSorted.Count; i++)
                            if (offered.Contains(lostSorted[i])) here.Add(lostSorted[i]); else away.Add(lostSorted[i]);
                        if (here.Count > 0) bits.Add("放弃本次的" + string.Join("、", here.ToArray()) + "，之后也不再出现");
                        if (away.Count > 0)
                        {
                            int cnt = Math.Min(2, away.Count);
                            bits.Add("本局不再出现的高适配度筹码：" + string.Join("、", away.GetRange(0, cnt).ToArray()));
                        }
                        keys.Lost = lostSorted;
                        keys.LostHere = here;
                    }
                }
                else if (LookaheadValue(ctx, name, owned) < 0)
                {
                    bits.Add("进入「" + chip.School + "」流派后同流派筹码出现率提高，其他高适配度筹码出现率下降");
                    keys.HasDiluted = true;
                    var diluted = new List<LookaheadItem>();
                    var weights = new Dictionary<string, double>();
                    foreach (var kv in p0)
                    {
                        ChipData c;
                        if (!_db.Chips.TryGetValue(kv.Key, out c) || c.School == chip.School) continue;
                        double v0;
                        if (!value0.TryGetValue(kv.Key, out v0) || v0 < strong || kv.Key == name) continue;
                        double q0 = kv.Value;
                        double q1;
                        if (!p1.TryGetValue(kv.Key, out q1)) q1 = 0.0;
                        if (Pct(q0) != Pct(q1))
                        {
                            var it = new LookaheadItem { Name = kv.Key, Q0 = q0, Q1 = q1 };
                            weights[it.Name] = v0 * (q0 - q1);
                            diluted.Add(it);
                        }
                    }
                    SortItemsDesc(diluted, weights);
                    if (diluted.Count > 0)
                    {
                        var it = diluted[0];
                        bits.Add(it.Name + "下次出现率 " + Pct(it.Q0) + " → " + Pct(it.Q1));
                        keys.Diluted = it;
                    }
                }
                else
                {
                    bits.Add("进入「" + chip.School + "」流派，之后同流派筹码出现率提高");
                    keys.School = chip.School;
                }
            }
            var shift = ClassShift(ctx, name);
            if (shift.Count > 0)
            {
                var pts = new List<string>();
                var clss = new List<string>();
                for (int i = 0; i < shift.Count; i++)
                {
                    pts.Add(shift[i].Key + "分值 +" + shift[i].Value.ToString("G", CultureInfo.InvariantCulture));
                    clss.Add(shift[i].Key);
                }
                string classesStr = string.Join("、", clss.ToArray());
                string pointsStr = string.Join("、", pts.ToArray());
                string template = ctx.Star >= 3
                    ? "选择后{0}，之后筹码商店的三选一更常出现{1}筹码池的筹码"
                    : "选择后{0}，之后升星和筹码商店的三选一更常出现{1}筹码池的筹码";
                bits.Add(string.Format(CultureInfo.InvariantCulture, template, pointsStr, classesStr));
                keys.Classes = classesStr;
                if (!keys.HasDiluted && LookaheadValue(ctx, name, owned) < 0)
                {
                    var lostList = keys.Lost ?? new List<string>();
                    var drops = new List<LookaheadItem>();
                    var weights = new Dictionary<string, double>();
                    foreach (var kv in p0)
                    {
                        double v0;
                        if (!value0.TryGetValue(kv.Key, out v0) || v0 < strong || kv.Key == name || lostList.Contains(kv.Key)) continue;
                        double q0 = kv.Value;
                        double q1;
                        if (!p1.TryGetValue(kv.Key, out q1)) q1 = 0.0;
                        if (q1 < q0 && Pct(q0) != Pct(q1))
                        {
                            var it = new LookaheadItem { Name = kv.Key, Q0 = q0, Q1 = q1 };
                            weights[it.Name] = v0 * (q0 - q1);
                            drops.Add(it);
                        }
                    }
                    SortItemsDesc(drops, weights);
                    if (drops.Count > 0)
                    {
                        var it = drops[0];
                        bits.Add(it.Name + "下次出现率 " + Pct(it.Q0) + " → " + Pct(it.Q1));
                        keys.Drop = it;
                    }
                }
            }
            var gains = new List<LookaheadItem>();
            var gainWeights = new Dictionary<string, double>();
            foreach (var kv in p1)
            {
                double v1;
                if (!value1.TryGetValue(kv.Key, out v1) || v1 < strong) continue;
                double q1 = kv.Value;
                double q0;
                if (!p0.TryGetValue(kv.Key, out q0)) q0 = 0.0;
                if (q1 > q0 + 0.005 && Pct(q0) != Pct(q1))
                {
                    var it = new LookaheadItem { Name = kv.Key, Q0 = q0, Q1 = q1 };
                    gainWeights[it.Name] = v1 * (q1 - q0);
                    gains.Add(it);
                }
            }
            if (!newSchool)
            {
                bits.Add("选择后该筹码移出筹码池，同稀有度筹码出现率提高");
                keys.Pool = true;
            }
            SortItemsDesc(gains, gainWeights);
            for (int i = 0; i < gains.Count && i < 2; i++)
            {
                var it = gains[i];
                bits.Add(it.Name + "下次出现率 " + Pct(it.Q0) + " → " + Pct(it.Q1));
                if (keys.Gain == null) keys.Gain = it;
            }
            ctx.Memo.LookaheadKeys[LookaheadKey(name, owned)] = keys;
            return string.Join("；", bits.ToArray());
        }

        private static string LookaheadKey(string name, List<string> owned)
        {
            return name + KeySep + OwnKey(owned);
        }

        private string LookaheadShort(Ctx ctx, string name, List<string> ownedInput, bool skipLock)
        {
            var owned = FilterChips(_db, ownedInput);
            string k = LookaheadKey(name, owned);
            LookaheadKeys keys;
            if (!ctx.Memo.LookaheadKeys.TryGetValue(k, out keys))
            {
                LookaheadReason(ctx, name, owned, false);
                ctx.Memo.LookaheadKeys.TryGetValue(k, out keys);
            }
            if (keys == null) return "";
            string lostText = "";
            if (keys.Lost != null && keys.Lost.Count > 0)
            {
                if (keys.LostHere != null && keys.LostHere.Contains(keys.Lost[0]))
                    lostText = "放弃本次的" + keys.Lost[0];
                else
                {
                    var away = new List<string>();
                    for (int i = 0; i < keys.Lost.Count; i++)
                        if (keys.LostHere == null || !keys.LostHere.Contains(keys.Lost[i])) away.Add(keys.Lost[i]);
                    if (away.Count > 0) lostText = away[0] + (away.Count > 1 ? "等" : "") + "不再出现";
                }
            }
            if (("前瞻：" + lostText).Length > ShortLimit) lostText = "";
            string classes = keys.Classes != null ? ClassesShiftShort(ctx, _db, keys.Classes) : null;
            bool neg = LookaheadValue(ctx, name, owned) < 0;
            var options = new List<string>();
            if (neg)
            {
                options.Add(lostText);
                options.Add(keys.Diluted != null ? RateText(keys.Diluted) : null);
                options.Add(keys.Drop != null ? RateText(keys.Drop) : null);
                options.Add(keys.HasDiluted ? "其他高适配度筹码出现率下降" : null);
                options.Add((!skipLock && keys.Locked != null) ? string.Join("、", keys.Locked.ToArray()) + "流派不再出现" : null);
                options.Add(classes);
                options.Add(keys.Gain != null ? RateText(keys.Gain) : null);
            }
            else
            {
                options.Add(keys.Gain != null ? RateText(keys.Gain) : null);
                options.Add((!skipLock && keys.LockedAfter != null) ? "锁定" + string.Join("、", keys.LockedAfter.ToArray()) + "流派" : null);
                options.Add(keys.School != null ? "进入" + keys.School + "流派" : null);
                options.Add(classes);
                options.Add(keys.Pool ? "同稀有度筹码出现率提高" : null);
                options.Add(lostText);
            }
            string text = "";
            for (int i = 0; i < options.Count; i++)
                if (!string.IsNullOrEmpty(options[i])) { text = options[i]; break; }
            return string.IsNullOrEmpty(text) ? "" : "前瞻：" + text;
        }

        private static string RateText(LookaheadItem it)
        {
            return it.Name + " " + Pct(it.Q0) + "→" + Pct(it.Q1);
        }

        // ------------------------------------------------------------------ 同系列接近时的先后

        private void SeriesNear(Ctx ctx, List<CandidateResult> cands, List<int> active, RerollEvalData reroll, CandidateResult lifted, List<string> offer,
            ref int bestEvalIdx, ref int top)
        {
            double gap = _db.SeriesNear;
            if (gap <= 0) return;
            var names = new HashSet<string>();
            for (int i = 0; i < active.Count; i++)
                if (!cands[active[i]].Unrecorded) names.Add(cands[active[i]].Name);
            var pairs = new List<SeriesPairData>();
            for (int i = 0; i < _db.Series.Count; i++)
            {
                var p = _db.Series[i];
                if (names.Contains(p.Low) && names.Contains(p.High)) pairs.Add(p);
            }
            if (pairs.Count == 0) return;
            int rerollIdx = cands.Count;
            var rows = new List<KeyValuePair<double, int>>();
            for (int i = 0; i < active.Count; i++)
            {
                int idx = active[i];
                rows.Add(new KeyValuePair<double, int>(cands[idx].Total, idx));
            }
            if (reroll != null) rows.Add(new KeyValuePair<double, int>(reroll.Value, rerollIdx));
            // 稳定排序：总分降序（tie_key），平局按候选顺序、刷新在后
            var sorted = new List<KeyValuePair<double, int>>();
            var pool = new List<KeyValuePair<double, int>>(rows);
            while (pool.Count > 0)
            {
                int bi = 0;
                double bv = TieKey(pool[0].Key);
                for (int i = 1; i < pool.Count; i++)
                {
                    double v = TieKey(pool[i].Key);
                    if (v > bv) { bv = v; bi = i; }
                }
                sorted.Add(pool[bi]);
                pool.RemoveAt(bi);
            }
            int k = 0;
            while (k < sorted.Count - 1)
            {
                var r1 = sorted[k];
                var r2 = sorted[k + 1];
                k++;
                if (r1.Value == rerollIdx || r2.Value == rerollIdx) continue;
                var first = cands[r1.Value];
                var second = cands[r2.Value];
                if (ReferenceEquals(first, lifted) || ReferenceEquals(second, lifted)) continue;
                SeriesPairData pair = null;
                for (int pi = 0; pi < pairs.Count; pi++)
                    if (pairs[pi].Low == first.Name && pairs[pi].High == second.Name) { pair = pairs[pi]; break; }
                if (pair == null) continue;
                if (RarityRank(second.Name) <= RarityRank(first.Name)) continue;
                if (r1.Key - r2.Key < gap)
                {
                    double tmp = second.Percent;
                    second.Percent = first.Percent;
                    first.Percent = tmp;
                    if (TieKey(second.Percent) <= TieKey(first.Percent) && r2.Value < r1.Value)
                    {
                        double nudge = Math.Min(1e-8, first.Percent / 2.0);
                        second.Percent += nudge;
                        first.Percent -= nudge;
                    }
                    if (r1.Value == bestEvalIdx)
                    {
                        bestEvalIdx = r2.Value;
                        if (top == r1.Value)
                        {
                            top = r2.Value;
                            if (reroll != null) reroll.PBetter = RerollPBetter(ctx, offer, second.Total);
                        }
                    }
                    k++;
                }
            }
        }

        private static List<string> BuildTags(CandidateResult cand, int maxTags)
        {
            var tags = new List<string>();
            if (maxTags <= 0) return tags;
            bool showLa = Math.Abs(cand.Lookahead) >= 1.5 &&
                (!string.IsNullOrEmpty(cand.LookaheadShort) || !string.IsNullOrEmpty(cand.LookaheadReason));
            string laText = "";
            if (showLa)
            {
                laText = !string.IsNullOrEmpty(cand.LookaheadShort) ? cand.LookaheadShort : cand.LookaheadReason;
                if (laText.Length > 24) laText = laText.Substring(0, 23) + "…";
            }
            int partSlots = showLa ? Math.Max(0, maxTags - 1) : maxTags;
            var idx = new List<int>();
            for (int i = 0; i < cand.Parts.Count; i++)
            {
                var p = cand.Parts[i];
                if (string.IsNullOrEmpty(p.Short) && string.IsNullOrEmpty(p.Reason)) continue;
                idx.Add(i);
            }
            // 按 |score| 稳定降序
            var sorted = new List<int>();
            while (idx.Count > 0)
            {
                int bi = 0;
                double bv = Math.Abs(cand.Parts[idx[0]].Score);
                for (int i = 1; i < idx.Count; i++)
                {
                    double v = Math.Abs(cand.Parts[idx[i]].Score);
                    if (v > bv) { bv = v; bi = i; }
                }
                sorted.Add(idx[bi]);
                idx.RemoveAt(bi);
            }
            for (int i = 0; i < sorted.Count && tags.Count < partSlots; i++)
            {
                var p = cand.Parts[sorted[i]];
                string text = !string.IsNullOrEmpty(p.Short) ? p.Short : p.Reason;
                if (string.IsNullOrEmpty(text)) continue;
                if (text.Length > 24) text = text.Substring(0, 23) + "…";
                if (!tags.Contains(text)) tags.Add(text);
            }
            if (showLa && !string.IsNullOrEmpty(laText) && !tags.Contains(laText) && tags.Count < maxTags)
                tags.Add(laText);
            return tags;
        }
    }
}
