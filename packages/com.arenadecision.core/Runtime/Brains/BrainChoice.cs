#nullable enable
using System.Collections.Generic;

namespace ArenaDecision.Core.Brains
{
    public sealed class BrainChoice
    {
        public char Letter { get; }
        public IReadOnlyDictionary<char, double> Probabilities { get; }
        public double Confidence { get; }
        public IReadOnlyDictionary<string, BrainChoice>? DiplomacyChoices { get; }
        public BrainChoice? StrategyChoice { get; }
        public double ChosenProbability => Probabilities.TryGetValue(Letter, out var p) ? p : 0;

        public BrainChoice(char letter, IReadOnlyDictionary<char, double> probabilities, double confidence, BrainChoice? strategyChoice = null,
            IReadOnlyDictionary<string, BrainChoice>? diplomacyChoices = null)
        {
            Letter = letter; Probabilities = probabilities; Confidence = confidence;
            StrategyChoice = strategyChoice; DiplomacyChoices = diplomacyChoices;
        }
    }
}
