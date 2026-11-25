using System;
using System.Collections.Generic;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Live
{
    /// <summary>One clip of a plan, stretched (or squeezed) to `Seconds`.</summary>
    public sealed class Step
    {
        public readonly string Clip; public readonly float Seconds;
        public readonly bool Native; // plays at its own speed (its tail may run past the playback wait); Seconds is how long the step lasts
        public Step(string clip, float seconds, bool native = false) { Clip = clip; Seconds = seconds; Native = native; }
    }

    /// <summary>What a fighter plays for one action: clips in order, hand props (null = class default, "" = empty hand), when the target reacts.</summary>
    public sealed class Plan
    {
        public Step[] Steps; public string Right, Left;
        public bool Hold;      // sets the guard (Defend): the last clip loops, and the fighter returns to the guard pose until its next turn
        public float Wait;     // how long playback waits for this action (the clips may run longer)
        public float HitAt;    // seconds after the start when the target(s) react
        public bool Projectile;
    }

    /// <summary>
    /// Pure per-fighter animation state. A guard (Defend) is a flag of its own: any plan, hit or move may play over it and the
    /// fighter returns to the guard pose, until its next turn starts.
    /// </summary>
    public sealed class Pose
    {
        public const float WalkGrace = 0.35f; // a bit over the 0.3 s decision pause between two moves of one turn
        public bool Guard;
        private float _planT0 = -1, _walkUntil = -1;

        /// <summary>A new plan may start unless one already started this very frame (a fireball's later hits).</summary>
        public bool Starts(float now) { if (_planT0 >= now) return false; _planT0 = now; return true; }

        public void Moved(float now, float dur) => _walkUntil = now + dur + WalkGrace;
        public void Stopped() => _walkUntil = -1;
        public void TurnStarted() { Guard = false; }

        /// <summary>The loop to show when nothing is scripted: walking while moves chain, else guard or idle.</summary>
        public string Rest(float now, bool sk) => now < _walkUntil ? AnimationMap.Walk(sk) : Guard ? AnimationMap.BlockingLoop : AnimationMap.Idle(sk);

        /// <summary>Left-hand prop at rest: the shield while guarding.</summary>
        public string LeftAtRest(string classLeft, bool sk) => Guard ? AnimationMap.Shield(sk) : classLeft;
    }

    /// <summary>Pure: game event / action detail → clips, props and timing (spec §4, §9). No UnityEngine.</summary>
    public static class AnimationMap
    {
        public const float AttackBudget = 0.9f, MovePerCell = 0.25f, HitTime = 0.4f;
        internal const float ArrowReleaseAt = 0.4f, FireballLaunchAt = 0.1f;
        private const float StrikeImpact = 0.3f, HeavyImpact = 0.5f, ShoveImpact = 0.25f, ArrowImpact = 0.55f, FireballImpact = 0.3f;
        // Skeletons carry Skeleton_* stand-ins for the per-action props (crossbow, staff, axe, small shield): ruled acceptable.
        // They attach to the same handslot bones; the adventurer props would work on them too.
        public static readonly string[] Props = { "bow_withString", "arrow_bow", "staff", "sword_2handed", "shield_round", "mug_full", "Skeleton_Crossbow", "Skeleton_Arrow", "Skeleton_Staff", "Skeleton_Axe", "Skeleton_Shield_Small_A" };

        public static string Idle(bool sk) => sk ? "Skeletons_Idle" : "Idle_A";
        public static string Walk(bool sk) => sk ? "Skeletons_Walking" : "Walking_A";
        public static string Death(bool sk) => sk ? "Skeletons_Death" : "Death_A";
        public const string Hit = "Hit_A", Pushed = "Hit_B", Pickup = "PickUp", BlockingLoop = "Melee_Blocking";

        /// <summary>Every clip name the controller needs.</summary>
        public static readonly string[] Clips =
        {
            "Idle_A", "Skeletons_Idle", "Walking_A", "Skeletons_Walking", "Melee_1H_Attack_Chop", "Melee_2H_Attack_Chop", "Melee_Unarmed_Attack_Kick",
            "Ranged_Bow_Draw", "Ranged_Bow_Release", "Ranged_Magic_Spellcasting", "Melee_Block", "Melee_Blocking", "Use_Item",
            "Hit_A", "Hit_B", "Death_A", "Skeletons_Death", "PickUp",
        };

        private static Step S(string c, float s) => new Step(c, s);

        internal static float ImpactAt(string detail)
        {
            switch (detail)
            {
                case "strike": return StrikeImpact;
                case "heavy": return HeavyImpact;
                case "shove": return ShoveImpact;
                case "arrow": return ArrowImpact;
                case "fireball": return FireballImpact;
                default: return 0f;
            }
        }

        /// <summary>Plan of an attack by the `detail` of its Damaged event (strike, heavy, arrow, shove, fireball); null for burn and anything else.</summary>
        public static Plan ForDetail(string detail, bool sk)
        {
            switch (detail)
            {
                case "strike": return new Plan { Steps = new[] { S("Melee_1H_Attack_Chop", 0.6f) }, Wait = 0.6f, HitAt = StrikeImpact };
                case "heavy": return new Plan { Steps = new[] { S("Melee_2H_Attack_Chop", 0.9f) }, Wait = 0.9f, Right = Skin("sword_2handed", sk), Left = "", HitAt = HeavyImpact };
                case "shove": return new Plan { Steps = new[] { S("Melee_Unarmed_Attack_Kick", 0.5f) }, Wait = 0.5f, Left = Skin("shield_round", sk), HitAt = ShoveImpact };
                case "arrow": return new Plan { Steps = new[] { S("Ranged_Bow_Draw", ArrowReleaseAt), new Step("Ranged_Bow_Release", 1.33f, true) }, Wait = 0.9f, Right = Skin("bow_withString", sk), Left = "", HitAt = ArrowImpact, Projectile = true };
                case "fireball": return new Plan { Steps = new[] { S("Ranged_Magic_Spellcasting", 0.5f) }, Wait = 0.5f, Right = Skin("staff", sk), Left = "", HitAt = FireballImpact };
                default: return null;
            }
        }

        /// <summary>Plan of a non-attack event: Defended (block, loops), Healed.</summary>
        public static Plan ForEvent(GameEventKind k, bool sk)
        {
            switch (k)
            {
                case GameEventKind.Defended: return new Plan { Steps = new[] { new Step("Melee_Block", 1.07f, true), S(BlockingLoop, 0.1f) }, Wait = 0.3f, Left = Skin("shield_round", sk), Hold = true };
                case GameEventKind.Healed: return new Plan { Steps = new[] { new Step("Use_Item", 1.6f, true) }, Wait = 0.8f, Right = "mug_full" };
                default: return null;
            }
        }

        private static string Skin(string prop, bool sk)
        {
            if (!sk) return prop;
            switch (prop)
            {
                case "bow_withString": return "Skeleton_Crossbow";
                case "staff": return "Skeleton_Staff";
                case "sword_2handed": return "Skeleton_Axe";
                case "shield_round": return "Skeleton_Shield_Small_A";
                default: return prop;
            }
        }

        public static string Shield(bool sk) => Skin("shield_round", sk);

        public static string ProjectileProp(bool sk) => sk ? "Skeleton_Arrow" : "arrow_bow";

        /// <summary>A clip the controller does not have falls back to idle.</summary>
        public static string Resolve(string clip, Func<string, bool> has, bool sk) => has(clip) ? clip : Idle(sk);

        /// <summary>
        /// Per event of one batch: true when it belongs to a fireball whose last hit comes later in the batch, so playback does not
        /// wait on it and every victim reacts together.
        /// </summary>
        public static bool[] Concurrent(IReadOnlyList<GameEvent> batch)
        {
            var r = new bool[batch.Count];
            int last = -1;
            int first = -1;
            for (int i = 0; i < batch.Count; i++)
                if (batch[i].Kind == GameEventKind.Damaged && batch[i].Detail == "fireball") { if (first < 0) first = i; last = i; }
            for (int i = first < 0 ? 0 : first; i < last; i++) r[i] = true;
            return r;
        }
    }
}
