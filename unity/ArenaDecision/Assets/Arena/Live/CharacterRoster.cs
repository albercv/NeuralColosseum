using System.Collections.Generic;

namespace ArenaDecision.Live
{
    /// <summary>Which KayKit model a seat wears and what it carries by default (right / left hand prop; null = empty).</summary>
    public sealed class CharacterSpec
    {
        public readonly string Name, Right, Left;
        public readonly bool Skeleton;
        public CharacterSpec(string name, string right, string left = null, bool skeleton = false) { Name = name; Right = right; Left = left; Skeleton = skeleton; }
    }

    // Skeletons wear Skeleton_* weapons in place of the adventurer ones (ruled acceptable; see AnimationMap.Skin for the per-action stand-ins).
    /// <summary>Seat → character (fixed order); a seated human always wears the Knight and the others shift down the list, no duplicates.</summary>
    public static class CharacterRoster
    {
        public static readonly CharacterSpec[] Order =
        {
            new CharacterSpec("Knight", "sword_1handed", "shield_round"),
            new CharacterSpec("Barbarian", "axe_1handed"),
            new CharacterSpec("Mage", "staff"),
            new CharacterSpec("Rogue", "dagger"),
            new CharacterSpec("Rogue_Hooded", "dagger"),
            new CharacterSpec("Skeleton_Warrior", "Skeleton_Blade", "Skeleton_Shield_Small_A", true),
            new CharacterSpec("Skeleton_Mage", "Skeleton_Staff", null, true),
            new CharacterSpec("Skeleton_Rogue", "Skeleton_Axe", null, true),
        };

        /// <summary>One spec per seat. `humanId` is the human's seat (-1: none); seats beyond 8 reuse the list round-robin.</summary>
        public static CharacterSpec[] Assign(int seats, int humanId)
        {
            var res = new CharacterSpec[seats];
            int next = humanId >= 0 && humanId < seats ? 1 : 0; // the Knight is reserved for the human
            for (int i = 0; i < seats; i++)
            {
                if (i == humanId) { res[i] = Order[0]; continue; }
                res[i] = Order[next % Order.Length]; next++;
            }
            return res;
        }

        /// <summary>Every prop name any character or action can show (for the prefab builder).</summary>
        public static IEnumerable<string> AllProps()
        {
            var set = new SortedSet<string>();
            foreach (var c in Order) { if (c.Right != null) set.Add(c.Right); if (c.Left != null) set.Add(c.Left); }
            foreach (var p in AnimationMap.Props) set.Add(p);
            return set;
        }
    }
}
