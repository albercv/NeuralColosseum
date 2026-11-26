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
            "stay unnoticed, keep to your area and look for treasures",
            "eliminate every rival",
            "get the best weapons and the chest",
            "avoid making enemies and keep rivals friendly",
            "avoid fights and be alive at the end",
            "attack the weakest rival when it pays off",
        };

        public static DecisionQuestion Question { get; } = new DecisionQuestion(QuestionName,
            "What is your strategy for this match? If you already have a strategy, you may keep it or change it.",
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
