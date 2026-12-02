using System.Reflection;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine;

/// <summary>
/// Public entry point for complete gameplay. Apply advances a round; Evaluate retains the standalone spin API.
/// State and randomness are supplied by the caller. The engine performs no storage or wallet operations.
/// </summary>
public sealed class SlotEngine : ISlotEngine
{
    private readonly RoundEngine _rounds = new();
    private readonly SpinCalculator _spins = new();

    public static Guid BuildId => typeof(SlotEngine).Module.ModuleVersionId;

    /// <summary>Version of the underlying spin mathematics; round composition has its own configured version.</summary>
    public const string RulesVersion = "slot-engine-v1";

    public static string EngineVersion { get; } = typeof(SlotEngine).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? throw new InvalidOperationException("Engine build version is missing.");

    /// <summary>Applies a round action using caller-supplied state and randomness, without automatic draw recording.</summary>
    public RoundTransition Apply(GameDefinition game, RoundState? state, RoundAction action, IRandomDrawSource draws) =>
        _rounds.Apply(game, state, action, draws);

    /// <summary>Checks saved state for structural consistency and release binding.</summary>
    public void ValidateState(GameDefinition game, RoundState state) => _rounds.ValidateState(game, state);

    /// <summary>Validates and presents saved state without advancing gameplay.</summary>
    public RoundView Present(GameDefinition game, RoundState state) => _rounds.Present(game, state);

    /// <summary>Calculates one standalone spin. Use Apply for engine-owned feature progression.</summary>
    public SpinEvaluation Evaluate(GameDefinition game, SpinRequest request, IRandomDrawSource draws) =>
        _spins.Evaluate(game, request, draws);
}
