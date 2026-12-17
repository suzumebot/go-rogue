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
        private readonly TextMeshProUGUI _sub;
        private readonly RectTransform _shape;
        private readonly CanvasGroup _group;
        private readonly List<Image> _dots = new List<Image>();
        private string _shownShape;
        private bool _playable = true;
        private bool _veiled;

        public RectTransform Rect { get; }

        /// <summary>並びの中の本来の位置（手札が詰まる動きのあいだは、ここからずらして見せる）</summary>
        public Vector2 BasePosition { get; }

        public CardTile(Transform parent, string name, Vector2 position, Vector2 size, int index, Action<int> onClick, Action<int> onEnter, Action onExit)
        {
            _button = UiKit.CreateButton(name, parent, "", 24f, () => onClick(index), "se_button");
            Rect = (RectTransform)_button.transform;
            UiKit.Place(Rect, new Vector2(0.5f, 0.5f), position, size);
            BasePosition = position;
            _face = _button.GetComponent<Image>();
            _outline = _button.GetComponent<Outline>();
            _group = _button.gameObject.AddComponent<CanvasGroup>();

            _rarity = UiKit.CreateImage("Rarity", Rect, Theme.Rarity[1]);
            UiKit.Place(_rarity.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(10f, size.y - Theme.ButtonRadius * 2f)); // 丸い角にかからない長さ

            _shape = UiKit.CreateRect("Shape", Rect);
            UiKit.Place(_shape, new Vector2(0.5f, 1f), new Vector2(0f, -size.y * 0.3f), new Vector2(size.x * 0.7f, size.y * 0.42f));

            _name = Theme.Text(Rect, "Name", "", 26f, Theme.Ink);
            UiKit.Place(_name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, size.y * 0.27f), new Vector2(size.x - 16f, size.y * 0.3f));
            _sub = Theme.Text(Rect, "Sub", "", 18f, Theme.Sub);
            UiKit.Place(_sub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, size.y * 0.08f), new Vector2(size.x - 12f, size.y * 0.14f));
            _sub.enableAutoSizing = true;
            _sub.fontSizeMin = 12f;
            _sub.fontSizeMax = 18f;
            var hover = _button.gameObject.AddComponent<HoverRelay>();
            hover.Entered = () => onEnter(index);
            hover.Exited = onExit;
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

        /// <summary>山から飛んでくる途中の札は、着くまで隠しておく（押せない）。試作の arriving と同じ</summary>
        public void Veil(bool veiled)
        {
            _veiled = veiled;
            ApplyAlpha();
        }

        /// <summary>本来の位置から offset だけずらして見せる（Vector2.zero で本来の位置）</summary>
        public void SetOffset(Vector2 offset)
        {
            Rect.anchoredPosition = BasePosition + offset;
        }

        private void ApplyAlpha()
        {
            _group.alpha = _veiled ? 0f : _playable ? 1f : 0.45f;
            _group.blocksRaycasts = !_veiled;
        }

        public void Set(Card card, string shapeKey, bool selected, bool playable, bool single, int oi, string sub, string block)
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

            _playable = playable;
            ApplyAlpha();
            // 補足（積み石の次の形・鏡写し石の形・伸び石の向き）と、置けない札の印
            _sub.text = (sub ?? "") + (string.IsNullOrEmpty(block) ? "" : (string.IsNullOrEmpty(sub) ? "" : " ") + "<color=#B4472C>" + block + "</color>");
            string shape = single ? Shapes.Normal : shapeKey;
            if (def.Action != null)
            {
                shape = null; // 置かない石（歩石・崩し石・立入禁止石・仕切り直し石）は形を出さない
            }

            // 選んでいる札は、今の向き（回転・反転）で形を描く
            bool mixed = !single && def.Effect == "mixed";
            int drawOi = mixed && !selected ? 1 : oi;
            string shown = (mixed ? card.Key : shape) + "/" + drawOi;
            if (shown != _shownShape)
            {
                _shownShape = shown;
                ShapeIcon.Clear(_dots);
                if (mixed)
                {
                    ShapeIcon.DrawMixed(_shape, card.Key, drawOi, _dots);
                }
                else
                {
                    ShapeIcon.Draw(_shape, shape, drawOi, UiKit.StoneBlack, _dots);
                }
            }
        }
    }

    /// <summary>石の形の小さな図（手札と、CPU の①②③）。</summary>
    internal static class ShapeIcon
    {
        public static void Clear(List<Image> dots)
        {
            foreach (var d in dots)
            {
                UnityEngine.Object.Destroy(d.gameObject);
            }

            dots.Clear();
        }

        /// <summary>
        /// 白黒の混ざった石（白黒二子石・オレオ・逆オレオ・市松石）の絵: 自分の色は黒、相手の色は白（試作の mixedSvg と同じ並び）。
        /// </summary>
        public static void DrawMixed(RectTransform area, string key, int oi, List<Image> dots)
        {
            var cells = new List<(int r, int c, int v)>();
            if (key == "shirokuro")
            {
                int[] dr = { -1, 0, 1, 0 }, dc = { 0, 1, 0, -1 };
                cells.Add((0, 0, Colors.P));
                cells.Add((dr[oi % 4], dc[oi % 4], Colors.C));
            }
            else if (key == "oreo" || key == "gyaku")
            {
                var all = Shapes.Orients("sanren").All;
                var o = all[oi % all.Count];
                for (int i = 0; i < o.Count; i++)
                {
                    bool mid = true;
                    for (int j = 0; j < o.Count; j++)
                    {
                        if (j != i && Mathf.Abs(o.Rows[i] - o.Rows[j]) + Mathf.Abs(o.Cols[i] - o.Cols[j]) != 1)
                        {
                            mid = false;
                        }
                    }

                    cells.Add((o.Rows[i], o.Cols[i], mid == (key == "oreo") ? Colors.C : Colors.P));
                }
            }
            else
            {
                var all = Shapes.Orients("dango").All;
                var o = all[oi % all.Count];
                for (int i = 0; i < o.Count; i++)
                {
                    cells.Add((o.Rows[i], o.Cols[i], ((o.Rows[i] - o.AnchorRow) + (o.Cols[i] - o.AnchorCol) + oi) % 2 == 0 ? Colors.P : Colors.C));
                }
            }

            int r0 = int.MaxValue, c0 = int.MaxValue, r1 = int.MinValue, c1 = int.MinValue;
            foreach (var x in cells)
            {
                r0 = Mathf.Min(r0, x.r);
                c0 = Mathf.Min(c0, x.c);
                r1 = Mathf.Max(r1, x.r);
                c1 = Mathf.Max(c1, x.c);
            }

            int h = r1 - r0 + 1, w = c1 - c0 + 1;
            var size = area.sizeDelta;
            float cell = Mathf.Min(size.x / Mathf.Max(3, w), size.y / Mathf.Max(3, h));
            foreach (var x in cells)
            {
                var dot = UiKit.CreateImage("Dot", area, Color.white, x.v == Colors.P ? UiKit.StoneBlack : UiKit.StoneWhite);
                float px = (x.c - c0 - (w - 1) / 2f) * cell, py = -(x.r - r0 - (h - 1) / 2f) * cell;
                UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(px, py), new Vector2(cell * 0.86f, cell * 0.86f));
                dots.Add(dot);
            }
        }

        /// <summary>area の中に、形 key（向き oi）の石を並べる。作った石は dots に入る。</summary>
        public static void Draw(RectTransform area, string key, int oi, Sprite stone, List<Image> dots)
        {
            if (key == null || !Shapes.Exists(key))
            {
                return;
            }

            var all = Shapes.Orients(key).All;
            var o = all[Mathf.Clamp(oi, 0, all.Count - 1)];
            var size = area.sizeDelta;
            float cell = Mathf.Min(size.x / Mathf.Max(3, o.W), size.y / Mathf.Max(3, o.H));
            for (int i = 0; i < o.Count; i++)
            {
                var dot = UiKit.CreateImage("Dot", area, Color.white, stone);
                float x = (o.Cols[i] - (o.W - 1) / 2f) * cell, y = -(o.Rows[i] - (o.H - 1) / 2f) * cell;
                UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(cell * 0.86f, cell * 0.86f));
                dots.Add(dot);
            }
        }
    }
}
