using System;
using System.Globalization;

namespace ArenaDecision.Cli
{
    public static class Args
    {
        public static int PosInt(string v, string name) =>
            int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
                ? n : throw new ArgumentException("--" + name + " debe ser un entero > 0");

        public static ulong Seed(string v) =>
            ulong.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                ? n : throw new ArgumentException("--seed debe ser un entero >= 0");
    }
}
