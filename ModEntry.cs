using System;
using System.Collections.Generic;
using System.Text;
using CesiumLoader.SDK.Configuration;
using CesiumLoader.SDK.Events;
using CesiumLoader.SDK.Gameplay;
using CesiumLoader.SDK.Logging;
using CesiumLoader.SDK.Manifests;
using CesiumLoader.SDK.Mods;
using Core.Scene;
using FairyGUI;
using GameLogic;
using Tools;
using UI;
using UnityEngine;

namespace RelicAdvisorMod
{
    public static class ModEntry
    {
        public static void Main()
        {
            SdkManifest.ExportSidecar();
            ModBase.Run(new RelicAdvisorController(), tag: "RelicAdvisor");
        }

        /// <summary>配置默认值与多语言说明的唯一真源（运行时补齐，apcsm sync 也可离线导出）。</summary>
        [ModConfigDefaults]
        public static void PopulateDefaults(ModConfig cfg)
        {
            if (cfg == null) return;
            cfg.SetDefault("enabled", true, ConfigDoc.Of(
                "总开关：关闭后不再计算与显示筹码推荐。",
                "總開關：關閉後不再計算與顯示籌碼推薦。",
                "Master switch: disables chip recommendation when off.",
                "全体スイッチ：オフにするとチップ推薦の計算と表示を行いません。"));
            cfg.SetDefault("fontSize", 18, ConfigDoc.Of(
                "推荐面板字号（12–32），默认 18。",
                "推薦面板字號（12–32），預設 18。",
                "Panel font size (12–32), default 18.",
                "パネルの文字サイズ（12～32、既定 18）。"));
            cfg.SetDefault("panelWidth", 360f, ConfigDoc.Of(
                "推荐面板最小宽度（像素），默认 360。",
                "推薦面板最小寬度（像素），預設 360。",
                "Minimum panel width in pixels (default 360).",
                "パネルの最小幅（ピクセル、既定 360）。"));
            cfg.SetDefault("offsetX", 24f, ConfigDoc.Of(
                "面板距屏幕左边缘的像素，默认 24。",
                "面板距螢幕左邊緣的像素，預設 24。",
                "Horizontal offset from the left screen edge in pixels (default 24).",
                "画面左端からの水平オフセット（ピクセル、既定 24）。"));
            cfg.SetDefault("offsetY", 240f, ConfigDoc.Of(
                "面板距屏幕顶部的像素，默认 240。",
                "面板距螢幕頂端的像素，預設 240。",
                "Vertical offset from the top screen edge in pixels (default 240).",
                "画面上端からの垂直オフセット（ピクセル、既定 240）。"));
            cfg.SetDefault("displaySeconds", 45, ConfigDoc.Of(
                "推荐面板自动隐藏的秒数；0 表示选定筹码或离开对局前一直显示，默认 45。",
                "推薦面板自動隱藏的秒數；0 表示選定籌碼或離開對局前一直顯示，預設 45。",
                "Seconds before the panel hides automatically; 0 keeps it until you pick or leave the match (default 45).",
                "パネルを自動で隠すまでの秒数。0 で選択または対局退出まで表示（既定 45）。"));
            cfg.SetDefault("showPercent", true, ConfigDoc.Of(
                "是否显示推荐度百分比。",
                "是否顯示推薦度百分比。",
                "Show recommendation percentages.",
                "推薦度のパーセントを表示します。"));
            cfg.SetDefault("showReasons", true, ConfigDoc.Of(
                "是否在每张筹码下方显示理由短语。",
                "是否在每張籌碼下方顯示理由短語。",
                "Show reason tags under each chip.",
                "各チップの下に理由タグを表示します。"));
            cfg.SetDefault("maxReasons", 2, ConfigDoc.Of(
                "每张候选显示的理由条数（0–3），默认 2。",
                "每張候選顯示的理由條數（0–3），預設 2。",
                "Number of reason tags per candidate (0–3, default 2).",
                "候補ごとの理由タグ数（0～3、既定 2）。"));
            cfg.SetDefault("sortByPercent", true, ConfigDoc.Of(
                "按推荐度从高到低排列；关闭后按游戏内三张候选的原始顺序。",
                "按推薦度由高到低排列；關閉後按遊戲內三張候選的原始順序。",
                "Sort candidates by recommendation; when off, keep the in-game order.",
                "推薦度の高い順に並べます。オフでゲーム内の候補順。"));
            cfg.SetDefault("debugLog", false, ConfigDoc.Of(
                "排查用：在加载器日志中记录每次推荐的候选、分值与分项。",
                "排查用：在載入器日誌中記錄每次推薦的候選、分值與分項。",
                "Debug: log each recommendation's candidates, scores and parts.",
                "デバッグ用：各推薦の候補・点数・内訳をログに記録します。"));
            cfg.SetDefault("annotateCards", true, ConfigDoc.Of(
                "是否在选筹码窗口的三张候选卡上直接标注理由，并给首推卡显示官方大拇指图标。",
                "是否在選籌碼視窗的三張候選卡上直接標註理由，並給首推卡顯示官方大拇指圖示。",
                "Annotate the three candidate cards with reasons and show the official thumbs-up on the top pick.",
                "候補カードに理由を表示し、最有力候補に公式の親指アイコンを表示します。"));
            cfg.SetDefault("customScheme", "", ConfigDoc.Of(
                "自定义筹码方案（JSON，留空不用）。格式：{\"hero\":\"角色名\",\"name\":\"方案名\",\"must\":[],\"recommend\":[],\"optional\":[],\"avoid\":[]}；hero 留空适用所有角色。",
                "自訂籌碼方案（JSON，留空不用）。格式：{\"hero\":\"角色名\",\"name\":\"方案名\",\"must\":[],\"recommend\":[],\"optional\":[],\"avoid\":[]}；hero 留空適用所有角色。",
                "Custom chip plan (JSON, empty disables). Format: {\"hero\":\"hero name\",\"name\":\"plan name\",\"must\":[],\"recommend\":[],\"optional\":[],\"avoid\":[]}; empty hero applies to all.",
                "カスタムチップ方案（JSON、空で無効）。形式：{\"hero\":\"キャラ名\",\"name\":\"方案名\",\"must\":[],\"recommend\":[],\"optional\":[],\"avoid\":[]}。hero が空なら全キャラに適用。"));
        }
    }

    internal sealed class RelicAdvisorController : ModBase
    {
        private enum OpKind { Offer, Selected, Result, Synced, HeroSelected, Reset }

        private sealed class PendingOp
        {
            public OpKind Kind;
            public long PlayerId;
            public int[] Ids;
            public int IntValue; // RelicId 或 HeroId
            public DateTime AtUtc;
        }

        private readonly object _gate = new object();
        private readonly List<PendingOp> _ops = new List<PendingOp>();
        private readonly List<int> _ownedIds = new List<int>();
        private readonly AdvisorOverlayPanel _overlay = new AdvisorOverlayPanel("RelicAdvisorOverlay", 25002);

        private bool _enabled = true;
        private int _fontSize = 18;
        private float _panelWidth = 360f;
        private float _offsetX = 24f;
        private float _offsetY = 240f;
        private int _displaySeconds = 45;
        private bool _showPercent = true;
        private bool _showReasons = true;
        private int _maxReasons = 2;
        private bool _sortByPercent = true;
        private bool _debugLog;
        private string _customScheme = "";
        private bool _annotateCards = true;
        private readonly CardAnnotator _annotator = new CardAnnotator();
        private DateTime _nextAnnotUtc = DateTime.MinValue;
        private string _resolvedMapName;
        private string _resolvedDifficultyName;

        private AdvisorEngine _engine;
        private string _dbError;
        private long _selfPlayerId;
        private int _heroId;
        private string _heroName;
        private AdvisorResult _result;
        private DateTime _offerUntilUtc = DateTime.MinValue;
        private int _resultVersion;
        private string _cachedText;
        private int _cachedVersion = -1;
        private string _lastWarn;

        private readonly Dictionary<long, int> _selectedHeroes = new Dictionary<long, int>();
        private readonly Dictionary<long, bool> _selectedHeroBots = new Dictionary<long, bool>();
        private bool _heroSupportDefault;
        private bool _routeAttack;
        private bool _awaitingFirstPick;
        private bool _offerIsFirst;
        private string _firstPickedChip;
        private string _deviationNote;
        private int _teammateAttackCount;
        private string _hintText;
        private DateTime _hintUntilUtc = DateTime.MinValue;

        public override string Name { get { return "筹码推荐助手"; } }
        public override string Version { get { return "1.6.5"; } }
        public override string Author { get { return "QianNong"; } }
        public override string Description { get { return "轮到自己选筹码时，在候选卡上直接标注推荐理由与推荐度，并给首推卡点亮官方大拇指；支持流派建议、红绿选/不选提示、刷新建议与更优概率、地图/难度识别、队友与前瞻估值、自定义方案。纯本地运行，不联网、不采集或上传任何数据；只读显示，不修改游戏数据、不代发对局操作。规则数据来自拾星助手（astral-chip-compass，CC BY-SA 4.0；代码移植自其 AGPL-3.0 实现）。"; } }

        public override void OnInitialize()
        {
            ReadConfig(true);
            LoadDatabase();

            GameEvents.RelicOffered += OnRelicOffered;
            GameEvents.RelicSelected += OnRelicSelected;
            GameEvents.RelicResult += OnRelicResult;
            GameEvents.RelicsSynced += OnRelicsSynced;
            GameEvents.HeroSelected += OnHeroSelected;
            GameEvents.HeroSelectionStarted += OnHeroSelectionStarted;
            GameEvents.MatchSuccess += OnMatchSuccess;
            GameEvents.StartAutoHook();

            UpdateEvents.LateUpdate += Draw;
            Context?.RegisterCleanup(Stop);

            if (_dbError != null) Log.Warn("筹码推荐助手：数据加载失败：" + _dbError);
            else Log.Info("筹码推荐助手已启用，数据日期 " + (_engine != null ? _engine.Database.DataDate : "?"));
        }

        public override void OnConfigChanged()
        {
            ReadConfig(false);
            _cachedVersion = -1;
            _cachedText = null;
            if (!_enabled) _overlay.Hide();
            Log.Info("筹码推荐助手配置已重载: enabled=" + _enabled + ", fontSize=" + _fontSize + ", maxReasons=" + _maxReasons);
        }

        private void ReadConfig(bool isInitial)
        {
            var cfg = Config;
            if (cfg == null) return;
            if (isInitial)
            {
                ModEntry.PopulateDefaults(cfg);
                cfg.SaveIfDirty();
            }
            _enabled = cfg.GetBool("enabled", true);
            _fontSize = ClampInt(cfg.GetInt("fontSize", 18), 12, 32);
            _panelWidth = ClampFloat(cfg.GetFloat("panelWidth", 360f), 200f, 1200f);
            _offsetX = ClampFloat(cfg.GetFloat("offsetX", 24f), 0f, 3000f);
            _offsetY = ClampFloat(cfg.GetFloat("offsetY", 240f), 0f, 3000f);
            _displaySeconds = ClampInt(cfg.GetInt("displaySeconds", 45), 0, 600);
            _showPercent = cfg.GetBool("showPercent", true);
            _showReasons = cfg.GetBool("showReasons", true);
            _maxReasons = ClampInt(cfg.GetInt("maxReasons", 2), 0, 3);
            _sortByPercent = cfg.GetBool("sortByPercent", true);
            _debugLog = cfg.GetBool("debugLog", false);
            _customScheme = cfg.GetString("customScheme", "") ?? "";
            _annotateCards = cfg.GetBool("annotateCards", true);
        }

        private static int ClampInt(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static float ClampFloat(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }

        private void LoadDatabase()
        {
            try
            {
                string dir = Context != null ? Context.Directory : null;
                if (string.IsNullOrEmpty(dir)) { _dbError = "无法定位模组目录"; return; }
                string path = System.IO.Path.Combine(System.IO.Path.Combine(dir, "data"), "advisor_data.json");
                var db = AdvisorDatabase.Load(path);
                _engine = new AdvisorEngine(db);
                _dbError = null;
            }
            catch (Exception ex)
            {
                _dbError = ex.GetType().Name + ": " + ex.Message;
                _engine = null;
            }
        }

        // ------------------------------------------------------------------ 事件（可能来自网络线程，只入队）

        private void OnRelicOffered(RelicOffer offer)
        {
            if (offer == null || offer.RelicIds == null || offer.RelicIds.Length == 0) return;
            var ids = new int[offer.RelicIds.Length];
            Array.Copy(offer.RelicIds, ids, ids.Length);
            Enqueue(new PendingOp { Kind = OpKind.Offer, PlayerId = offer.PlayerId, Ids = ids, IntValue = offer.SupLv, AtUtc = DateTime.UtcNow });
        }

        private void OnRelicSelected(long playerId, int relicId)
        {
            Enqueue(new PendingOp { Kind = OpKind.Selected, PlayerId = playerId, IntValue = relicId, AtUtc = DateTime.UtcNow });
        }

        private void OnRelicResult(long playerId, int relicId, bool isReroll)
        {
            if (isReroll) return;
            Enqueue(new PendingOp { Kind = OpKind.Result, PlayerId = playerId, IntValue = relicId, AtUtc = DateTime.UtcNow });
        }

        private void OnRelicsSynced(long playerId, IReadOnlyList<int> relicIds)
        {
            var ids = new int[relicIds != null ? relicIds.Count : 0];
            if (relicIds != null) for (int i = 0; i < relicIds.Count; i++) ids[i] = relicIds[i];
            Enqueue(new PendingOp { Kind = OpKind.Synced, PlayerId = playerId, Ids = ids, AtUtc = DateTime.UtcNow });
        }

        private void OnHeroSelected(long playerId, int heroId, bool heroTaken)
        {
            if (heroTaken) return;
            Enqueue(new PendingOp { Kind = OpKind.HeroSelected, PlayerId = playerId, IntValue = heroId, AtUtc = DateTime.UtcNow });
        }

        private void OnHeroSelectionStarted(party.model.Room room)
        {
            Enqueue(new PendingOp { Kind = OpKind.Reset, AtUtc = DateTime.UtcNow });
        }

        private void OnMatchSuccess(party.model.Room room)
        {
            Enqueue(new PendingOp { Kind = OpKind.Reset, AtUtc = DateTime.UtcNow });
        }

        private void Enqueue(PendingOp op)
        {
            lock (_gate)
            {
                if (_ops.Count < 256) _ops.Add(op);
            }
        }

        // ------------------------------------------------------------------ 主线程：处理事件队列、算推荐

        public override void OnUpdate()
        {
            try { Pump(); }
            catch (Exception ex) { WarnOnce("pump", ex); }
        }

        private void Pump()
        {
            bool inBattle = IsInBattle();
            if (inBattle) EnsureSelfId();
            else _selfPlayerId = 0;

            List<PendingOp> ops = null;
            lock (_gate)
            {
                if (_ops.Count > 0)
                {
                    ops = new List<PendingOp>(_ops);
                    _ops.Clear();
                }
            }
            if (ops != null)
            {
                var now = DateTime.UtcNow;
                for (int i = 0; i < ops.Count; i++)
                {
                    var op = ops[i];
                    if ((now - op.AtUtc).TotalSeconds > 20) continue;
                    if (op.Kind == OpKind.Reset)
                    {
                        ResetMatchState();
                        continue;
                    }
                    if (op.Kind == OpKind.HeroSelected)
                    {
                        if (op.IntValue > 0)
                        {
                            _selectedHeroes[op.PlayerId] = op.IntValue;
                            bool isSelf = _selfPlayerId != 0 ? op.PlayerId == _selfPlayerId : SafeIsSelf(op.PlayerId);
                            if (isSelf)
                            {
                                _heroId = op.IntValue;
                                _heroName = null;
                                OnSelfHeroConfirmed();
                            }
                        }
                        continue;
                    }
                    if (_selfPlayerId == 0 && inBattle) EnsureSelfId();
                    if (_selfPlayerId == 0)
                    {
                        // 还不知道自己是哪位玩家：放回队列，稍后重试
                        lock (_gate) { if (_ops.Count < 256) _ops.Add(op); }
                        continue;
                    }
                    if (op.PlayerId != 0 && op.PlayerId != _selfPlayerId) continue;
                    switch (op.Kind)
                    {
                        case OpKind.Synced:
                            _ownedIds.Clear();
                            if (op.Ids != null)
                                for (int k = 0; k < op.Ids.Length; k++)
                                    if (op.Ids[k] > 0 && !_ownedIds.Contains(op.Ids[k])) _ownedIds.Add(op.Ids[k]);
                            break;
                        case OpKind.Selected:
                        case OpKind.Result:
                            if (op.IntValue > 0 && !_ownedIds.Contains(op.IntValue)) _ownedIds.Add(op.IntValue);
                            if (_awaitingFirstPick && op.IntValue > 0)
                            {
                                _awaitingFirstPick = false;
                                _firstPickedChip = SafeRelicName(op.IntValue);
                                UpdateRouteAfterFirstPick();
                            }
                            ClearOffer();
                            break;
                        case OpKind.Offer:
                            HandleOffer(op.Ids, op.IntValue);
                            break;
                    }
                }
            }

        }

        private void ResetMatchState()
        {
            lock (_gate) { _ops.RemoveAll(delegate (PendingOp o) { return o.Kind == OpKind.Offer || o.Kind == OpKind.Synced || o.Kind == OpKind.Selected || o.Kind == OpKind.Result; }); }
            _ownedIds.Clear();
            _selectedHeroes.Clear();
            _selectedHeroBots.Clear();
            _heroId = 0;
            _heroName = null;
            _selfPlayerId = 0;
            _heroSupportDefault = false;
            _routeAttack = false;
            _awaitingFirstPick = false;
            _offerIsFirst = false;
            _firstPickedChip = null;
            _deviationNote = null;
            _teammateAttackCount = 0;
            _hintText = null;
            _hintUntilUtc = DateTime.MinValue;
            _resolvedMapName = null;
            _resolvedDifficultyName = null;
            ClearOffer();
        }

        private void ClearOffer()
        {
            try { _annotator.Restore(); } catch { }
            _result = null;
            _cachedText = null;
            _cachedVersion = -1;
            _offerUntilUtc = DateTime.MinValue;
            _resultVersion++;
        }

        private void HandleOffer(int[] relicIds, int supLv)
        {
            if (_engine == null || relicIds == null || relicIds.Length == 0) return;
            RefreshOwnedFromGame();
            var items = new List<OfferItem>();
            for (int i = 0; i < relicIds.Length; i++)
            {
                int id = relicIds[i];
                string name = SafeRelicName(id);
                items.Add(new OfferItem { Name = name, Rarity = QualityName(SafeQuality(id)) });
            }
            var ownedNames = new List<string>();
            for (int i = 0; i < _ownedIds.Count; i++)
            {
                string n = SafeRelicName(_ownedIds[i]);
                if (!string.IsNullOrEmpty(n) && !n.StartsWith("未知筹码", StringComparison.Ordinal)) ownedNames.Add(n);
            }
            string hero = ResolveHeroName();
            if (_engine != null)
            {
                _heroSupportDefault = _engine.IsSupportDefaultHero(hero);
                RefreshTeamHeroes();
                UpdateTeammateAttackCount();
            }
            int round = ResolveRound();
            int star = ResolveStar();
            int rerolls = ResolveRerolls();
            // SupLv > 0 表示这次候选是升星；其余按任务/筹码格来源（3 回合后发放）处理
            string source = supLv > 0 ? "levelup" : "task";
            _offerIsFirst = _firstPickedChip == null;
            if (_offerIsFirst) _awaitingFirstPick = true;
            _hintText = null;
            _hintUntilUtc = DateTime.MinValue;
            var teammateNames = new List<string>();
            var teammateBots = new List<bool>();
            foreach (var kv in _selectedHeroes)
            {
                bool self = _selfPlayerId != 0 ? kv.Key == _selfPlayerId : SafeIsSelf(kv.Key);
                if (self) continue;
                string tn = SafeHeroName(kv.Value);
                if (string.IsNullOrEmpty(tn)) continue;
                bool bot = false;
                _selectedHeroBots.TryGetValue(kv.Key, out bot);
                teammateNames.Add(tn);
                teammateBots.Add(bot);
            }
            ResolveRoomInfo();
            string schemeJson = string.IsNullOrWhiteSpace(_customScheme) ? null : _customScheme;
            AdvisorResult res = _engine.Evaluate(hero, ownedNames, round, star, rerolls, source, items, _resolvedMapName, _maxReasons, _routeAttack, teammateNames, teammateBots, null, _resolvedDifficultyName, schemeJson, null);
            _result = res;
            _resultVersion++;
            _cachedText = null;
            _cachedVersion = -1;
            _offerUntilUtc = _displaySeconds > 0 ? DateTime.UtcNow.AddSeconds(_displaySeconds) : DateTime.MaxValue;
            if (_debugLog) LogRecommendation(res, items, ownedNames, round, star, rerolls, source);
        }

        private void ResolveRoomInfo()
        {
            try
            {
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                var room = gm != null && gm.room != null ? gm.room.curRoomInfo : null;
                if (room == null) return;
                if (_resolvedMapName == null)
                {
                    int mapId = 0;
                    try { mapId = room.MapId; } catch { }
                    _resolvedMapName = ResolveMapNameByGameId(mapId) ?? "";
                    if (_debugLog) Log.Info("筹码推荐助手：房间 MapId=" + mapId + " → 地图=" + (_resolvedMapName.Length > 0 ? _resolvedMapName : "未识别"));
                }
                if (_resolvedDifficultyName == null)
                {
                    _resolvedDifficultyName = ResolveDifficultyNameFromRoom(room) ?? "";
                    if (_debugLog) Log.Info("筹码推荐助手：房间 Difficulty=" + SafeReadDifficulty(room) + " → 难度=" + (_resolvedDifficultyName.Length > 0 ? _resolvedDifficultyName : "未识别"));
                }
            }
            catch (Exception ex) { WarnOnce("roominfo", ex); }
        }

        private static int SafeReadDifficulty(GameLogic.RoomInfo room)
        {
            try { return room != null ? room.Difficulty : -1; } catch { return -1; }
        }

        private string ResolveMapNameByGameId(int mapId)
        {
            if (mapId <= 0) return null;
            try
            {
                var cfg = UI.UIHelper.GetMapDataConfigure(mapId);
                if (cfg == null) return null;
                string name = null;
                try { name = UI.UIHelper.GetLocal(cfg.MapName, (UIStringType)32); } catch { }
                if (string.IsNullOrEmpty(name)) return null;
                if (_engine != null)
                {
                    string canonical = _engine.Database.ResolveMap(name);
                    if (!string.IsNullOrEmpty(canonical)) return canonical;
                }
                return null;
            }
            catch (Exception ex) { WarnOnce("map", ex); return null; }
        }

        private string ResolveDifficultyNameFromRoom(GameLogic.RoomInfo room)
        {
            if (room == null) return null;
            try
            {
                if (!room.IsPVE()) return null;
                int diff = room.Difficulty;
                var dict = StaticConfigure.ChoosingTimeLimit.DifficultyDict;
                if (dict == null || !dict.ContainsKey(diff)) return null;
                var item = dict[diff];
                if (item == null) return null;
                string raw = UI.UIHelper.GetLocal(item.DescriptionID, (UIStringType)14);
                if (string.IsNullOrEmpty(raw)) return null;
                string norm = AdvisorEngine.NormalizeDifficultyName(raw);
                return string.IsNullOrEmpty(norm) ? null : norm;
            }
            catch (Exception ex) { WarnOnce("difficulty", ex); return null; }
        }

        private void RefreshOwnedFromGame()
        {
            // 事件 RelicsSynced 是主来源；这里再从对局数据兜底拉一次，防止漏掉开局同步
            try
            {
                if (_selfPlayerId == 0) return;
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                var battle = gm != null ? gm.battle : null;
                if (battle == null) return;
                var pd = battle.GetPlayerDataById(_selfPlayerId);
                if (pd == null) return;
                var live = pd.GetRelicIds();
                if (live == null || live.Count == 0) return;
                _ownedIds.Clear();
                for (int i = 0; i < live.Count; i++)
                    if (live[i] > 0 && !_ownedIds.Contains(live[i])) _ownedIds.Add(live[i]);
            }
            catch { }
        }

        private void LogRecommendation(AdvisorResult res, List<OfferItem> items, List<string> owned, int round, int star, int rerolls, string source)
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("推荐[").Append(res.HeroKnown ? res.HeroName : "未识别角色").Append(" 轮").Append(round)
                    .Append(" ").Append(star).Append("星 刷新=").Append(rerolls < 0 ? "?" : rerolls.ToString()).Append(" 来源=").Append(source)
                    .Append(" | 已有:").Append(owned.Count == 0 ? "无" : string.Join("、", owned.ToArray())).Append("] ");
                for (int i = 0; i < res.Candidates.Count; i++)
                {
                    var c = res.Candidates[i];
                    if (i > 0) sb.Append(" / ");
                    sb.Append(c.Name).Append("=").Append(c.Total.ToString("0.0")).Append("(");
                    if (c.Superseded) sb.Append("被").Append(c.SupersededBy).Append("替代");
                    else sb.Append(AdvisorEngine.PercentText(c.ShownPercent, false)).Append(c.IsTop ? ",首推" : "");
                    sb.Append(")");
                    for (int p = 0; p < c.Parts.Count; p++)
                        sb.Append(" <").Append(c.Parts[p].Label).Append(" ").Append(c.Parts[p].Score.ToString("+0.#;-0.#;0")).Append(" ").Append(c.Parts[p].Short).Append(">");
                }
                Log.Info(sb.ToString());
            }
            catch { }
        }

        // ------------------------------------------------------------------ 流派建议 / 首筹码定流

        private static bool SafeIsSelf(long playerId)
        {
            try { return Players.IsSelf(playerId); }
            catch { return false; }
        }

        private void OnSelfHeroConfirmed()
        {
            EnsureSelfId();
            BuildSelectionHint();
        }

        private void RefreshTeamHeroes()
        {
            try
            {
                if (_selfPlayerId == 0) return;
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                var room = gm != null && gm.room != null ? gm.room.curRoomInfo : null;
                if (room != null && room.Players != null)
                {
                    for (int i = 0; i < room.Players.Count; i++)
                    {
                        var p = room.Players[i];
                        if (p == null || p.Id == _selfPlayerId) continue;
                        int hid = 0;
                        if (p.Hero != null && p.Hero.HeroId > 0) hid = p.Hero.HeroId;
                        else if (p.characterConfig != null && p.characterConfig.Id > 0) hid = p.characterConfig.Id;
                        else if (p.serverPlayer != null && p.serverPlayer.Hero != null && p.serverPlayer.Hero.HeroId > 0) hid = p.serverPlayer.Hero.HeroId;
                        if (hid > 0) _selectedHeroes[p.Id] = hid;
                        try { _selectedHeroBots[p.Id] = p.IsBot; } catch { }
                    }
                }
                var battle = gm != null ? gm.battle : null;
                if (battle != null && battle.PlayerDatas != null)
                {
                    for (int i = 0; i < battle.PlayerDatas.Count; i++)
                    {
                        var pd = battle.PlayerDatas[i];
                        if (pd == null || pd.player == null || pd.player.Id == _selfPlayerId) continue;
                        int hid = 0;
                        if (pd.player.Hero != null && pd.player.Hero.HeroId > 0) hid = pd.player.Hero.HeroId;
                        else if (pd.player.characterConfig != null && pd.player.characterConfig.Id > 0) hid = pd.player.characterConfig.Id;
                        if (hid > 0) _selectedHeroes[pd.player.Id] = hid;
                    }
                }
            }
            catch { }
        }

        private void UpdateTeammateAttackCount()
        {
            _teammateAttackCount = 0;
            if (_engine == null) return;
            foreach (var kv in _selectedHeroes)
            {
                bool self = _selfPlayerId != 0 ? kv.Key == _selfPlayerId : SafeIsSelf(kv.Key);
                if (self) continue;
                string name = SafeHeroName(kv.Value);
                if (!string.IsNullOrEmpty(name) && _engine.IsHeroAttackTendency(name)) _teammateAttackCount++;
            }
        }

        private string TeamAttackNames()
        {
            var names = new List<string>();
            if (_engine == null) return "";
            foreach (var kv in _selectedHeroes)
            {
                bool self = _selfPlayerId != 0 ? kv.Key == _selfPlayerId : SafeIsSelf(kv.Key);
                if (self) continue;
                string name = SafeHeroName(kv.Value);
                if (string.IsNullOrEmpty(name)) continue;
                if (_engine.IsHeroAttackTendency(name) && !names.Contains(name)) names.Add(name);
            }
            names.Sort(StringComparer.Ordinal);
            return string.Join("、", names.ToArray());
        }

        private static string SafeHeroName(int heroId)
        {
            try
            {
                string n = Names.Character(heroId);
                if (!string.IsNullOrEmpty(n) && n != "角色" + heroId) return n;
            }
            catch { }
            return null;
        }

        private void BuildSelectionHint()
        {
            if (_engine == null || _heroId <= 0) return;
            string hero = ResolveHeroName();
            if (string.IsNullOrEmpty(hero)) return;
            var info = _engine.DescribeHero(hero);
            if (!info.Known) return;
            UpdateTeammateAttackCount();
            int big = Math.Min(32, _fontSize + 4);
            var sb = new StringBuilder();
            sb.Append("[color=#FFD86B][b]筹码推荐[/b][/color] [color=#9AA7B8]· 流派建议[/color]");
            sb.Append("\n[color=#E6F0FF]").Append(Escape(hero)).Append("（").Append(Escape(info.Group)).Append("）[/color]");
            string schools = info.Schools.Count > 0 ? string.Join("、", info.Schools.ToArray()) : "通用";
            bool support = info.Kind == "辅助";
            bool attack = info.Kind == "主C" || info.Kind == "辅C";
            if (support)
            {
                sb.Append("\n默认流派：[color=#45D46B][size=").Append(big).Append("][b]辅助流[/b][/size][/color]");
                sb.Append("  [color=#9AA7B8]推荐流派：").Append(Escape(schools)).Append("[/color]");
                if (_teammateAttackCount > 0)
                {
                    string tn = TeamAttackNames();
                    sb.Append("\n[color=#9AA7B8]队友已有主C倾向").Append(string.IsNullOrEmpty(tn) ? "" : "（" + Escape(tn) + "）").Append("：建议守住辅助流[/color]");
                }
                else
                {
                    sb.Append("\n[color=#9AA7B8]队友暂无主C倾向：若首筹码是输出核心");
                    if (info.CoreOutputChips.Count > 0) sb.Append("（").Append(Escape(string.Join("、", info.CoreOutputChips.ToArray()))).Append("）");
                    sb.Append("，可转主C流[/color]");
                }
            }
            else if (attack)
            {
                sb.Append("\n默认流派：[color=#45D46B][size=").Append(big).Append("][b]").Append(info.Kind == "辅C" ? "主C流（辅C）" : "主C流").Append("[/b][/size][/color]");
                sb.Append("  [color=#9AA7B8]推荐流派：").Append(Escape(schools)).Append("[/color]");
                if (_teammateAttackCount >= 2)
                    sb.Append("\n[color=#9AA7B8]队友已有 ").Append(_teammateAttackCount).Append(" 个主C倾向：注意队伍可能缺辅助[/color]");
            }
            else
            {
                sb.Append("\n[color=#9AA7B8]未收录角色定位：按角色特性正常推荐[/color]");
            }
            _hintText = sb.ToString();
            _hintUntilUtc = DateTime.UtcNow.AddSeconds(20);
        }

        private void UpdateRouteAfterFirstPick()
        {
            _routeAttack = false;
            _deviationNote = null;
            if (_engine == null || string.IsNullOrEmpty(_firstPickedChip)) return;
            string hero = ResolveHeroName();
            if (!_engine.IsSupportDefaultHero(hero)) return;
            UpdateTeammateAttackCount();
            if (_engine.IsHeroOutputCore(hero, _firstPickedChip) && _teammateAttackCount == 0)
            {
                _routeAttack = true;
            }
            else if (_engine.IsAttackLeaningChip(_firstPickedChip))
            {
                _deviationNote = "首筹码「" + _firstPickedChip + "」偏主C，与默认辅助流不符，已按默认辅助流继续推荐";
            }
        }

        private enum VerdictKind { None, Suggest, Avoid }

        private VerdictKind VerdictFor(AdvisorResult res, CandidateResult c)
        {
            if (c.Superseded || c.Unrecorded || _engine == null) return VerdictKind.None;
            if (!_heroSupportDefault) return c.IsTop ? VerdictKind.Suggest : VerdictKind.None;
            bool attackLean = _engine.IsAttackLeaningChip(c.Name);
            if (!_routeAttack && attackLean)
            {
                bool coreAllowed = _offerIsFirst && _teammateAttackCount == 0 && _engine.IsHeroOutputCore(res.HeroName, c.Name);
                return coreAllowed ? VerdictKind.Suggest : VerdictKind.Avoid;
            }
            return c.IsTop ? VerdictKind.Suggest : VerdictKind.None;
        }

        private bool IsCoreSwitchOffer(AdvisorResult res, CandidateResult c)
        {
            if (_engine == null || _routeAttack || !_offerIsFirst || _teammateAttackCount != 0) return false;
            if (!_heroSupportDefault || c.Superseded || c.Unrecorded) return false;
            return _engine.IsHeroOutputCore(res.HeroName, c.Name);
        }

        // ------------------------------------------------------------------ 主线程：读取对局状态

        private bool IsInBattle()
        {
            try
            {
                if (!SimpleSingletonProvider<Core.Scene.SceneManager>.hasInstance) return false;
                if (SimpleSingletonProvider<Core.Scene.SceneManager>.inst.currentType.Value != SceneType.Battle) return false;
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return false;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                return gm != null && gm.battle != null;
            }
            catch { return false; }
        }

        private void EnsureSelfId()
        {
            if (_selfPlayerId != 0) return;
            try
            {
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                var battle = gm != null ? gm.battle : null;
                if (battle == null || battle.PlayerDatas == null) return;
                for (int i = 0; i < battle.PlayerDatas.Count; i++)
                {
                    var pd = battle.PlayerDatas[i];
                    if (pd == null || pd.player == null) continue;
                    if (Players.IsSelf(pd.player.Id))
                    {
                        _selfPlayerId = pd.player.Id;
                        return;
                    }
                }
            }
            catch { }
        }

        private int ResolveRound()
        {
            try
            {
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return 0;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                var room = gm != null && gm.room != null ? gm.room.curRoomInfo : null;
                return room != null ? room.Round : 0;
            }
            catch { return 0; }
        }

        private int ResolveStar()
        {
            try
            {
                if (_selfPlayerId == 0) return 0;
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return 0;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                var battle = gm != null ? gm.battle : null;
                if (battle != null)
                {
                    var pd = battle.GetPlayerDataById(_selfPlayerId);
                    if (pd != null && pd.Property != null) return pd.Property.level.Value;
                }
                var all = Players.All();
                for (int i = 0; i < all.Count; i++)
                {
                    var p = all[i];
                    if (p == null || p.player == null || p.player.Id != _selfPlayerId) continue;
                    return p.Property != null ? p.Property.level.Value : 0;
                }
            }
            catch { }
            return 0;
        }

        private int ResolveRerolls()
        {
            try
            {
                if (_selfPlayerId != 0) return GameEvents.RelicRerollRemaining(_selfPlayerId);
            }
            catch { }
            return -1;
        }

        private string ResolveHeroName()
        {
            if (_heroId > 0)
            {
                try
                {
                    string n = Names.Character(_heroId);
                    if (!string.IsNullOrEmpty(n) && n != "角色" + _heroId)
                    {
                        _heroName = n;
                        return n;
                    }
                }
                catch { }
            }
            if (!string.IsNullOrEmpty(_heroName)) return _heroName;
            try
            {
                if (_selfPlayerId == 0) return null;
                if (!SimpleSingletonProvider<GameLogicManager>.hasInstance) return null;
                var gm = SimpleSingletonProvider<GameLogicManager>.inst;
                int heroId = 0;
                var battle = gm != null ? gm.battle : null;
                var pd = battle != null ? battle.GetPlayerDataById(_selfPlayerId) : null;
                if (pd != null && pd.player != null)
                {
                    if (pd.player.Hero != null && pd.player.Hero.HeroId > 0) heroId = pd.player.Hero.HeroId;
                    else if (pd.player.characterConfig != null && pd.player.characterConfig.Id > 0) heroId = pd.player.characterConfig.Id;
                }
                if (heroId == 0)
                {
                    var room = gm != null && gm.room != null ? gm.room.curRoomInfo : null;
                    if (room != null && room.Players != null)
                    {
                        for (int i = 0; i < room.Players.Count; i++)
                        {
                            var p = room.Players[i];
                            if (p == null || p.Id != _selfPlayerId) continue;
                            if (p.Hero != null && p.Hero.HeroId > 0) heroId = p.Hero.HeroId;
                            else if (p.characterConfig != null && p.characterConfig.Id > 0) heroId = p.characterConfig.Id;
                            else if (p.serverPlayer != null && p.serverPlayer.Hero != null && p.serverPlayer.Hero.HeroId > 0) heroId = p.serverPlayer.Hero.HeroId;
                            break;
                        }
                    }
                }
                if (heroId > 0)
                {
                    _heroId = heroId;
                    string name = Names.Character(heroId);
                    if (!string.IsNullOrEmpty(name) && name != "角色" + heroId)
                    {
                        _heroName = name;
                        return name;
                    }
                }
            }
            catch { }
            return _heroName;
        }

        private static string SafeRelicName(int relicId)
        {
            try
            {
                string n = Names.Relic(relicId, false);
                if (!string.IsNullOrEmpty(n)) return n;
            }
            catch { }
            return "未知筹码";
        }

        private static int SafeQuality(int relicId)
        {
            try { return ConfigReads.RelicQuality(relicId); }
            catch { return 0; }
        }

        private static string QualityName(int q)
        {
            if (q == 1) return "蓝";
            if (q == 2) return "紫";
            if (q == 3) return "金";
            return "";
        }

        // ------------------------------------------------------------------ 绘制

        private void Draw()
        {
            try
            {
                if (!_enabled)
                {
                    _annotator.Restore();
                    _overlay.Hide();
                    return;
                }
                var now = DateTime.UtcNow;
                if (now >= _nextAnnotUtc)
                {
                    _nextAnnotUtc = now.AddMilliseconds(150);
                    UpdateCardAnnotations();
                }
                bool inBattle = IsInBattle();
                // 开启卡面标注时，推荐信息直接写在候选卡上，不再弹左上角悬浮推荐窗，避免重复
                if (inBattle && _result != null && now <= _offerUntilUtc && !_annotateCards)
                {
                    if (_cachedText == null || _cachedVersion != _resultVersion)
                    {
                        _cachedText = BuildPanelText(_result);
                        _cachedVersion = _resultVersion;
                    }
                    _overlay.Render(_cachedText, _panelWidth, _offsetX, _offsetY, _fontSize);
                    return;
                }
                if (!string.IsNullOrEmpty(_hintText) && now <= _hintUntilUtc)
                {
                    _overlay.Render(_hintText, _panelWidth, _offsetX, _offsetY, _fontSize);
                    return;
                }
                _overlay.Hide();
            }
            catch (Exception ex)
            {
                _overlay.Hide();
                WarnOnce("draw", ex);
            }
        }

        private void UpdateCardAnnotations()
        {
            if (!_annotateCards || _result == null || _result.Candidates == null || _result.Candidates.Count == 0)
            {
                _annotator.Restore();
                return;
            }
            var list = new List<CardAnnotation>();
            bool rerollTop = _result.Reroll != null && _result.Reroll.IsTop;
            for (int i = 0; i < _result.Candidates.Count; i++)
            {
                var c = _result.Candidates[i];
                list.Add(new CardAnnotation
                {
                    Name = !string.IsNullOrEmpty(c.InputName) ? c.InputName : c.Name,
                    AltName = c.Name,
                    Html = BuildCardReasonHtml(_result, c),
                    IsTop = c.IsTop && !rerollTop,
                });
            }
            bool showReroll = _result.Reroll != null && _result.Reroll.HasReroll;
            string rerollText = "";
            if (showReroll)
            {
                bool bestIsReroll = _result.Reroll.IsTop;
                string col = bestIsReroll ? "#FFD166" : "#9AA7B8";
                int pb = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, _result.Reroll.PBetter)) * 100.0);
                string pbText = pb <= 0 ? "0%" : (pb >= 100 ? "100%" : pb.ToString() + "%");
                rerollText = "[color=" + col + "][b]" + (bestIsReroll ? "建议刷新" : "不建议刷新") + "[/b][/color]\n[color=" + col + "]更优概率 " + pbText + "[/color]";
            }
            int hintFs = Math.Max(12, _fontSize - 4);
            _annotator.Apply(list, showReroll, rerollText, hintFs);
        }

        private string BuildCardReasonHtml(AdvisorResult res, CandidateResult c)
        {
            if (c.Superseded)
                return "[color=#8A94A6]被" + Escape(c.SupersededBy) + "上位替代[/color]";
            var verdict = VerdictFor(res, c);
            string color = verdict == VerdictKind.Avoid ? "#FF5B52" : (c.IsTop ? "#FFD166" : "#B8C4D6");
            string prefix;
            if (verdict == VerdictKind.Avoid) prefix = "不建议选：";
            else if (verdict == VerdictKind.Suggest) prefix = "建议选：";
            else prefix = "理由：";
            var tags = new List<string>();
            if (_showReasons && c.Tags != null)
            {
                int limit = _maxReasons > 0 ? _maxReasons : c.Tags.Count;
                for (int i = 0; i < c.Tags.Count && i < limit; i++)
                {
                    if (!string.IsNullOrEmpty(c.Tags[i])) tags.Add(Escape(c.Tags[i]));
                }
            }
            if (tags.Count == 0)
            {
                if (verdict == VerdictKind.Avoid && _heroSupportDefault && !_routeAttack)
                    tags.Add("偏主C，会偏离默认辅助路线");
                else if (!string.IsNullOrEmpty(c.LookaheadShort)) tags.Add(Escape(c.LookaheadShort));
                else if (_showPercent) tags.Add("推荐度 " + AdvisorEngine.PercentText(c.ShownPercent, false));
                else tags.Add("综合适配");
            }
            string body = string.Join("；", tags.ToArray());
            if (verdict != VerdictKind.Avoid && _showPercent)
                body = AdvisorEngine.PercentText(c.ShownPercent, false) + " · " + body;
            return "[color=" + color + "]" + prefix + body + "[/color]";
        }

        private string BuildPanelText(AdvisorResult res)
        {
            const string green = "#45D46B";
            const string red = "#FF5555";
            int bigSize = Math.Min(32, _fontSize + 4);
            int smallSize = Math.Max(12, _fontSize - 3);
            var sb = new StringBuilder();
            sb.Append("[color=#FFD86B][b]筹码推荐[/b][/color] [color=#9AA7B8]· ")
              .Append(Escape(string.IsNullOrEmpty(res.HeroName) ? "角色未知" : res.HeroName));
            if (res.Round > 0) sb.Append(" · 第 ").Append(res.Round).Append(" 轮");
            sb.Append("[/color]");

            if (!string.IsNullOrEmpty(_resolvedMapName) || !string.IsNullOrEmpty(_resolvedDifficultyName))
            {
                sb.Append("\n[color=#9AA7B8]");
                if (!string.IsNullOrEmpty(_resolvedMapName)) sb.Append("地图：").Append(Escape(_resolvedMapName));
                if (!string.IsNullOrEmpty(_resolvedMapName) && !string.IsNullOrEmpty(_resolvedDifficultyName)) sb.Append(" · ");
                if (!string.IsNullOrEmpty(_resolvedDifficultyName)) sb.Append("难度：").Append(Escape(_resolvedDifficultyName));
                sb.Append("[/color]");
            }
            if (res.SchemeActive && !string.IsNullOrEmpty(res.SchemeName))
                sb.Append("\n[color=#FFD86B]方案：").Append(Escape(res.SchemeName)).Append("[/color]");

            // 本局流派状态
            if (_engine != null && !string.IsNullOrEmpty(res.HeroName))
            {
                var info = _engine.DescribeHero(res.HeroName);
                if (info.Known && _heroSupportDefault)
                {
                    string schools = info.Schools.Count > 0 ? string.Join("、", info.Schools.ToArray()) : "通用";
                    if (_routeAttack)
                    {
                        sb.Append("\n[color=").Append(green).Append("]流派：主C流");
                        if (!string.IsNullOrEmpty(_firstPickedChip)) sb.Append("（首筹码：").Append(Escape(_firstPickedChip)).Append("）");
                        sb.Append("[/color]");
                    }
                    else
                    {
                        sb.Append("\n[color=#9AA7B8]流派：默认辅助流 · 推荐流派：").Append(Escape(schools)).Append("[/color]");
                    }
                }
                else if (info.Known && (info.Kind == "主C" || info.Kind == "辅C"))
                {
                    string schools = info.Schools.Count > 0 ? string.Join("、", info.Schools.ToArray()) : "通用";
                    sb.Append("\n[color=#9AA7B8]流派：").Append(info.Kind == "辅C" ? "主C流（辅C）" : "主C流").Append(" · 推荐流派：").Append(Escape(schools)).Append("[/color]");
                }
            }
            if (!string.IsNullOrEmpty(_deviationNote))
                sb.Append("\n[color=").Append(red).Append("][size=").Append(smallSize).Append("]提醒：").Append(Escape(_deviationNote)).Append("[/size][/color]");

            // 首筹码可转主C流的提示（仅当候选里有输出核心、队里无主C倾向）
            if (_engine != null && !_routeAttack && _heroSupportDefault && _offerIsFirst && _teammateAttackCount == 0)
            {
                for (int i = 0; i < res.Candidates.Count; i++)
                {
                    if (!IsCoreSwitchOffer(res, res.Candidates[i])) continue;
                    sb.Append("\n[color=#FFD86B][size=").Append(smallSize).Append("]首筹码选「").Append(Escape(res.Candidates[i].Name))
                      .Append("」是你的输出核心，队里暂无主C倾向，可合理转主C流[/size][/color]");
                    break;
                }
            }

            int n = res.Candidates.Count;
            sb.Append("\n[color=#2F3D5C]────────────────────[/color]");
            var order = new List<int>();
            if (res.SchemeActive && res.Order != null && res.Order.Count == n)
            {
                order.AddRange(res.Order);
            }
            else
            {
                for (int i = 0; i < n; i++) order.Add(i);
                if (_sortByPercent)
                {
                    // 稳定降序：按 Percent
                    for (int i = 1; i < order.Count; i++)
                    {
                        int cur = order[i];
                        double curP = res.Candidates[cur].Superseded ? -1.0 : res.Candidates[cur].Percent;
                        int j = i - 1;
                        while (j >= 0)
                        {
                            double prevP = res.Candidates[order[j]].Superseded ? -1.0 : res.Candidates[order[j]].Percent;
                            if (curP > prevP + 1e-12) { order[j + 1] = order[j]; j--; }
                            else break;
                        }
                        order[j + 1] = cur;
                    }
                }
            }

            int activeCount = 0;
            for (int i = 0; i < n; i++) if (!res.Candidates[i].Superseded) activeCount++;

            for (int k = 0; k < order.Count; k++)
            {
                var c = res.Candidates[order[k]];
                sb.Append('\n');
                if (c.Superseded)
                {
                    sb.Append("[color=#8A94A6]· ").Append(Escape(c.Name)).Append("[/color]  [color=#8A94A6]被")
                      .Append(Escape(c.SupersededBy)).Append("上位替代[/color]");
                    continue;
                }
                string pct = AdvisorEngine.PercentText(c.ShownPercent, activeCount <= 1);
                var verdict = VerdictFor(res, c);
                if (c.IsTop)
                {
                    sb.Append("[color=#FFD54A][b]★ ").Append(Escape(c.Name)).Append("[/b][/color]");
                    if (_showPercent) sb.Append("  [color=#FFD54A][b]推荐度 ").Append(pct).Append("[/b][/color]");
                    sb.Append("  [color=#FFD54A]首推[/color]");
                }
                else
                {
                    sb.Append("[color=#E6F0FF]◇ ").Append(Escape(c.Name)).Append("[/color]");
                    if (_showPercent) sb.Append("  [color=#9AA7B8]推荐度 ").Append(pct).Append("[/color]");
                }
                if (res.SchemeActive && !string.IsNullOrEmpty(c.TierLabel))
                    sb.Append("  [color=#FFD86B]").Append(Escape(c.TierLabel)).Append("[/color]");
                if (verdict == VerdictKind.Suggest)
                    sb.Append("  [color=").Append(green).Append("][size=").Append(bigSize).Append("][b]建议选[/b][/size][/color]");
                else if (verdict == VerdictKind.Avoid)
                    sb.Append("  [color=").Append(red).Append("][size=").Append(smallSize).Append("]不建议选[/size][/color]");
                if (verdict == VerdictKind.Avoid && _heroSupportDefault && !_routeAttack)
                    sb.Append("\n    [color=").Append(red).Append("][size=").Append(smallSize).Append("]偏主C：选了会偏离默认辅助路线")
                      .Append(_teammateAttackCount > 0 ? "；队友已有主C倾向，不建议抢主C" : "").Append("[/size][/color]");
                if (_showReasons && c.Tags != null && c.Tags.Count > 0)
                {
                    sb.Append("\n    [color=#B8C4D6]");
                    for (int t = 0; t < c.Tags.Count; t++)
                    {
                        if (t > 0) sb.Append("；");
                        sb.Append(Escape(c.Tags[t]));
                    }
                    sb.Append("[/color]");
                }
            }

            if (res.Reroll != null && res.Reroll.HasReroll)
            {
                var rr = res.Reroll;
                sb.Append('\n');
                string rpct = AdvisorEngine.PercentText(rr.ShownPercent, false);
                if (rr.IsTop)
                {
                    sb.Append("[color=#FFD54A][b]★ 刷新[/b][/color]");
                    if (_showPercent) sb.Append("  [color=#FFD54A][b]推荐度 ").Append(rpct).Append("[/b][/color]");
                    sb.Append("  [color=#FFD54A]首推[/color]");
                    sb.Append("  [color=").Append(green).Append("][size=").Append(bigSize).Append("][b]建议刷新[/b][/size][/color]");
                }
                else
                {
                    sb.Append("[color=#9FD8FF]◇ 刷新[/color]");
                    if (_showPercent) sb.Append("  [color=#9AA7B8]推荐度 ").Append(rpct).Append("[/color]");
                }
                if (_showReasons && rr.Tags != null && rr.Tags.Count > 0)
                {
                    sb.Append("\n    [color=#B8C4D6]");
                    int limit = _maxReasons > 0 ? Math.Min(rr.Tags.Count, Math.Max(1, _maxReasons)) : rr.Tags.Count;
                    for (int t = 0; t < limit; t++)
                    {
                        if (t > 0) sb.Append("；");
                        sb.Append(Escape(rr.Tags[t]));
                    }
                    sb.Append("[/color]");
                }
            }

            if (!string.IsNullOrEmpty(res.Note))
                sb.Append("\n[color=#9AA7B8]").Append(Escape(res.Note)).Append("[/color]");
            if (res.Notes != null)
            {
                for (int i = 0; i < res.Notes.Count; i++)
                {
                    if (string.IsNullOrEmpty(res.Notes[i])) continue;
                    sb.Append("\n[color=#9AA7B8]").Append(Escape(res.Notes[i])).Append("[/color]");
                }
            }
            return sb.ToString();
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('[', '［').Replace(']', '］').Replace('\r', ' ').Replace('\n', ' ');
        }

        private void WarnOnce(string key, Exception ex)
        {
            string msg = key + ":" + ex.GetType().Name + ":" + ex.Message;
            if (msg == _lastWarn) return;
            _lastWarn = msg;
            Log.Warn("筹码推荐助手异常 [" + key + "] " + ex.GetType().Name + ": " + ex.Message);
        }

        private void Stop()
        {
            UpdateEvents.LateUpdate -= Draw;
            GameEvents.RelicOffered -= OnRelicOffered;
            GameEvents.RelicSelected -= OnRelicSelected;
            GameEvents.RelicResult -= OnRelicResult;
            GameEvents.RelicsSynced -= OnRelicsSynced;
            GameEvents.HeroSelected -= OnHeroSelected;
            GameEvents.HeroSelectionStarted -= OnHeroSelectionStarted;
            GameEvents.MatchSuccess -= OnMatchSuccess;
            try { _annotator.Restore(); } catch { }
            _overlay.Clear();
        }

        public override void OnUnload()
        {
            Stop();
        }
    }
}
