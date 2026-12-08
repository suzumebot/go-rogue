using System;
using System.Collections.Generic;
using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>手札の1枚: 左端にレア度の色、形の小さな図、名前。選んでいる札は朱の枠、置けない札は薄くする。</summary>
    internal sealed class CardTile
    {
        private readonly Button _button;
        private readonly Image _face;
        private readonly Outline _outline;
        private readonly Image _rarity;
        private readonly TextMeshProUGUI _name;
        private readonly TextMeshProUGUI _key;
        private readonly RectTransform _shape;
        private readonly CanvasGroup _group;
        private readonly List<Image> _dots = new List<Image>();
        private string _shownShape;

        public RectTransform Rect { get; }

        public CardTile(Transform parent, string name, Vector2 position, Vector2 size, int index, Action<int> onClick)
        {
            _button = UiKit.CreateButton(name, parent, "", 24f, () => onClick(index), "se_button");
            Rect = (RectTransform)_button.transform;
            UiKit.Place(Rect, new Vector2(0.5f, 0.5f), position, size);
            _face = _button.GetComponent<Image>();
            _outline = _button.GetComponent<Outline>();
            _group = _button.gameObject.AddComponent<CanvasGroup>();

            _rarity = UiKit.CreateImage("Rarity", Rect, Theme.Rarity[1]);
            UiKit.Place(_rarity.rectTransform, new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(10f, size.y - 4f));

            _shape = UiKit.CreateRect("Shape", Rect);
            UiKit.Place(_shape, new Vector2(0.5f, 1f), new Vector2(0f, -size.y * 0.3f), new Vector2(size.x * 0.7f, size.y * 0.42f));

            _name = Theme.Text(Rect, "Name", "", 26f, Theme.Ink);
            UiKit.Place(_name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, size.y * 0.22f), new Vector2(size.x - 16f, size.y * 0.36f));
            _name.enableAutoSizing = true;
            _name.fontSizeMin = 14f;
            _name.fontSizeMax = 26f;

            _key = Theme.Text(Rect, "Key", (index + 1).ToString(), 18f, Theme.Sub, TextAlignmentOptions.TopRight);
            UiKit.Place(_key.rectTransform, new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(30f, 24f));
        }

        public void Show(bool visible)
        {
            _button.gameObject.SetActive(visible);
        }

        public void Set(Card card, string shapeKey, bool selected, bool playable, bool single, int oi)
        {
            var def = card.Def;
            _name.text = card.Label;
            _rarity.color = Theme.Rarity[Mathf.Clamp(def.Rar, 0, 4)];
            _face.color = selected ? Theme.Hex(0xFBE9E3) : Theme.Card;
            if (_outline != null)
            {
                _outline.effectColor = selected ? Theme.You : Theme.Line;
                _outline.effectDistance = selected ? new Vector2(5f, -5f) : new Vector2(2f, -2f);
            }

            _group.alpha = playable ? 1f : 0.45f;
            string shape = single ? Shapes.Normal : shapeKey;
            if (def.Action != null)
            {
                shape = null; // 置かない石（歩石・崩し石・立入禁止石・仕切り直し石）は形を出さない
            }

            // 選んでいる札は、今の向き（回転・反転）で形を描く
            string shown = shape + "/" + oi;
            if (shown != _shownShape)
            {
                _shownShape = shown;
                DrawShape(shape, oi);
            }
        }

        private void DrawShape(string key, int oi)
        {
            foreach (var d in _dots)
            {
                UnityEngine.Object.Destroy(d.gameObject);
            }

            _dots.Clear();
            if (key == null || !Shapes.Exists(key))
            {
                return;
            }

            var all = Shapes.Orients(key).All;
            var o = all[Mathf.Clamp(oi, 0, all.Count - 1)];
            var size = _shape.rect.size;
            if (size.x <= 0f)
            {
                size = _shape.sizeDelta;
            }

            float cell = Mathf.Min(size.x / Mathf.Max(3, o.W), size.y / Mathf.Max(3, o.H));
            for (int i = 0; i < o.Count; i++)
            {
                var dot = UiKit.CreateImage("Dot", _shape, Color.white, UiKit.StoneBlack);
                float x = (o.Cols[i] - (o.W - 1) / 2f) * cell, y = -(o.Rows[i] - (o.H - 1) / 2f) * cell;
                UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(cell * 0.86f, cell * 0.86f));
                _dots.Add(dot);
            }
        }
    }
}
