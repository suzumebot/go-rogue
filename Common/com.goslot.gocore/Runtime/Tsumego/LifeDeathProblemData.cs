using System;
using System.Collections.Generic;

namespace GoSlot.GoCore.Tsumego
{
    // 生死判断の問題データ。JsonUtility で扱えるよう、public フィールドと [Serializable] だけで構成する。

    /// <summary>4択の答え。</summary>
    public static class LifeDeathAnswers
    {
        /// <summary>先に打ったほうが勝つ（黒先活き・白先死に）。</summary>
        public const string FirstWins = "FirstWins";

        /// <summary>どちらから打っても黒が勝つ（活き）。</summary>
        public const string BlackWins = "BlackWins";

        /// <summary>どちらから打っても白が勝つ（死に）。</summary>
        public const string WhiteWins = "WhiteWins";

        /// <summary>先に打ったほうが負ける（セキ）。</summary>
        public const string Seki = "Seki";
    }

    /// <summary>手順の結末（守る側＝defender の石について）。</summary>
    public static class LifeDeathResults
    {
        public const string Alive = "Alive";
        public const string Dead = "Dead";
        public const string Seki = "Seki";

        public static string From(LifeStatus status)
        {
            switch (status)
            {
                case LifeStatus.Alive: return Alive;
                case LifeStatus.Dead: return Dead;
                default: return Seki;
            }
        }
    }

    /// <summary>二眼の1つ（その眼の中の空点。ふつうは1点、2〜3点の眼もある）。</summary>
    [Serializable]
    public sealed class LifeDeathEye
    {
        public List<PointData> points = new List<PointData>();
    }

    /// <summary>片方が先に打った時の手順。</summary>
    [Serializable]
    public sealed class LifeDeathLine
    {
        /// <summary>先に打つ側（"Black" / "White"）。</summary>
        public string first = "Black";

        /// <summary>手順。先に打つ側から交互。</summary>
        public List<PointData> moves = new List<PointData>();

        /// <summary>
        /// 手抜きの手の番号（moves の添字）。負ける側に打つ意味のある手がない時は、詰碁の外（領域にも外壁にも接しない点）に打つ。
        /// 結論には関係しない手なので、ゲームでは「手抜き」などと見せる。
        /// </summary>
        public List<int> tenuki = new List<int>();

        /// <summary>手順の結末（LifeDeathResults）。</summary>
        public string result = LifeDeathResults.Seki;

        /// <summary>結末が活きの時、最後の局面の眼（ふつうは2つ）。印を出すのに使う。活きでなければ空。</summary>
        public List<LifeDeathEye> eyes = new List<LifeDeathEye>();

        /// <summary>
        /// 1手目ごとの手順（blackFirstTries・whiteFirstTries）の時: この1手目が最善か（先に打つ側にとって、いちばんよい結末になる手か）。
        /// セキの問題では、パスが最善なので、打つ手はどれも最善でない。
        /// </summary>
        public bool best;
    }

    /// <summary>盤のうち、画面に見せる部分（左上の点と幅・高さ）。</summary>
    [Serializable]
    public sealed class LifeDeathWindow
    {
        public int x;
        public int y;
        public int width;
        public int height;
    }

    [Serializable]
    public sealed class LifeDeathStats
    {
        /// <summary>領域の点の数（打てる点と、取られうる石）。</summary>
        public int regionSize;

        /// <summary>最初の局面の空点のうち、領域の中の数。</summary>
        public int emptyPoints;

        public int blackStones;
        public int whiteStones;

        /// <summary>読んだ局面の数（4通りの読みの合計）。</summary>
        public long nodes;

        /// <summary>黒が先に打つ時、最善の結末になる1手目の数（多いほど易しい）。</summary>
        public int blackFirstGoodMoves;

        /// <summary>白が先に打つ時、最善の結末になる1手目の数。</summary>
        public int whiteFirstGoodMoves;

        /// <summary>黒先の手順で、黒の1手目のあと、白が最善の結末を保てる2手目の数（手順が1手なら 0）。</summary>
        public int blackFirstGoodReplies;

        /// <summary>白先の手順で、白の1手目のあと、黒が最善の結末を保てる2手目の数（手順が1手なら 0）。</summary>
        public int whiteFirstGoodReplies;
    }

    [Serializable]
    public sealed class LifeDeathProblem
    {
        public string id = "";

        public int size;

        /// <summary>盤面（行ごと。黒 X、白 O、空点 .）。</summary>
        public List<string> board = new List<string>();

        /// <summary>領域の点（打てる点と、取られうる石）。ゲームで使うことはないが、確認用に残す。</summary>
        public List<PointData> region = new List<PointData>();

        public LifeDeathWindow window = new LifeDeathWindow();

        /// <summary>守る側（活きようとする側。"Black" / "White"）。もう一方は外壁の側で、外壁は取られない。</summary>
        public string defender = "Black";

        /// <summary>問題の特徴（"basic" 純粋な眼の形、"corner" 隅、"inner" 眼の中に石、"defect" 囲みの欠け など）。</summary>
        public List<string> tags = new List<string>();

        /// <summary>4択の答え（LifeDeathAnswers）。</summary>
        public string answer = LifeDeathAnswers.FirstWins;

        public LifeDeathLine blackFirst = new LifeDeathLine();
        public LifeDeathLine whiteFirst = new LifeDeathLine();

        /// <summary>
        /// 黒が先に打つ時の、打てる1手目すべての手順（「自分で打ってみる」用。0.6.0）。
        /// 1手目は決まっていて、2手目からは blackFirst と同じ決まり（相手は最善、勝つ側は早く、負ける側は長く粘り、取り切り・二眼まで）。
        /// ここにない空点は、着手禁止で打てない点。
        /// </summary>
        public List<LifeDeathLine> blackFirstTries = new List<LifeDeathLine>();

        /// <summary>白が先に打つ時の、打てる1手目すべての手順。</summary>
        public List<LifeDeathLine> whiteFirstTries = new List<LifeDeathLine>();

        public LifeDeathStats stats = new LifeDeathStats();
    }

    [Serializable]
    public sealed class LifeDeathProblemSet
    {
        public int size;
        public string generator = "";
        public List<LifeDeathProblem> problems = new List<LifeDeathProblem>();
    }

    /// <summary>1つのステージ。プレイのたびに problems（候補）から何問かを選んで出す。</summary>
    [Serializable]
    public sealed class LifeDeathStage
    {
        /// <summary>ステージの番号（1から）。</summary>
        public int number;

        public string title = "";

        /// <summary>選択肢の数。3 はセキのボタンを出さない（セキの問題も入っていない）。4 はセキを含む4択。</summary>
        public int choices = 4;

        /// <summary>このステージの最初に、セキの説明を出すか。</summary>
        public bool introduceSeki;

        /// <summary>セキの説明に使う問題（introduceSeki の時だけ）。</summary>
        public LifeDeathProblem sekiExample;

        /// <summary>出題の候補。</summary>
        public List<LifeDeathProblem> problems = new List<LifeDeathProblem>();
    }

    [Serializable]
    public sealed class LifeDeathStageSet
    {
        public string generator = "";
        public List<LifeDeathStage> stages = new List<LifeDeathStage>();
    }
}
