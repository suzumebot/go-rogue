using System.Collections.Generic;

namespace GoRogue.Game
{
    /// <summary>石・CPU・章のデータ。表そのものは GameData.Generated.cs（試作の data.js から自動で作る）</summary>
    public static partial class GameData
    {
        static Dictionary<string, CardDef> cards;
        static Dictionary<string, CpuDef> cpus;

        public static CardDef Card(string key)
        {
            if (cards == null)
            {
                cards = new Dictionary<string, CardDef>();
                foreach (var c in CardList)
                {
                    cards[c.Key] = c;
                }
            }

            return cards.TryGetValue(key, out var d) ? d : null;
        }

        public static CpuDef Cpu(string key)
        {
            if (cpus == null)
            {
                cpus = new Dictionary<string, CpuDef>();
                foreach (var c in CpuList)
                {
                    cpus[c.Key] = c;
                }
            }

            return cpus.TryGetValue(key, out var d) ? d : null;
        }
    }
}
