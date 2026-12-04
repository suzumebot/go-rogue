namespace GoSlot.GoCore
{
    public enum IllegalMoveReason : byte
    {
        None = 0,
        OutOfBoard,
        Occupied,
        Suicide,
        Ko,
    }

    /// <summary>着手の結果。</summary>
    public readonly struct MoveResult
    {
        public readonly bool IsLegal;
        /// <summary>この着手で取った相手の石の数。</summary>
        public readonly int Captured;
        public readonly IllegalMoveReason Reason;

        private MoveResult(bool isLegal, int captured, IllegalMoveReason reason)
        {
            IsLegal = isLegal;
            Captured = captured;
            Reason = reason;
        }

        public static MoveResult Legal(int captured)
        {
            return new MoveResult(true, captured, IllegalMoveReason.None);
        }

        public static MoveResult Illegal(IllegalMoveReason reason)
        {
            return new MoveResult(false, 0, reason);
        }

        public override string ToString()
        {
            return IsLegal ? "Legal(captured=" + Captured + ")" : "Illegal(" + Reason + ")";
        }
    }
}
