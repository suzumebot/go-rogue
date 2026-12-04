namespace GoSlot.GoCore
{
    /// <summary>盤上の1点の状態。</summary>
    public enum Stone : byte
    {
        Empty = 0,
        Black = 1,
        White = 2,
    }

    public static class StoneExtensions
    {
        /// <summary>相手の色を返す（Empty は Empty のまま）。</summary>
        public static Stone Opponent(this Stone stone)
        {
            switch (stone)
            {
                case Stone.Black: return Stone.White;
                case Stone.White: return Stone.Black;
                default: return Stone.Empty;
            }
        }

        /// <summary>盤面文字列での表記（黒 X、白 O、空点 .）。</summary>
        public static char ToChar(this Stone stone)
        {
            switch (stone)
            {
                case Stone.Black: return 'X';
                case Stone.White: return 'O';
                default: return '.';
            }
        }

        public static Stone FromChar(char c)
        {
            switch (c)
            {
                case 'X':
                case 'x':
                case 'B':
                case 'b':
                    return Stone.Black;
                case 'O':
                case 'o':
                case 'W':
                case 'w':
                    return Stone.White;
                case '.':
                case '+':
                case '-':
                    return Stone.Empty;
                default:
                    throw new System.FormatException("盤面に使えない文字です: '" + c + "'");
            }
        }
    }
}
