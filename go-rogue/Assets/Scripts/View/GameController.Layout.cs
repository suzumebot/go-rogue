using GoCommon.Fx;
using UnityEngine;

namespace GoRogue.Game
{
    /// <summary>
    /// 画面の配置の切り替え（go-climb と同じ）: 縦長の画面（スマホ）は 1080×1920、横長の画面（PC）は 1920×1080 で組む。
    /// 部品は区画ごとの入れ物に縦長の座標で置いてあり、横長の時は入れ物ごと動かして縮め、盤を左に大きく、ほかを右の列に積む。
    /// </summary>
    public sealed partial class GameController
    {
        private const float WideWidth = 1920f;
        private const float WideHeight = 1080f;
        private const float WideMargin = 24f;

        private static bool IsLandscape()
        {
            return Screen.width > Screen.height;
        }

        private RectTransform Box(string name)
        {
            var box = UiKit.CreateRect(name, _screen);
            UiKit.Place(box, Center, Vector2.zero, new Vector2(RefWidth, RefHeight));
            return box;
        }

        private void Arrange(bool landscape)
        {
            _landscape = landscape;
            var size = landscape ? new Vector2(WideWidth, WideHeight) : new Vector2(RefWidth, RefHeight);
            _scaler.referenceResolution = size;
            _screen.sizeDelta = size;
            _overlayRoot.sizeDelta = size;

            var boxes = new[] { _headerBox, _barBox, _scoreBox, _boardBox, _handBox, _buttonsBox, _messageBox };
            if (!landscape)
            {
                foreach (var box in boxes)
                {
                    box.localScale = Vector3.one;
                    box.anchoredPosition = Vector2.zero;
                }

                return;
            }

            float halfW = WideWidth / 2f, halfH = WideHeight / 2f;

            // 見出し: 上の端から端まで（中身は縦長の幅のまま、右に寄せる）
            Put(_headerBox, 1f, new Vector2(halfW - RefWidth / 2f - WideMargin, halfH - HeaderHeight / 2f), BandCenter(HeaderTop, HeaderHeight));

            // 盤: 左に、見出しの下いっぱいの大きさで
            float top = halfH - HeaderHeight;
            float boardSide = top - (-halfH + WideMargin);
            float boardScale = boardSide / BoardSide;
            float boardX = -halfW + WideMargin + boardSide / 2f;
            Put(_boardBox, boardScale, new Vector2(boardX, top - boardSide / 2f), BandCenter(BoardTop, BoardSide));

            // 右の列: 帯・得点・手札・ボタン・メッセージを縦に積む
            float left = boardX + boardSide / 2f + WideMargin;
            float right = halfW - WideMargin;
            float scale = (right - left) / RefWidth;
            float x = (left + right) / 2f;
            var col = new[] { _barBox, _scoreBox, _handBox, _buttonsBox, _messageBox };
            float[] tops = { BarTop, ScoreTop, HandTop, ButtonsTop, MessageTop };
            float[] heights = { BarHeight, ScoreHeight, HandHeight, ButtonsHeight, MessageHeight };
            float total = 0f;
            foreach (float h in heights)
            {
                total += h * scale;
            }

            float available = top - (-halfH + WideMargin);
            if (total > available)
            {
                scale *= available / total;
                total = available;
            }

            float gap = Mathf.Min(24f, (available - total) / (col.Length - 1));
            float y = top - (available - total - gap * (col.Length - 1)) / 2f;
            for (int i = 0; i < col.Length; i++)
            {
                float h = heights[i] * scale;
                Put(col[i], scale, new Vector2(x, y - h / 2f), BandCenter(tops[i], heights[i]));
                y -= h + gap;
            }
        }

        private static void Put(RectTransform box, float scale, Vector2 target, float bandCenter)
        {
            box.localScale = new Vector3(scale, scale, 1f);
            box.anchoredPosition = new Vector2(target.x, target.y - scale * bandCenter);
        }
    }
}
