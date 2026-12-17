using System.Collections.Generic;
using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// コードで描く飾り（試作の CSS と同じ見た目）：HP の目盛り、山・捨・除の札の印、報酬の札のレア度の枠、
    /// マップの強敵・ボスの色、飛ぶ札の裏の縞。試作の px は約2倍にしている。
    /// </summary>
    public sealed partial class GameController
    {
        private RectTransform _hpPips;
        private readonly List<Image> _hpPipImages = new List<Image>();
        private int _hpShown = -1, _hpMaxShown = -1;
        private static Sprite _stripe;

        /// <summary>見出しの HP：「HP」の文字と、HP の数だけの縦長の目盛り（あるのは朱、減った分は線の色。試作の hpBar）</summary>
        private void SetHp(int hp, int max)
        {
            if (_hpPips == null)
            {
                _hpPips = UiKit.CreateRect("HpPips", _hp.transform.parent);
            }

            if (max <= 0)
            {
                _hp.text = "";
                _hpPips.gameObject.SetActive(false);
                _hpShown = _hpMaxShown = -1;
                return;
            }

            _hpPips.gameObject.SetActive(true);
            if (hp == _hpShown && max == _hpMaxShown)
            {
                return;
            }

            _hpShown = hp;
            _hpMaxShown = max;
            // 目盛りは _hp の欄の右端にそろえて並べ、「HP」の文字はその左に置く
            var area = _hp.rectTransform;
            float right = area.anchoredPosition.x + area.sizeDelta.x / 2f;
            float cy = area.anchoredPosition.y;
            const float maxWidth = 230f;
            float gap = 5f, pipW = Mathf.Min(16f, (maxWidth - gap * (max - 1)) / max), pipH = 30f;
            float total = pipW * max + gap * (max - 1);
            UiKit.Place(_hpPips, area.anchorMin, new Vector2(right - total / 2f, cy), new Vector2(total, pipH));
            while (_hpPipImages.Count < max)
            {
                _hpPipImages.Add(UiKit.CreateImage("Pip", _hpPips, Theme.Line));
            }

            for (int i = 0; i < _hpPipImages.Count; i++)
            {
                var pip = _hpPipImages[i];
                pip.gameObject.SetActive(i < max);
                if (i >= max)
                {
                    continue;
                }

                UiKit.Place(pip.rectTransform, new Vector2(0f, 0.5f), new Vector2(pipW / 2f + i * (pipW + gap), 0f), new Vector2(pipW, pipH));
                pip.color = i < hp ? Theme.You : Theme.Line;
            }

            _hp.text = "HP";
            _hp.alignment = TextAlignmentOptions.Right;
            // 「HP」の文字は目盛りの左（欄の幅はそのまま、右の余白で目盛りの分をあける）
            _hp.margin = new Vector4(0f, 0f, total + 10f, 0f);
        }

        /// <summary>山・捨・除のボタンの左に、札を重ねた小さな印を描く（試作の .pile i。除外は灰色）</summary>
        private static void AddPileIcon(Button b, bool exile)
        {
            var color = exile ? Theme.Sub : Theme.You;
            var icon = UiKit.CreateRect("Icon", b.transform);
            UiKit.Place(icon, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(24f, 32f));
            var back = UiKit.CreateImage("Back", icon, new Color(color.r, color.g, color.b, 0.55f));
            UiKit.Place(back.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(4f, 4f), new Vector2(24f, 32f));
            var front = UiKit.CreateImage("Front", icon, color);
            UiKit.Stretch(front.rectTransform);
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.rectTransform.offsetMin = new Vector2(44f, label.rectTransform.offsetMin.y); // 文字は印の右から
            }
        }

        /// <summary>報酬などの札の枠をレア度で変える（試作の .rcard.r2〜r4：上等は藍、逸品は朱、伝説は金の太い枠と淡い光）</summary>
        private static void RarityFrame(Button b, int rar)
        {
            var outline = b.GetComponent<Outline>();
            if (outline == null || rar < 2)
            {
                return;
            }

            if (rar == 2)
            {
                outline.effectColor = Theme.Cpu;
                outline.effectDistance = new Vector2(4f, -4f);
            }
            else if (rar == 3)
            {
                outline.effectColor = Theme.You;
                outline.effectDistance = new Vector2(4f, -4f);
            }
            else
            {
                var gold = Theme.Hex(0xB8860B);
                outline.effectColor = gold;
                outline.effectDistance = new Vector2(6f, -6f);
                var glow = UiKit.CreateImage("Glow", b.transform, new Color(gold.r, gold.g, gold.b, 0.25f));
                glow.transform.SetAsFirstSibling();
                UiKit.Stretch(glow.rectTransform);
                glow.rectTransform.offsetMin = new Vector2(-12f, -12f);
                glow.rectTransform.offsetMax = new Vector2(12f, 12f);
            }
        }

        /// <summary>札の裏の斜めの縞（試作の .cback：朱と、少し白を混ぜた朱の6px ずつの縞）。Image.type を Tiled にして使う</summary>
        private static Sprite StripeSprite
        {
            get
            {
                if (_stripe == null)
                {
                    const int size = 24; // 縞1組（12＋12）が斜めにちょうど繰り返す大きさ
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                    var a = Theme.You;
                    var c = Color.Lerp(Theme.You, Color.white, 0.3f);
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            tex.SetPixel(x, y, (x + y) % size < size / 2 ? a : c);
                        }
                    }

                    tex.Apply();
                    _stripe = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }

                return _stripe;
            }
        }
    }
}
