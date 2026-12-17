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

        // ---------------------------------------------------------------- CPU の紋

        /// <summary>
        /// CPU ごとの紋（2026-12-17）。藍の輪の中に、名前や特性にちなんだ石の並びを描く。
        /// 石の位置は、紋の大きさを1とした座標（真ん中が 0、右と上がプラス）。「w」は白の石、「b」は黒の石。
        /// </summary>
        public static RectTransform Cpu(Transform parent, string key, Vector2 anchor, Vector2 pos, float size)
        {
            var area = Area(parent, "CpuCrest", anchor, pos, size);
            float s = size;
            Img(area, Theme.CpuSoft, UiKit.Circle, Vector2.zero, s);
            Img(area, Theme.Cpu, UiKit.Ring, Vector2.zero, s);
            float d = 0.26f * s; // ふつうの石の大きさ
            void W(float x, float y, float k = 1f) => Stone(area, false, new Vector2(x * s, y * s), d * k);
            void B(float x, float y, float k = 1f) => Stone(area, true, new Vector2(x * s, y * s), d * k);
            void Bar(float x, float y, float w, float h, Color c, float rot = 0f)
            {
                var img = UiKit.CreateImage("Bar", area, c);
                UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x * s, y * s), new Vector2(w * s, h * s));
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
            }

            const float g = 0.22f; // 石の間の幅
            switch (key)
            {
                case "mirai": // 見習い：白の石が1つ
                    W(0f, 0f, 1.5f);
                    break;
                case "haneko": // 跳ね子：跳ねていく石と跡
                    Img(area, new Color(1f, 1f, 1f, 0.5f), UiKit.Circle, new Vector2(-0.22f * s, -0.2f * s), 0.08f * s);
                    W(-0.1f, -0.06f, 0.7f);
                    W(0.12f, 0.14f);
                    break;
                case "kimagure": // 気まぐれ：ばらばらの3つと光の粒
                    W(-0.18f, 0.1f, 0.8f);
                    W(0.16f, 0.16f, 0.8f);
                    W(0.02f, -0.18f, 0.8f);
                    Img(area, Theme.You, UiKit.Spark, new Vector2(0.2f * s, -0.14f * s), 0.18f * s);
                    break;
                case "futago": // 双子：同じ白の石が2つ
                    W(-g / 2f - 0.02f, 0f, 1.1f);
                    W(g / 2f + 0.02f, 0f, 1.1f);
                    break;
                case "keima_shihan": // 桂馬師範：桂馬の形
                    W(-0.1f, -0.2f);
                    W(0.1f, 0.2f);
                    Bar(0f, 0f, 0.02f, 0.3f, Theme.Cpu, 26f);
                    break;
                case "kuiuchi": // 杭打ち：石を貫く杭
                    W(0f, -0.02f, 1.3f);
                    Bar(0f, 0.06f, 0.06f, 0.52f, Theme.Cpu);
                    break;
                case "banjin": // 石積みの番人：3・2・1 に積む
                    W(-g, -g * 0.85f); W(0f, -g * 0.85f); W(g, -g * 0.85f);
                    W(-g / 2f, 0f); W(g / 2f, 0f);
                    W(0f, g * 0.85f);
                    break;
                case "kabe": // 壁職人：横に並べた壁
                    W(-g, 0f); W(0f, 0f); W(g, 0f);
                    Bar(0f, -0.15f, 0.6f, 0.03f, Theme.Cpu);
                    break;
                case "shippu": // 疾風：走る石と風の線
                    W(0.12f, 0f, 1.2f);
                    Bar(-0.2f, 0.08f, 0.2f, 0.025f, Theme.Cpu);
                    Bar(-0.24f, 0f, 0.24f, 0.025f, Theme.Cpu);
                    Bar(-0.2f, -0.08f, 0.2f, 0.025f, Theme.Cpu);
                    break;
                case "katachi": // 形使い：L の形
                    W(-g / 2f, g); W(-g / 2f, 0f); W(-g / 2f, -g); W(g / 2f, -g);
                    break;
                case "dangoya": // 団子屋：串に刺した3つ
                    Bar(0f, 0f, 0.03f, 0.7f, Theme.Wood, 35f);
                    W(-0.12f, -0.17f); W(0f, 0f); W(0.12f, 0.17f);
                    break;
                case "bakudan": // 爆弾魔：火花のついた黒の石
                    B(-0.04f, -0.06f, 1.4f);
                    Img(area, new Color(1f, 0.54f, 0.24f), UiKit.Spark, new Vector2(0.16f * s, 0.2f * s), 0.3f * s);
                    break;
                case "monomane": // 物真似師：同じ形の黒と白
                    B(-0.12f, 0f, 1.2f);
                    W(0.12f, 0f, 1.2f);
                    break;
                case "karakuri": // からくり師：歯車のような輪と石
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Img(area, Theme.Cpu, UiKit.Circle, new Vector2(Mathf.Cos(a) * 0.24f * s, Mathf.Sin(a) * 0.24f * s), 0.09f * s);
                    }

                    Img(area, Theme.Cpu, UiKit.Ring, Vector2.zero, 0.5f * s);
                    W(0f, 0f, 1f);
                    break;
                case "juji_so": // 十字の僧：十字に5つ
                    W(0f, 0f); W(-g, 0f); W(g, 0f); W(0f, g); W(0f, -g);
                    break;
                case "shirodaiku": // 城大工：城の形（下に3つ、両端に塔）
                    W(-g, -g * 0.7f); W(0f, -g * 0.7f); W(g, -g * 0.7f);
                    W(-g, g * 0.3f); W(g, g * 0.3f);
                    break;
                case "kagami": // 鏡の棋士：鏡をはさんだ2つ
                    W(-0.15f, 0f);
                    W(0.15f, 0f);
                    Bar(0f, 0f, 0.025f, 0.5f, Theme.Cpu);
                    break;
                case "odango": // 大団子：大きな2×2
                    W(-0.12f, 0.12f, 1.05f); W(0.12f, 0.12f, 1.05f); W(-0.12f, -0.12f, 1.05f); W(0.12f, -0.12f, 1.05f);
                    break;
                case "shikaku": // 刺客：石と斜めの刃の線
                    W(0f, 0f, 1.3f);
                    Bar(0f, 0f, 0.6f, 0.035f, Theme.You, 45f);
                    break;
                case "ishigaki_nushi": // 石垣の主：互い違いの石垣
                    W(-g, g / 2f); W(0f, g / 2f); W(g, g / 2f);
                    W(-g / 2f, -g / 2f); W(g / 2f, -g / 2f);
                    break;
                case "kitsune": // 寝返りの狐：黒から白へ返る
                    B(-0.1f, 0.04f, 1.2f);
                    W(0.1f, -0.04f, 1.2f);
                    Img(area, Theme.You, UiKit.Ring, Vector2.zero, 0.72f * s);
                    break;
                case "kekkaishi": // 結界師：四隅の点と結界の枠の中の石
                    var frame = UiKit.CreateImage("Frame", area, Theme.Cpu, UiKit.RoundFrame);
                    frame.type = Image.Type.Sliced;
                    frame.pixelsPerUnitMultiplier = 128f / (0.2f * s);
                    UiKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.56f * s, 0.56f * s));
                    W(0f, 0f, 1.1f);
                    break;
                case "ban_nushi": // 盤の主：小さな碁盤に白の石
                    var board = Img(area, Color.white, UiKit.BoardWood, Vector2.zero, 0.58f * s);
                    Theme.Rounded(board, 0.06f * s);
                    for (int i = -1; i <= 1; i++)
                    {
                        Line(area, new Vector2(0f, i * 0.16f * s), new Vector2(0.58f * s, Mathf.Max(1f, 0.025f * s)));
                        Line(area, new Vector2(i * 0.16f * s, 0f), new Vector2(Mathf.Max(1f, 0.025f * s), 0.58f * s));
                    }

                    W(0.08f, 0.08f, 0.9f);
                    break;
                case "borei": // 碁の亡霊：淡く光る、半ば透けた石
                    Img(area, new Color(0.6f, 0.75f, 1f, 0.8f), UiKit.SoftGlow, Vector2.zero, 0.8f * s);
                    var ghost = UiKit.CreateImage("Ghost", area, new Color(1f, 1f, 1f, 0.55f), UiKit.StoneWhite);
                    UiKit.Place(ghost.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (d * 1.4f / UiKit.StoneFill));
                    break;
                default:
                    W(0f, 0f, 1.3f);
                    break;
            }

            return area;
        }

        // ---------------------------------------------------------------- タイトルの飾り

        /// <summary>タイトルの題字の上に置く、石の並び（黒と白を交互に5つ。真ん中は大きく、両端は小さく）</summary>
        public static RectTransform TitleStones(Transform parent, Vector2 anchor, Vector2 pos, float width)
        {
            var area = Area(parent, "TitleStones", anchor, pos, width);
            area.sizeDelta = new Vector2(width, width * 0.2f);
            float[] ks = { 0.55f, 0.75f, 1f, 0.75f, 0.55f };
            float d = width * 0.13f;
            for (int i = 0; i < 5; i++)
            {
                Stone(area, i % 2 == 0, new Vector2((i - 2) * width * 0.18f, 0f), d * ks[i]);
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
