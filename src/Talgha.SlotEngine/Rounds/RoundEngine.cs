using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Rounds;

/// <summary>
/// Stateless round processor for the versioned spin/optional-gamble composition.
/// Calculators own feature mechanics; this processor owns their order and round completion.
/// </summary>
public sealed class RoundEngine : IRoundEngine
{
    private readonly SpinCalculator _spins = new();

    public RoundTransition Apply(GameDefinition game, RoundState? state, RoundAction action, IRandomDrawSource draws)
    {
        RequireRoundRules(game);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(draws);

        var recording = new RecordingDrawSource(draws);
        RoundState next;
        if (action is RoundAction.Start start)
        {
            if (state is not null)
            {
                throw new InvalidOperationException("Start requires a new round; it cannot replace an existing round.");
            }
            next = Start(game, start, recording);
        }
        else
        {
            ArgumentNullException.ThrowIfNull(state);
            ValidateState(game, state);
            next = game.RoundRules!.Version == RoundRules.ModularVersion
                ? ModularGambleRound.Advance(game, state, action, recording)
                : LegacyGambleRound.Advance(game, state, action, recording);
        }

        return new RoundTransition(next, Present(game, next), recording.Snapshot());
    }

    public void ValidateState(GameDefinition game, RoundState state)
    {
        RequireRoundRules(game);
        RoundStateValidator.Validate(game, state);
    }

    public RoundView Present(GameDefinition game, RoundState state)
    {
        ValidateState(game, state);
        return RoundPresentation.Present(game, state);
    }

    private RoundState Start(GameDefinition game, RoundAction.Start action, IRandomDrawSource draws)
    {
        IdentityText.Require(action.RoundId, nameof(action.RoundId));
        var spin = _spins.Evaluate(game, new SpinRequest(SpinId(action.RoundId), action.StakeUnits), draws);
        return game.RoundRules!.Version == RoundRules.ModularVersion
            ? ModularGambleRound.Start(game, action.RoundId, spin, draws)
            : LegacyGambleRound.Start(game, action.RoundId, spin);
    }

    internal static void RequireRoundRules(GameDefinition game)
    {
        ArgumentNullException.ThrowIfNull(game);
        game.RequireCompletedConstruction();
        if (game.RoundRules is null)
        {
            throw new InvalidOperationException("The game must explicitly configure round rules before using the round engine.");
        }
    }

    internal static string SpinId(string roundId) => $"round/{roundId}/spin";
    internal static string GambleId(string roundId) => $"round/{roundId}/gamble";
}
