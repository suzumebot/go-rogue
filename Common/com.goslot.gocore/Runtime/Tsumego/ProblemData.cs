using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    // 詰碁問題のデータ。生成ツールが JSON に書き出し、ゲーム（Unity の JsonUtility）が読み込む。
    // JsonUtility で扱えるよう、public フィールドと [Serializable] だけで構成し、
    // 「点がない」は null ではなく x = -1, y = -1 で表す。

    [Serializable]
    public sealed class PointData
    {
        public int x = -1;
        public int y = -1;

        public PointData()
        {
        }

        public PointData(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public bool IsNone
        {
            get { return x < 0 || y < 0; }
        }

        public static PointData None()
        {
            return new PointData();
        }

        public static PointData FromIndex(int index, int size)
        {
            return index < 0 ? None() : new PointData(index % size, index / size);
        }

        public int ToIndex(int size)
        {
            return IsNone ? -1 : y * size + x;
        }
    }

    public static class ProblemTypes
    {
        /// <summary>白石を取れ！</summary>
        public const string Capture = "Capture";

        /// <summary>二眼を作れ！</summary>
        public const string MakeTwoEyes = "MakeTwoEyes";

        /// <summary>セキを作れ！（最初のバージョンでは未使用）</summary>
        public const string MakeSeki = "MakeSeki";
    }

    public static class ProblemLevels
    {
        /// <summary>解くのに関係ない石がない、極初心者向けの問題。</summary>
        public const string Simple = "Simple";

        /// <summary>関係ない石（紛らわしい石）がある問題。</summary>
        public const string Normal = "Normal";

        /// <summary>正解後の白の抵抗が1つに決まる、手応えのある問題。</summary>
        public const string Hard = "Hard";

        /// <summary>たくさん取れるボーナス詰碁（獲得目数が多い）。</summary>
        public const string Bonus = "Bonus";

        /// <summary>大石ラッシュ（バトルチャレンジ勝利後のボーナスゲーム）用の、9路で6〜10目取れる問題。</summary>
        public const string Rush = "Rush";
    }

    [Serializable]
    public sealed class ProblemStats
    {
        /// <summary>黒の1手目として打てる点の数。</summary>
        public int legalFirstMoves;

        /// <summary>正解以外で、1目以上取れる1手目の数（部分成功になる手）。</summary>
        public int partialFirstMoves;

        /// <summary>正解の1手目に対して、白が同じ結果にできる応手の数。</summary>
        public int replyOptions;

        public int blackStones;
        public int whiteStones;
    }

    [Serializable]
    public sealed class ProblemData
    {
        public string id = "";

        /// <summary>ProblemTypes の値。</summary>
        public string type = ProblemTypes.Capture;

        /// <summary>ProblemLevels の値。</summary>
        public string level = ProblemLevels.Normal;

        public int size;

        /// <summary>初期配置。上の行から順に、黒 X、白 O、空点 .。黒先。</summary>
        public string[] board = new string[0];

        /// <summary>正解の黒1手目。</summary>
        public PointData first = PointData.None();

        /// <summary>正解手順での白2手目。</summary>
        public PointData reply = PointData.None();

        /// <summary>正解の黒3手目（複数あり得る）。</summary>
        public List<PointData> thirds = new List<PointData>();

        /// <summary>黒が1手目を間違えた時の白の手（基本の最善手）。</summary>
        public PointData wrongReply = PointData.None();

        /// <summary>黒が1手目に wrongReply の点へ打った時の白の手（予備の手）。不要なら None。</summary>
        public PointData wrongReplyAlt = PointData.None();

        /// <summary>絞り込みナビでマークするブラフの点。</summary>
        public PointData decoy = PointData.None();

        /// <summary>成功時の獲得目数（白石を取れ！では取れる最大数）。</summary>
        public int reward;

        public ProblemStats stats = new ProblemStats();
    }

    [Serializable]
    public sealed class ProblemSet
    {
        public int version = 1;
        public int size;
        public string generator = "";
        public List<ProblemData> problems = new List<ProblemData>();
    }
}
