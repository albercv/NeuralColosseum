using System;
using System.Collections.Generic;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Live
{
    /// <summary>One clip of a plan, stretched (or squeezed) to `Seconds`.</summary>
    public sealed class Step
    {
        public readonly string Clip; public readonly float Seconds;
        public Step(string clip, float seconds) { Clip = clip; Seconds = seconds; }
    }

    /// <summary>What a fighter plays for one action: clips in order, hand props (null = class default, "" = empty hand), when the target reacts.</summary>
    public sealed class Plan
    {
        public Step[] Steps; public string Right, Left;
        public bool Hold;      // the last clip loops until the fighter's next turn (Defend)
        public float HitAt;    // seconds after the start when the target(s) react
        public bool Projectile;
        public float Total { get { float t = 0; foreach (var s in Steps) t += s.Seconds; return t; } }
    }

    /// <summary>Pure: game event / action detail → clips, props and timing (spec §4, §9). No UnityEngine.</summary>
    public static class AnimationMap
    {
        public const float AttackBudget = 0.9f, MovePerCell = 0.25f, HitTime = 0.4f;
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

        /// <summary>Plan of an attack by the `detail` of its Damaged event (strike, heavy, arrow, shove, fireball); null for burn and anything else.</summary>
        public static Plan ForDetail(string detail, bool sk)
        {
            switch (detail)
            {
                case "strike": return new Plan { Steps = new[] { S("Melee_1H_Attack_Chop", 0.6f) }, HitAt = 0.3f };
                case "heavy": return new Plan { Steps = new[] { S("Melee_2H_Attack_Chop", 0.9f) }, Right = Skin("sword_2handed", sk), Left = "", HitAt = 0.5f };
                case "shove": return new Plan { Steps = new[] { S("Melee_Unarmed_Attack_Kick", 0.5f) }, Left = Skin("shield_round", sk), HitAt = 0.25f };
                case "arrow": return new Plan { Steps = new[] { S("Ranged_Bow_Draw", 0.4f), S("Ranged_Bow_Release", 0.5f) }, Right = Skin("bow_withString", sk), Left = "", HitAt = 0.55f, Projectile = true };
                case "fireball": return new Plan { Steps = new[] { S("Ranged_Magic_Spellcasting", 0.5f) }, Right = Skin("staff", sk), Left = "", HitAt = 0.3f };
                default: return null;
            }
        }

        /// <summary>Plan of a non-attack event: Defended (block, loops), Healed.</summary>
        public static Plan ForEvent(GameEventKind k, bool sk)
        {
            switch (k)
            {
                case GameEventKind.Defended: return new Plan { Steps = new[] { S("Melee_Block", 0.3f), S(BlockingLoop, 0.1f) }, Left = Skin("shield_round", sk), Hold = true };
                case GameEventKind.Healed: return new Plan { Steps = new[] { S("Use_Item", 0.8f) }, Right = "mug_full" };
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
            for (int i = 0; i < batch.Count; i++) if (batch[i].Kind == GameEventKind.Damaged && batch[i].Detail == "fireball") last = i;
            for (int i = 0; i < last; i++) r[i] = true;
            return r;
        }
    }
}
