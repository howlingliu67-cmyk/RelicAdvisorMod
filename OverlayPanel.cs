using System;
using FairyGUI;
using UnityEngine;

namespace RelicAdvisorMod
{
    /// <summary>FairyGUI 悬浮面板：圆角卡片 + 柔和阴影 + 金色侧边条 + 支持 UBB 的多行文本。</summary>
    internal sealed class AdvisorOverlayPanel
    {
        private const float PadLeft = 22f;
        private const float PadRight = 14f;
        private const float PadTop = 12f;
        private const float PadBottom = 12f;
        private const float CornerRadius = 12f;

        private readonly string _name;
        private readonly int _sortingOrder;
        private GComponent _layer;
        private GGraph _shadow;
        private GGraph _border;
        private GGraph _bg;
        private GGraph _accent;
        private GTextField _text;
        private int _lastFontSize = -1;
        private string _lastRenderedText;
        private float _lastPanelWidth;
        private float _lastPanelHeight;
        private float _lastRootWidth;
        private float _lastRootHeight;
        private float _lastOffsetX;
        private float _lastOffsetY;

        public bool IsVisible { get { return _layer != null && !_layer.isDisposed && _layer.visible; } }

        public AdvisorOverlayPanel(string name, int sortingOrder)
        {
            _name = name;
            _sortingOrder = sortingOrder;
        }

        public void Clear()
        {
            if (_text != null) { _text.Dispose(); _text = null; }
            if (_accent != null) { _accent.Dispose(); _accent = null; }
            if (_bg != null) { _bg.Dispose(); _bg = null; }
            if (_border != null) { _border.Dispose(); _border = null; }
            if (_shadow != null) { _shadow.Dispose(); _shadow = null; }
            if (_layer != null) { _layer.Dispose(); _layer = null; }
            _lastFontSize = -1;
            _lastRenderedText = null;
            _lastPanelWidth = 0f;
            _lastPanelHeight = 0f;
            _lastRootWidth = 0f;
            _lastRootHeight = 0f;
            _lastOffsetX = 0f;
            _lastOffsetY = 0f;
        }

        public void Hide()
        {
            if (_layer != null && !_layer.isDisposed) _layer.visible = false;
        }

        public void Render(string text, float configuredPanelWidth, float offsetX, float offsetY, int fontSize)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }
            var root = GRoot.inst;
            if (root == null) return;

            EnsureLayer(root);
            EnsureElements(fontSize);

            bool textChanged = text != _lastRenderedText;
            bool rootChanged = Math.Abs(root.width - _lastRootWidth) > 0.5f || Math.Abs(root.height - _lastRootHeight) > 0.5f;
            bool posChanged = Math.Abs(offsetX - _lastOffsetX) > 0.5f || Math.Abs(offsetY - _lastOffsetY) > 0.5f;

            if (textChanged)
            {
                _lastRenderedText = text;
                _text.text = text;

                _lastPanelWidth = Math.Max(configuredPanelWidth, _text.textWidth + PadLeft + PadRight);
                _lastPanelHeight = Math.Max(46f, _text.textHeight + PadTop + PadBottom);

                DrawChrome();
            }

            if (textChanged || rootChanged || posChanged)
            {
                _lastRootWidth = root.width;
                _lastRootHeight = root.height;
                _lastOffsetX = offsetX;
                _lastOffsetY = offsetY;

                float x = Math.Max(0f, Math.Min(root.width - _lastPanelWidth - 4f, offsetX));
                float y = Math.Max(0f, Math.Min(root.height - _lastPanelHeight - 4f, offsetY));

                _shadow.SetXY(x + 2f, y + 4f);
                _border.SetXY(x, y);
                _bg.SetXY(x + 1f, y + 1f);
                _accent.SetXY(x + 8f, y + 14f);
                _text.SetXY(x + PadLeft, y + PadTop);
            }

            if (!_layer.visible) _layer.visible = true;
        }

        private static float[] Radii(float r)
        {
            return new float[] { r, r, r, r };
        }

        private void DrawChrome()
        {
            float w = _lastPanelWidth;
            float h = _lastPanelHeight;
            // 阴影
            _shadow.DrawRoundRect(w, h, new Color(0f, 0f, 0f, 0.34f), Radii(CornerRadius + 1f));
            // 淡蓝描边 + 深蓝半透明卡片底
            _border.DrawRoundRect(w, h, new Color(0.45f, 0.58f, 0.85f, 0.55f), Radii(CornerRadius));
            _bg.DrawRoundRect(Math.Max(2f, w - 2f), Math.Max(2f, h - 2f), new Color(0.055f, 0.072f, 0.115f, 0.94f), Radii(CornerRadius - 1f));
            // 左侧金色强调条
            float barHeight = Math.Max(12f, h - 28f);
            _accent.DrawRoundRect(3f, barHeight, new Color(1f, 0.82f, 0.38f, 0.92f), Radii(1.5f));
        }

        private void EnsureLayer(GRoot root)
        {
            if (_layer != null && !_layer.isDisposed && _layer.parent == root) return;
            Clear();
            _layer = new GComponent { name = _name, touchable = false, sortingOrder = _sortingOrder };
            root.AddChild(_layer);
        }

        private void EnsureElements(int fontSize)
        {
            if (_shadow == null || _shadow.isDisposed)
            {
                _shadow = new GGraph { touchable = false };
                _layer.AddChild(_shadow);
            }
            if (_border == null || _border.isDisposed)
            {
                _border = new GGraph { touchable = false };
                _layer.AddChild(_border);
            }
            if (_bg == null || _bg.isDisposed)
            {
                _bg = new GGraph { touchable = false };
                _layer.AddChild(_bg);
            }
            if (_accent == null || _accent.isDisposed)
            {
                _accent = new GGraph { touchable = false };
                _layer.AddChild(_accent);
            }

            int clampedFontSize = Math.Max(12, Math.Min(32, fontSize));
            if (_text == null || _text.isDisposed || _lastFontSize != clampedFontSize)
            {
                if (_text != null && !_text.isDisposed) _text.Dispose();
                _lastFontSize = clampedFontSize;
                _lastRenderedText = null;

                // AutoSizeType.Both 会让 wordWrap = false，避开 FairyGUI 中文标点折行的死循环
                _text = new GTextField
                {
                    touchable = false,
                    autoSize = AutoSizeType.Both,
                    UBBEnabled = true,
                };

                var tf = new TextFormat
                {
                    size = clampedFontSize,
                    bold = true,
                    color = Color.white,
                    outline = 1.5f,
                    outlineColor = new Color(0f, 0f, 0f, 0.88f),
                };
                try
                {
                    if (!string.IsNullOrEmpty(UIConfig.defaultFont)) tf.font = UIConfig.defaultFont;
                }
                catch { }

                _text.textFormat = tf;
                _layer.AddChild(_text);
            }
        }
    }
}
