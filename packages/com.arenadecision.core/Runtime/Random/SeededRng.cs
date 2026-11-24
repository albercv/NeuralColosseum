#nullable enable
using System;
using System.Collections.Generic;

namespace ArenaDecision.Core
{
    /// <summary>Deterministic SplitMix64 generator. All game randomness comes from here.</summary>
    public sealed class SeededRng
    {
        private readonly ulong _seed;
        private ulong _state;

        public SeededRng(ulong seed)
        {
            _seed = seed;
            _state = seed;
        }

        private static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        private ulong NextUInt64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                return Mix(_state);
            }
        }

        /// <summary>Uniform integer in [0, maxExclusive), using rejection to avoid modulo bias.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            ulong max = (ulong)maxExclusive;
            ulong limit = ulong.MaxValue - (ulong.MaxValue % max) - 1; // largest multiple of max, minus 1
            ulong v;
            do { v = NextUInt64(); } while (v > limit);
            return (int)(v % max);
        }

        public double NextDouble() => (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);

        /// <summary>Independent stream derived from the original seed and the salt, not from the current state.</summary>
        public SeededRng Fork(ulong salt)
        {
            unchecked { return new SeededRng(Mix(_seed ^ (salt * 0x9E3779B97F4A7C15UL))); }
        }

        /// <summary>Fisher-Yates.</summary>
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }
    }
}
