#nullable enable
using System.Collections.Generic;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Core.Prompt
{
    public sealed class DecisionOption
    {
        public char Letter { get; }
        public string Text { get; }
        public GameAction? Action { get; }
        public ActionKind? Kind { get; }

        public DecisionOption(char letter, string text, GameAction? action, ActionKind? kind)
        {
            Letter = letter; Text = text; Action = action; Kind = kind;
        }
    }

    public sealed class DecisionQuestion
    {
        public string Name { get; }
        public string Instructions { get; }
        public IReadOnlyList<DecisionOption> Options { get; }

        public DecisionQuestion(string name, string instructions, IReadOnlyList<DecisionOption> options)
        {
            Name = name; Instructions = instructions; Options = options;
        }
    }
}
