using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// 画面の色と文字。ブラウザ試作（shell.html の明るい配色）に合わせる。色はすべてここで決め、後でまとめて差し替える。
    /// 共通部品（go-common）の Palette はネオン風なので使わない。UiKit で作ったボタンは StyleButtons で塗り直す。
    /// </summary>
    internal static class Theme
    {
        public static readonly Color Background = Hex(0xE6E2DA);
        public static readonly Color Card = Hex(0xF7F5F0);
        public static readonly Color Ink = Hex(0x1D1B1F);
        public static readonly Color Sub = Hex(0x6B665E);
        public static readonly Color Line = Hex(0xCFC8BB);

        /// <summary>あなたの色（朱。大事なボタン、あなたに有利なこと）。</summary>
        public static readonly Color You = Hex(0xD2432B);

        /// <summary>CPU の色（藍。CPU の③、CPU に有利なこと）。</summary>
        public static readonly Color Cpu = Hex(0x2F4F8F);
        public static readonly Color CpuSoft = Hex(0xDFE6F4);

        public static readonly Color Wood = Hex(0xE2B96F);
        public static readonly Color WoodEdge = Hex(0xA67C3A);
        public static readonly Color Grid = Hex(0x5B3F14);

        /// <summary>置けない点の×: CPU が置けない（あなたの石の効果）、あなたが置けない（CPU の石の効果・結界）、呪い、立入禁止。</summary>
        public static readonly Color BanCpu = Hex(0x2F4F8F, 0.75f);
        public static readonly Color BanYou = Hex(0xD2432B, 0.8f);
        public static readonly Color Curse = Hex(0x7B3FA0, 0.85f);
        public static readonly Color NoEntry = Hex(0xC9A227, 0.95f);

        /// <summary>取れる石（赤い×）と、取られる自分の石（橙の×）。</summary>
        public static readonly Color CaptureMark = Hex(0xE0302A);
        public static readonly Color LostMark = Hex(0xF08A24);

        /// <summary>レア度の色（普通・上等・逸品・伝説）。</summary>
        public static readonly Color[] Rarity = { Hex(0xB9B2A6), Hex(0xB9B2A6), Hex(0x5B8DD6), Hex(0xC2559B), Hex(0xD9A62B) };

        public static readonly Color Dim = new Color(0.12f, 0.1f, 0.08f, 0.55f);

        public const float GhostAlpha = 0.55f;
        private const float OutlineWidth = 2f;

        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }

        public static void StyleButtons(Transform root)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                Normal(button);
            }
        }

        public static void Normal(Button button)
        {
            Paint(button, Card, Line, Ink);
        }

        public static void Primary(Button button)
        {
            Paint(button, You, You, Color.white);
        }

        // ---- 角の丸い板（2026-12-17。試作のボタン・窓の border-radius に合わせる）

        /// <summary>ボタンの角の丸み（試作の button の 10px）</summary>
        public const float ButtonRadius = 20f;
        /// <summary>窓・帯の角の丸み</summary>
        public const float PanelRadius = 28f;
        /// <summary>手札・飛ぶ札の角の丸み（試作の .card の 8px）</summary>
        public const float CardRadius = 16f;

        private const int RoundTexRadius = 24; // 丸い角の絵の、角の半径（px）
        private static Sprite _round;

        /// <summary>四隅が丸い、塗りつぶしの板の絵（Sliced で使う。角の大きさは pixelsPerUnitMultiplier で決める）</summary>
        private static Sprite RoundSprite
        {
            get
            {
                if (_round == null)
                {
                    const int r = RoundTexRadius, size = r * 2 + 2;
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            // 一番近い角の円の中心からの距離で、ふちを1px なめらかにする
                            float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                        }
                    }

                    tex.Apply();
                    _round = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
                }

                return _round;
            }
        }

        /// <summary>Image を、角の半径 radius の丸い板にする（色はそのまま）</summary>
        public static void Rounded(Image image, float radius)
        {
            image.sprite = RoundSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = RoundTexRadius / Mathf.Max(1f, radius);
        }

        public static void Paint(Button button, Color face, Color edge, Color text)
        {
            var image = button.GetComponent<Image>();
            image.color = face;
            if (image.sprite == null || image.sprite == _round)
            {
                Rounded(image, ButtonRadius); // 絵のないボタンは角を丸くする
            }

            var glow = button.GetComponent<Outline>();
            if (glow != null)
            {
                glow.effectColor = edge;
                glow.effectDistance = new Vector2(OutlineWidth, -OutlineWidth);
            }

            var colors = button.colors;
            colors.highlightedColor = new Color(0.95f, 0.95f, 0.95f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.5f);
            button.colors = colors;
            foreach (var label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                label.color = text;
            }
        }

        public static void Panel(Image image)
        {
            image.color = Card;
            Rounded(image, PanelRadius);
            var glow = image.GetComponent<Outline>();
            if (glow == null)
            {
                glow = image.gameObject.AddComponent<Outline>();
            }

            glow.effectColor = Line;
            glow.effectDistance = new Vector2(OutlineWidth, -OutlineWidth);
        }

        /// <summary>
        /// 日本語の文字: Resources の NotoSansJP-Regular.ttf から、実行中に文字を足していくフォント（ダイナミック）を作り、すべての文字に使う。
        /// 公開の前に、このゲームで使う文字だけを焼いたフォント（スタティック）に替える（Docs/progress.md）。
        /// </summary>
        public static TMP_FontAsset Font { get; private set; }

        public static void SetupFonts()
        {
            if (Font != null)
            {
                return;
            }

            var source = Resources.Load<UnityEngine.Font>("NotoSansJP-Regular");
            if (source == null)
            {
                Debug.LogWarning("go-rogue: Resources/NotoSansJP-Regular.ttf がないので、既定のフォントを使います");
                return;
            }

            Font = TMP_FontAsset.CreateFontAsset(source);
            if (Font != null)
            {
                Font.name = "NotoSansJP Dynamic";
            }
        }

        /// <summary>root の下の文字を、すべてこのゲームのフォントにする。</summary>
        public static void ApplyFont(Transform root)
        {
            if (Font == null)
            {
                return;
            }

            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                t.font = Font;
            }
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = UiKit.CreateText(name, parent, text, size, color, align);
            t.richText = true;
            if (Font != null)
            {
                t.font = Font;
            }

            return t;
        }
    }
}
