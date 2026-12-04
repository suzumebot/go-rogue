using UnityEngine;

namespace GoCommon.Fx
{
    /// <summary>画面の色（ネオン・パチスロ筐体風）。</summary>
    public static class Palette
    {
        public static readonly Color Background = new Color(0.04f, 0.04f, 0.12f);
        public static readonly Color Panel = new Color(0.08f, 0.07f, 0.20f, 0.95f);
        public static readonly Color Overlay = new Color(0.02f, 0.02f, 0.07f, 0.92f);

        public static readonly Color NeonCyan = new Color(0.25f, 0.95f, 1.00f);
        public static readonly Color NeonMagenta = new Color(1.00f, 0.25f, 0.80f);
        public static readonly Color NeonYellow = new Color(1.00f, 0.92f, 0.30f);
        public static readonly Color NeonGreen = new Color(0.35f, 1.00f, 0.50f);
        public static readonly Color NeonRed = new Color(1.00f, 0.30f, 0.35f);
        public static readonly Color TextDim = new Color(0.70f, 0.70f, 0.85f);

        public static readonly Color BoardWood = new Color(0.86f, 0.68f, 0.40f);
        public static readonly Color GridLine = new Color(0.18f, 0.12f, 0.06f);
        public static readonly Color BlackStone = new Color(0.07f, 0.07f, 0.09f);
        public static readonly Color WhiteStone = new Color(0.96f, 0.96f, 0.94f);
        public static readonly Color GhostBlack = new Color(0.07f, 0.07f, 0.09f, 0.45f);
        public static readonly Color LastMoveMark = new Color(1.00f, 0.25f, 0.30f);

        public static readonly Color LampOff = new Color(0.18f, 0.15f, 0.30f);
        public static readonly Color LampBlue = new Color(0.30f, 0.55f, 1.00f);
        // ステージを表すランプ（ふだん点いている色）
        public static readonly Color LampStage = new Color(1.00f, 0.80f, 0.35f);

        public static readonly Color ReelFrame = new Color(0.12f, 0.10f, 0.28f);
        public static readonly Color ButtonFace = new Color(0.14f, 0.10f, 0.32f);
        public static readonly Color ButtonDisabled = new Color(0.12f, 0.12f, 0.16f);
    }
}
