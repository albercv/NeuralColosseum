#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ArenaDecision.Core.Brains
{
    public interface IBrain
    {
        string Name { get; }
        Task<TimeSpan> PrepareAsync(CancellationToken ct);
        Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct);
    }
}
