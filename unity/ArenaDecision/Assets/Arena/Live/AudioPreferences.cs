using System;
using System.Globalization;
using ArenaDecision.Storage;

namespace ArenaDecision.Live
{
    public readonly struct AudioPreferences
    {
        public static readonly AudioPreferences Defaults = new AudioPreferences(60, 80, false);
        private const string MusicKey = "audio.music", EffectsKey = "audio.sfx", MutedKey = "audio.muted";

        public readonly int Music, Effects;
        public readonly bool Muted;

        public AudioPreferences(int music, int effects, bool muted)
        {
            Music = Clamp(music); Effects = Clamp(effects); Muted = muted;
        }

        public static AudioPreferences Load(SqliteSettings s) => new AudioPreferences(
            Read(s, MusicKey, Defaults.Music), Read(s, EffectsKey, Defaults.Effects),
            bool.TryParse(s.Get(MutedKey), out var muted) && muted);

        public void Save(SqliteSettings s)
        {
            s.Set(MusicKey, Music.ToString(CultureInfo.InvariantCulture));
            s.Set(EffectsKey, Effects.ToString(CultureInfo.InvariantCulture));
            s.Set(MutedKey, Muted ? "true" : "false");
        }

        private static int Clamp(int value) => Math.Max(0, Math.Min(100, value));

        private static int Read(SqliteSettings s, string key, int fallback) =>
            int.TryParse(s.Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }
}
