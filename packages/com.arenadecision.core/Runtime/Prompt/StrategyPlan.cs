#nullable enable
using System;
using System.Linq;
using ArenaDecision.Core.Brains;

namespace ArenaDecision.Core.Prompt
{
    public enum FighterStrategy { Stealth, Extermination, Armament, Diplomacy, Survival, Opportunist }

    public static class StrategyPlan
    {
        public const string QuestionName = "strategy";
        private static readonly string[] Descriptions =
        {
            // Each one says how it earns points (the goal), none is forbidden: playing safe stays a choice for whoever is ahead.
            "stay away from rivals and score from prizes and the chest",
            "score from damage and eliminations by hunting every rival",
            "get the chest and the best weapons, then score with them",
            "make non-aggression pacts and score from prizes while rivals fight each other",
            "avoid fights to protect your hp and your lead; scores little by itself",
            "score by attacking the weakest rival when it pays off",
        };

        public static DecisionQuestion Question { get; } = new DecisionQuestion(QuestionName,
            "Which strategy gives you the best chance to finish alive with the most points? If you already have a strategy, you may keep it or change it.",
            Array.AsReadOnly(Descriptions.Select((_, i) => new DecisionOption((char)('A' + i), Text((FighterStrategy)i), null, null)).ToArray()));

        public static string Id(FighterStrategy strategy) => strategy.ToString().ToLowerInvariant();
        public static string Text(FighterStrategy strategy) => Id(strategy) + " — " + Descriptions[(int)strategy];

        public static FighterStrategy? FromLetter(char letter)
        {
            int index = letter - 'A';
            return index >= 0 && index < Descriptions.Length ? (FighterStrategy)index : (FighterStrategy?)null;
        }

        internal static BrainChoice FixedChoice(FighterStrategy strategy)
        {
            char letter = (char)('A' + (int)strategy);
            return new BrainChoice(letter, Question.Options.ToDictionary(o => o.Letter, o => o.Letter == letter ? 1.0 : 0.0), 1.0);
        }
    }
}
