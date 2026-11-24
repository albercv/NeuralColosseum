using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Fixed seat colors and HP bar rule (spec: 4 colors, then grey + emblem; red with ❗ below 30 %).</summary>
    public static class Palette
    {
        private static readonly Color[] Seats = { Hex("#3987e5"), Hex("#d95926"), Hex("#199e70"), Hex("#e8c547") };
        public static readonly Color Grey = Hex("#8a94a3");
        public static readonly Color Danger = Hex("#e5484d");

        /// <summary>Seat is 0-based (fighter id); the 5th seat onwards is grey.</summary>
        public static Color ForSeat(int seat) => seat >= 0 && seat < Seats.Length ? Seats[seat] : Grey;

        public static bool HpWarning(int hp, int max) => hp * 10 < max * 3;

        public static Color HpBar(int hp, int max) => HpWarning(hp, max) ? Danger : Color.white;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
