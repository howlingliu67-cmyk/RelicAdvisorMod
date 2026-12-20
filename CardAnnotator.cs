using System;
using System.Collections.Generic;
using FairyGUI;
using UI;
using UnityEngine;

namespace RelicAdvisorMod
{
    internal sealed class CardAnnotation
    {
        public string Name = "";
        public string AltName = "";
        public string Html = "";
        public bool IsTop;
    }

    /// <summary>
    /// 在游戏选筹码窗口的候选卡上做标记：描述前插入紧凑的单行理由，首推卡点亮官方大拇指图标，并在刷新按钮下方显示刷新建议。
    /// 不改动游戏卡面的标题；窗口关闭/选完/关闭功能时恢复原样。
    /// 游戏每次发新一组筹码时会复用同一批 UIRelic_Button_Item 控件并重新渲染标题/描述/图标，
    /// 所以备份不能按控件实例永久缓存：每轮都要确认控件里还是原来的内容，否则重新读取游戏刚渲染的数据。
    /// </summary>
    internal sealed class CardAnnotator
    {
        private sealed class Backup
        {
            public UIRelic_Button_Item Item;
            public string Title;
            public string Desc;
            public bool RecVis;
            public bool StrongVis;
            public bool Annotated;
            public string AppliedDesc;
            public bool AppliedRecVis;
            public bool AppliedStrongVis;
        }

        private readonly List<Backup> _backups = new List<Backup>();
        private GTextField _rerollText;
        private GComponent _rerollParent;

        private void RemoveRerollHint()
        {
            try
            {
                if (_rerollText != null && !_rerollText.isDisposed)
                {
                    if (_rerollParent != null && !_rerollParent.isDisposed && _rerollText.parent == _rerollParent)
                        _rerollParent.RemoveChild(_rerollText);
                    _rerollText.Dispose();
                }
            }
            catch { }
            _rerollText = null;
            _rerollParent = null;
        }

        private static string GetTitleText(UIRelic_Button_Item it)
        {
            return it != null && it.txt_tltle != null ? (it.txt_tltle.text ?? "") : "";
        }

        private static string GetDescText(UIRelic_Button_Item it)
        {
            return it != null && it.txt_Desc != null ? (it.txt_Desc.text ?? "") : "";
        }

        private static bool GetVisible(GImage img)
        {
            return img != null && img.visible;
        }

        private static bool TitleMatches(CardAnnotation ann, string title)
        {
            if (ann == null) return false;
            if (string.Equals((ann.Name ?? "").Trim(), title, StringComparison.Ordinal)) return true;
            return !string.IsNullOrEmpty(ann.AltName)
                && string.Equals(ann.AltName.Trim(), title, StringComparison.Ordinal);
        }

        private static bool IsStillAnnotated(Backup b)
        {
            if (b == null || !b.Annotated || b.Item == null || b.Item.isDisposed) return false;
            // 标题或描述被游戏重新渲染（换了一组筹码）就认为旧备份失效
            return GetTitleText(b.Item) == (b.Title ?? "")
                && GetDescText(b.Item) == (b.AppliedDesc ?? "")
                && GetVisible(b.Item.txt_Recommend) == b.AppliedRecVis
                && GetVisible(b.Item.txt_ParticularlyRecommend) == b.AppliedStrongVis;
        }

        private static void CaptureFromItem(Backup b)
        {
            var it = b.Item;
            b.Title = GetTitleText(it);
            b.Desc = GetDescText(it);
            b.RecVis = GetVisible(it.txt_Recommend);
            b.StrongVis = GetVisible(it.txt_ParticularlyRecommend);
            b.Annotated = false;
            b.AppliedDesc = null;
            b.AppliedRecVis = false;
            b.AppliedStrongVis = false;
        }

        private static void RestoreItem(Backup b)
        {
            if (b == null) return;
            try
            {
                if (b.Item == null || b.Item.isDisposed)
                {
                    b.Annotated = false;
                    return;
                }
                // 控件已被游戏重新渲染成别的筹码（或游戏自己改过），不要拿旧备份覆盖新内容
                if (!IsStillAnnotated(b))
                {
                    b.Annotated = false;
                    return;
                }
                if (b.Item.txt_Desc != null) b.Item.txt_Desc.text = b.Desc ?? "";
                if (b.Item.txt_Recommend != null) b.Item.txt_Recommend.visible = b.RecVis;
                if (b.Item.txt_ParticularlyRecommend != null) b.Item.txt_ParticularlyRecommend.visible = b.StrongVis;
                b.Annotated = false;
            }
            catch { }
        }

        public void Restore()
        {
            RemoveRerollHint();
            for (int i = 0; i < _backups.Count; i++) RestoreItem(_backups[i]);
            _backups.Clear();
        }

        public void Apply(IList<CardAnnotation> annotations, bool showRerollHint, string rerollHintText, int hintFontSize)
        {
            if (annotations == null || annotations.Count == 0)
            {
                Restore();
                return;
            }
            var window = FindRelicWindow();
            if (window == null)
            {
                Restore();
                return;
            }
            var list = window.GetChild("list_Relic") as GList;
            if (list == null)
            {
                Restore();
                return;
            }

            var items = new List<UIRelic_Button_Item>();
            for (int i = 0; i < list.numChildren; i++)
            {
                var it = list.GetChildAt(i) as UIRelic_Button_Item;
                if (it != null && !it.isDisposed) items.Add(it);
            }
            if (items.Count == 0)
            {
                Restore();
                return;
            }

            // 清理已经不在列表里的旧备份
            for (int i = _backups.Count - 1; i >= 0; i--)
            {
                var b = _backups[i];
                if (b == null || b.Item == null || b.Item.isDisposed || !items.Contains(b.Item))
                {
                    RestoreItem(b);
                    _backups.RemoveAt(i);
                }
            }

            // 逐个核对/备份：控件已被游戏重新渲染过的，旧备份作废，重新读取当前卡面
            var byItem = new Dictionary<UIRelic_Button_Item, Backup>();
            for (int i = 0; i < _backups.Count; i++) byItem[_backups[i].Item] = _backups[i];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                Backup b;
                if (!byItem.TryGetValue(it, out b))
                {
                    b = new Backup { Item = it };
                    CaptureFromItem(b);
                    _backups.Add(b);
                    byItem[it] = b;
                }
                else if (!IsStillAnnotated(b))
                {
                    CaptureFromItem(b);
                }
            }

            bool byNameMatched = false;
            for (int i = 0; i < items.Count && !byNameMatched; i++)
            {
                var b = byItem[items[i]];
                string title = (b.Title ?? "").Trim();
                for (int k = 0; k < annotations.Count; k++)
                {
                    if (TitleMatches(annotations[k], title))
                    {
                        byNameMatched = true;
                        break;
                    }
                }
            }

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var b = byItem[it];
                CardAnnotation ann = null;
                if (byNameMatched)
                {
                    string title = (b.Title ?? "").Trim();
                    for (int k = 0; k < annotations.Count; k++)
                    {
                        if (TitleMatches(annotations[k], title))
                        {
                            ann = annotations[k];
                            break;
                        }
                    }
                }
                else if (annotations.Count == items.Count && i < annotations.Count)
                {
                    ann = annotations[i];
                }
                try
                {
                    if (ann == null)
                    {
                        RestoreItem(b);
                        continue;
                    }
                    if (it.txt_Desc != null)
                    {
                        it.txt_Desc.text = string.IsNullOrEmpty(ann.Html)
                            ? (b.Desc ?? "")
                            : ann.Html + "\n" + (b.Desc ?? "");
                    }
                    // 官方大拇指图标：首推卡亮起普通推荐图标，其余卡及强烈推荐图标先隐藏
                    if (it.txt_Recommend != null) it.txt_Recommend.visible = ann.IsTop;
                    if (it.txt_ParticularlyRecommend != null) it.txt_ParticularlyRecommend.visible = false;
                    b.Annotated = true;
                    b.AppliedDesc = GetDescText(it);
                    b.AppliedRecVis = GetVisible(it.txt_Recommend);
                    b.AppliedStrongVis = GetVisible(it.txt_ParticularlyRecommend);
                }
                catch { }
            }

            ApplyRerollHint(window, showRerollHint, rerollHintText, hintFontSize);
        }

        private void ApplyRerollHint(UIRelicWindow window, bool show, string hintText, int fontSize)
        {
            if (!show || string.IsNullOrEmpty(hintText) || window.btn_Reset == null || window.btn_Reset.isDisposed)
            {
                RemoveRerollHint();
                return;
            }
            try
            {
                var btn = window.btn_Reset;
                var parent = btn.parent as GComponent;
                if (parent == null) parent = window;
                if (_rerollText != null && (_rerollText.isDisposed || _rerollParent != parent))
                    RemoveRerollHint();
                if (_rerollText == null)
                {
                    int fs = fontSize > 0 ? fontSize : 14;
                    _rerollParent = parent;
                    _rerollText = new GTextField
                    {
                        name = "RelicAdvisorRerollHint",
                        touchable = false,
                        autoSize = AutoSizeType.Both,
                        UBBEnabled = true,
                    };
                    var tf = new TextFormat
                    {
                        size = fs,
                        bold = true,
                        color = Color.white,
                        outline = 1.5f,
                        outlineColor = new Color(0f, 0f, 0f, 0.9f),
                    };
                    try { if (!string.IsNullOrEmpty(UIConfig.defaultFont)) tf.font = UIConfig.defaultFont; } catch { }
                    _rerollText.textFormat = tf;
                    parent.AddChild(_rerollText);
                }
                if (_rerollText.text != hintText) _rerollText.text = hintText;
                float bx = btn.x;
                float by = btn.y;
                float bw = btn.width;
                float bh = btn.height;
                float tx = bx + (bw - _rerollText.textWidth) * 0.5f;
                if (tx < 0f) tx = 0f;
                float ty = by + bh + 3f;
                _rerollText.SetXY(tx, ty);
            }
            catch { RemoveRerollHint(); }
        }

        private static UIRelicWindow FindRelicWindow()
        {
            try
            {
                var root = GRoot.inst;
                if (root == null) return null;
                for (int i = root.numChildren - 1; i >= 0; i--)
                {
                    var found = FindWindowIn(root.GetChildAt(i), 0);
                    if (found != null) return found;
                }
            }
            catch { }
            return null;
        }

        private static UIRelicWindow FindWindowIn(GObject o, int depth)
        {
            if (o == null || depth > 8) return null;
            var w = o as UIRelicWindow;
            if (w != null && !w.isDisposed && w.visible) return w;
            var c = o as GComponent;
            if (c == null) return null;
            for (int i = 0; i < c.numChildren; i++)
            {
                var found = FindWindowIn(c.GetChildAt(i), depth + 1);
                if (found != null) return found;
            }
            return null;
        }
    }
}
