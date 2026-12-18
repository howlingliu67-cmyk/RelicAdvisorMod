using System;
using System.Collections.Generic;
using FairyGUI;
using UI;

namespace RelicAdvisorMod
{
    internal sealed class CardAnnotation
    {
        public string Name = "";
        public string Html = "";
        public bool IsTop;
    }

    /// <summary>
    /// 在游戏选筹码窗口的候选卡上直接做标记：首推卡显示官方大拇指图标，每张卡描述前插入推荐理由。
    /// 只改文本与图标可见性，窗口关闭/选完/关闭功能时恢复原样。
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
        }

        private readonly List<Backup> _backups = new List<Backup>();

        public void Restore()
        {
            for (int i = 0; i < _backups.Count; i++)
            {
                var b = _backups[i];
                try
                {
                    if (b == null || b.Item == null || b.Item.isDisposed) continue;
                    if (b.Item.txt_tltle != null) b.Item.txt_tltle.text = b.Title ?? "";
                    if (b.Item.txt_Desc != null) b.Item.txt_Desc.text = b.Desc ?? "";
                    if (b.Item.txt_Recommend != null) b.Item.txt_Recommend.visible = b.RecVis;
                    if (b.Item.txt_ParticularlyRecommend != null) b.Item.txt_ParticularlyRecommend.visible = b.StrongVis;
                }
                catch { }
            }
            _backups.Clear();
        }

        public void Apply(IList<CardAnnotation> annotations)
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
                    try
                    {
                        if (b != null && b.Item != null && !b.Item.isDisposed)
                        {
                            if (b.Item.txt_tltle != null) b.Item.txt_tltle.text = b.Title ?? "";
                            if (b.Item.txt_Desc != null) b.Item.txt_Desc.text = b.Desc ?? "";
                            if (b.Item.txt_Recommend != null) b.Item.txt_Recommend.visible = b.RecVis;
                            if (b.Item.txt_ParticularlyRecommend != null) b.Item.txt_ParticularlyRecommend.visible = b.StrongVis;
                        }
                    }
                    catch { }
                    _backups.RemoveAt(i);
                }
            }

            // 逐个备份原始状态
            var byItem = new Dictionary<UIRelic_Button_Item, Backup>();
            for (int i = 0; i < _backups.Count; i++) byItem[_backups[i].Item] = _backups[i];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (byItem.ContainsKey(it)) continue;
                var b = new Backup
                {
                    Item = it,
                    Title = it.txt_tltle != null ? it.txt_tltle.text : "",
                    Desc = it.txt_Desc != null ? it.txt_Desc.text : "",
                    RecVis = it.txt_Recommend != null && it.txt_Recommend.visible,
                    StrongVis = it.txt_ParticularlyRecommend != null && it.txt_ParticularlyRecommend.visible,
                };
                _backups.Add(b);
                byItem[it] = b;
            }

            bool byNameMatched = false;
            for (int i = 0; i < items.Count; i++)
            {
                var b = byItem[items[i]];
                string title = (b.Title ?? "").Trim();
                for (int k = 0; k < annotations.Count; k++)
                {
                    if (string.Equals(annotations[k].Name, title, StringComparison.Ordinal))
                    {
                        byNameMatched = true;
                        break;
                    }
                }
                if (byNameMatched) break;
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
                        if (string.Equals(annotations[k].Name, title, StringComparison.Ordinal))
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
                        if (it.txt_tltle != null) it.txt_tltle.text = b.Title ?? "";
                        if (it.txt_Desc != null) it.txt_Desc.text = b.Desc ?? "";
                        if (it.txt_Recommend != null) it.txt_Recommend.visible = b.RecVis;
                        if (it.txt_ParticularlyRecommend != null) it.txt_ParticularlyRecommend.visible = b.StrongVis;
                        continue;
                    }
                    if (it.txt_tltle != null) it.txt_tltle.text = b.Title ?? "";
                    if (it.txt_Desc != null)
                    {
                        it.txt_Desc.text = string.IsNullOrEmpty(ann.Html)
                            ? (b.Desc ?? "")
                            : ann.Html + "\n" + (b.Desc ?? "");
                    }
                    // 官方大拇指图标：首推卡亮起普通推荐图标，其余卡及强烈推荐图标先隐藏
                    if (it.txt_Recommend != null) it.txt_Recommend.visible = ann.IsTop;
                    if (it.txt_ParticularlyRecommend != null) it.txt_ParticularlyRecommend.visible = false;
                }
                catch { }
            }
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
