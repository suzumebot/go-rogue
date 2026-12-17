using GoCommon.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// コードで描く小さな印（2026-12-17。試作にはない新しい絵）。碁石・盤の木目・光の粒など、共通部品の絵を組み合わせて描く。
    /// - マップのマス：対局・強敵・修行場・ボス
    /// - キャラクターの紋：石工・軽業師・策士
    /// どれも size×size の正方形の中に描く。色や大きさは、ここだけ直せば全部に効く。
    /// </summary>
    internal static class Icons
    {
        /// <summary>マップのマスの印を、parent の中の pos（anchor 基準）に描く</summary>
        public static RectTransform Node(Transform parent, string node, Vector2 anchor, Vector2 pos, float size)
        {
            var area = Area(parent, "NodeIcon", anchor, pos, size);
            float s = size;
            switch (node)
            {
                case "battle":
                    // 対局：黒と白の石が向き合う
                    Stone(area, true, new Vector2(-0.18f * s, -0.08f * s), 0.56f * s);
                    Stone(area, false, new Vector2(0.18f * s, 0.08f * s), 0.56f * s);
                    break;
                case "elite":
                    // 強敵：白の石が2つ並び、上に藍の光の粒
                    Stone(area, false, new Vector2(-0.18f * s, -0.12f * s), 0.5f * s);
                    Stone(area, false, new Vector2(0.18f * s, -0.12f * s), 0.5f * s);
                    Img(area, Theme.Cpu, UiKit.Spark, new Vector2(0f, 0.26f * s), 0.5f * s);
                    break;
                case "rest":
                    // 修行場：小さな碁盤（木目と線）に黒の石が1つ
                    var board = Img(area, Color.white, UiKit.BoardWood, Vector2.zero, 0.84f * s);
                    for (int i = -1; i <= 1; i++)
                    {
                        Line(area, new Vector2(0f, i * 0.24f * s), new Vector2(0.84f * s, Mathf.Max(1f, 0.04f * s)));
                        Line(area, new Vector2(i * 0.24f * s, 0f), new Vector2(Mathf.Max(1f, 0.04f * s), 0.84f * s));
                    }

                    Theme.Rounded(board, 0.1f * s);
                    Stone(area, true, new Vector2(0.12f * s, -0.12f * s), 0.36f * s);
                    break;
                case "boss":
                    // ボス：金色の後光を背にした、大きな白の石
                    Img(area, new Color(1f, 0.82f, 0.35f, 0.9f), UiKit.SoftGlow, Vector2.zero, 1.15f * s);
                    Stone(area, false, Vector2.zero, 0.66f * s);
                    Img(area, Theme.Cpu, UiKit.Ring, Vector2.zero, 0.74f * s);
                    break;
            }

            return area;
        }

        /// <summary>キャラクターの紋を、parent の中の pos（anchor 基準）に描く</summary>
        public static RectTransform Crest(Transform parent, string chara, Vector2 anchor, Vector2 pos, float size)
        {
            var area = Area(parent, "Crest", anchor, pos, size);
            float s = size;
            switch (chara)
            {
                case "mason":
                    // 石工：黒の石を2×2に積んだ塊（塊・成長）
                    for (int r = 0; r < 2; r++)
                    {
                        for (int c = 0; c < 2; c++)
                        {
                            Stone(area, true, new Vector2((c - 0.5f) * 0.42f * s, (0.5f - r) * 0.42f * s), 0.44f * s);
                        }
                    }

                    break;
                case "acro":
                    // 軽業師：右上へ跳ぶ黒の石と、その跡の小さな点（離れた石）
                    Img(area, new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.25f), UiKit.Circle, new Vector2(-0.34f * s, -0.34f * s), 0.14f * s);
                    Img(area, new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.45f), UiKit.Circle, new Vector2(-0.18f * s, -0.16f * s), 0.18f * s);
                    Stone(area, true, new Vector2(0.14f * s, 0.14f * s), 0.56f * s);
                    break;
                case "tact":
                    // 策士：朱の範囲の枠の中に、黒の石が1つ（予告・縛る）
                    var frame = UiKit.CreateImage("Frame", area, Theme.You, UiKit.RoundFrame);
                    frame.type = Image.Type.Sliced;
                    frame.pixelsPerUnitMultiplier = 128f / (0.4f * s); // 角の丸い四角（③の範囲の枠と同じ形）
                    UiKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.9f * s, 0.9f * s));
                    Stone(area, true, Vector2.zero, 0.5f * s);
                    break;
            }

            return area;
        }

        private static RectTransform Area(Transform parent, string name, Vector2 anchor, Vector2 pos, float size)
        {
            var area = UiKit.CreateRect(name, parent);
            UiKit.Place(area, anchor, pos, new Vector2(size, size));
            return area;
        }

        private static void Stone(RectTransform area, bool black, Vector2 pos, float d)
        {
            // 石の絵は影の分だけ大きいので、石そのものが d になるように広げる
            float k = d / Mathf.Max(0.01f, UiKit.StoneFill);
            Img(area, Color.white, black ? UiKit.StoneBlack : UiKit.StoneWhite, pos, k);
        }

        private static Image Img(RectTransform area, Color color, Sprite sprite, Vector2 pos, float size)
        {
            var img = UiKit.CreateImage("Part", area, color, sprite);
            UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            return img;
        }

        private static void Line(RectTransform area, Vector2 pos, Vector2 size)
        {
            var img = UiKit.CreateImage("Line", area, Theme.Grid);
            UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
        }
    }
}
