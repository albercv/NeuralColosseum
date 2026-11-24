#nullable enable
using System;

namespace ArenaDecision.Ollama
{
    public sealed class DecisionFailedException : Exception
    {
        public DecisionFailedException(string message) : base(message) { }
        public DecisionFailedException(string message, Exception inner) : base(message, inner) { }
    }
}
