using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>石（手札の札）の定義。中身は GameData.Generated.cs（試作の data.js から自動で作る）</summary>
    public sealed class CardDef
    {
        public string Key;
        /// <summary>持ち主: shared（共有）・mason（石工）・acro（軽業師）・tact（策士）。普通の石は null</summary>
        public string Owner;
        public string Name;
        /// <summary>手札の短い説明</summary>
        public string Short;
        /// <summary>くわしい説明（特殊石の一覧の「効果」と同じ）</summary>
        public string Desc;
        /// <summary>置く形（Shapes のキー）</summary>
        public string Shape;
        /// <summary>レア度 0〜4（0: 普通の石・固定、1 普通、2 上等、3 逸品、4 伝説）</summary>
        public int Rar;
        /// <summary>出る章（0: 第1章から、1: 第2章から、2: 第3章から）</summary>
        public int Ch;
        /// <summary>キャラの初期固定の石</summary>
        public bool Fixed;
        /// <summary>置いたあとの効果の種類。なければ null</summary>
        public string Effect;
        /// <summary>置かない石の行動の種類（ayumi・kuzushi・kinshi・kumotsu）。なければ null</summary>
        public string Action;
        /// <summary>手に入れたときの効果の種類。なければ null</summary>
        public string Acquire;
        /// <summary>使うとこの局は除外</summary>
        public bool Exile;
        /// <summary>手札に普通の石があるときだけ使える（生贄石）</summary>
        public bool NeedNormal;
        /// <summary>置くときに向きを選ぶ（伸び石）</summary>
        public bool Dir;
        /// <summary>取られたときの罠の種類（wana・jirai・noroi・hofuku）。なければ null</summary>
        public string Trap;
    }

    /// <summary>CPU の1手（パターンの1つの欄）</summary>
    public sealed class CpuSlot
    {
        /// <summary>形（Shapes のキー。鏡写しは mimic）</summary>
        public string S;
        /// <summary>範囲の種類（自・相・隅・中・全・乱）</summary>
        public string R;
        /// <summary>範囲の大きさ（0: 盤の大きさで決める）</summary>
        public int H;
        public int W;
        /// <summary>普通の石でも範囲を予告する</summary>
        public bool Force;
        /// <summary>効果つきの石（kui・bomb・negaeri・shirokuro・matta・kinsoku・tane・bun）。なければ null</summary>
        public string Fx;
    }

    public sealed class CpuPhase2
    {
        /// <summary>第2形態になる条件（round4OrLosing・fill20）</summary>
        public string When;
        public string Sel;
        public IReadOnlyList<IReadOnlyList<CpuSlot>> Patterns;
    }

    public sealed class CpuDef
    {
        public string Key;
        public string Name;
        /// <summary>対局・強敵・ボス</summary>
        public string Kind;
        public double Komi;
        /// <summary>パターンの選び方（loop・random・order）</summary>
        public string Sel;
        /// <summary>sel が order のときの順番。なければ null</summary>
        public IReadOnlyList<int> Order;
        public IReadOnlyList<IReadOnlyList<CpuSlot>> Patterns;
        public string Hint;
        /// <summary>特性（kuiFirst・bomb・mimic・kekkai）。なければ null</summary>
        public string Trait;
        public string TraitDesc;
        /// <summary>止めた石を取りにくる</summary>
        public bool Hunt;
        public CpuPhase2 Phase2;
    }

    public sealed class ChapterDef
    {
        public string Name;
        public int Size;
        /// <summary>階ごとのマスの種類（battle・elite・rest）</summary>
        public IReadOnlyList<IReadOnlyList<string>> Floors;
        public IReadOnlyList<string> Normals;
        public IReadOnlyList<string> Elites;
        public IReadOnlyList<string> Bosses;
        /// <summary>ボスに勝ったときの報酬の石。なければ null</summary>
        public string BossReward;
    }

    public sealed class DiffDef
    {
        public string Name;
        public double TrapAvoid;
        public double Noise;
        public string Desc;
    }

    public sealed class SetDef
    {
        public string Name;
        public IReadOnlyList<string> Cards;
        public string Desc;
    }

    public sealed class CharacterDef
    {
        public string Key;
        public string Name;
        public string Theme;
        public bool Ready;
        public string FixedCard;
        public string Desc;
    }
}
