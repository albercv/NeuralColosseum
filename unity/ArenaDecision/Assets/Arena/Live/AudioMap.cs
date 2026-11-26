using ArenaDecision.Core.Game;

namespace ArenaDecision.Live
{
    public enum AudioClipId
    {
        None, MenuMusic, MatchMusic, Victory, Strike, HeavyStrike, Shove, ArrowShot, ArrowHit,
        FireballCast, Explosion, Burn, Defend, Heal, Footstep, Hurt, Death, Prize, Spikes, Poison,
        Exhaustion, Detect, ChestAppears, KeyPickup, ChestOpen, UiClick, YourTurn, RoundStart,
        PactProposed, PactAccepted, PactRejected, PactEnded, Betrayal, Wrath, AllianceKept, AllianceBroken
    }

    public readonly struct AudioCue
    {
        public readonly AudioClipId Clip;
        public readonly float Volume, MinPitch, MaxPitch;

        public AudioCue(AudioClipId clip, float volume, float spread = 0f)
        {
            Clip = clip; Volume = volume; MinPitch = 1f - spread; MaxPitch = 1f + spread;
        }
    }

    /// <summary>Pure mapping from viewer events to sound cues. A default cue is silent.</summary>
    public static class AudioMap
    {
        public static readonly AudioCue UiClick = new AudioCue(AudioClipId.UiClick, 0.22f);
        public static readonly AudioCue YourTurn = new AudioCue(AudioClipId.YourTurn, 0.46f);
        public static readonly AudioCue Hurt = new AudioCue(AudioClipId.Hurt, 0.23f, 0.10f);

        public static AudioCue ForDecision(ActionKind? kind)
        {
            switch (kind)
            {
                case ActionKind.Arrow: return new AudioCue(AudioClipId.ArrowShot, 0.54f, 0.07f);
                case ActionKind.Fireball: return new AudioCue(AudioClipId.FireballCast, 0.50f, 0.06f);
                default: return default;
            }
        }

        public static AudioCue ForEvent(GameEventKind kind, string detail = null)
        {
            switch (kind)
            {
                case GameEventKind.Damaged:
                    switch (detail)
                    {
                        case "strike": return new AudioCue(AudioClipId.Strike, 0.57f, 0.10f);
                        case "heavy": return new AudioCue(AudioClipId.HeavyStrike, 0.73f, 0.08f);
                        case "shove": return new AudioCue(AudioClipId.Shove, 0.57f, 0.09f);
                        case "arrow": return new AudioCue(AudioClipId.ArrowHit, 0.56f, 0.08f);
                        case "fireball": return new AudioCue(AudioClipId.Explosion, 0.69f, 0.06f);
                        case "burn": case "poison": return default; // the tick owns the sound
                        default: return Hurt;
                    }
                case GameEventKind.RoundStarted: return new AudioCue(AudioClipId.RoundStart, 0.28f);
                case GameEventKind.Moved: return new AudioCue(AudioClipId.Footstep, 0.17f, 0.12f);
                case GameEventKind.Defended: return new AudioCue(AudioClipId.Defend, 0.58f, 0.09f);
                case GameEventKind.Healed: return new AudioCue(AudioClipId.Heal, 0.53f, 0.05f);
                case GameEventKind.BurnTick: return new AudioCue(AudioClipId.Burn, 0.34f, 0.09f);
                case GameEventKind.PoisonTick: return new AudioCue(AudioClipId.Poison, 0.20f, 0.10f);
                case GameEventKind.Eliminated: return new AudioCue(AudioClipId.Death, 0.56f, 0.12f);
                case GameEventKind.PrizeTaken: return new AudioCue(AudioClipId.Prize, 0.45f, 0.07f);
                case GameEventKind.TrapTriggered:
                    switch (detail)
                    {
                        case "Poison": return new AudioCue(AudioClipId.Poison, 0.44f, 0.07f);
                        case "Exhaustion": return new AudioCue(AudioClipId.Exhaustion, 0.45f, 0.07f);
                        default: return new AudioCue(AudioClipId.Spikes, 0.51f, 0.08f);
                    }
                case GameEventKind.TrapsDetected: return new AudioCue(AudioClipId.Detect, 0.36f, 0.05f);
                case GameEventKind.ChestSpawned: return new AudioCue(AudioClipId.ChestAppears, 0.47f);
                case GameEventKind.KeyTaken: return new AudioCue(AudioClipId.KeyPickup, 0.46f, 0.06f);
                case GameEventKind.ChestOpened: return new AudioCue(AudioClipId.ChestOpen, 0.56f, 0.06f);
                case GameEventKind.PactProposed: return new AudioCue(AudioClipId.PactProposed, 0.42f);
                case GameEventKind.PactAccepted: return new AudioCue(AudioClipId.PactAccepted, 0.45f);
                case GameEventKind.PactRejected: return new AudioCue(AudioClipId.PactRejected, 0.40f);
                case GameEventKind.PactLapsed: case GameEventKind.PactEnded: return new AudioCue(AudioClipId.PactEnded, 0.32f);
                case GameEventKind.Betrayal: return new AudioCue(AudioClipId.Betrayal, 0.55f);
                case GameEventKind.WrathStarted: return new AudioCue(AudioClipId.Wrath, 0.50f);
                // Detail "rounds:leader:until:delta:hits": hits 3 = both allies damaged the target.
                case GameEventKind.AllianceSettled:
                    return detail != null && detail.EndsWith(":3") ? new AudioCue(AudioClipId.AllianceKept, 0.48f) : new AudioCue(AudioClipId.AllianceBroken, 0.45f);
                // Shove damage owns the thud. The result screen owns the victory music.
                case GameEventKind.Pushed: case GameEventKind.LevelEnded:
                case GameEventKind.TurnStarted: case GameEventKind.TurnEnded: case GameEventKind.Burned:
                case GameEventKind.PrizeSpawned: case GameEventKind.KeyDropped:
                case GameEventKind.RoundAlive: case GameEventKind.SurviveEnd: return default;
                default: return default;
            }
        }
    }
}
