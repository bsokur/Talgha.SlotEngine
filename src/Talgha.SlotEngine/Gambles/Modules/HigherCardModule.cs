using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>Registered adapter around the existing higher-card mathematics and draw sequence.</summary>
public sealed class HigherCardModule : GambleModule<GambleState, HigherCardAction, HigherCardView>
{
    private readonly HigherCardGamble _game;

    public HigherCardModule(GambleRules rules)
    {
        _game = new HigherCardGamble(rules);
    }

    public override string Type => "higher-card";
    public override string RulesVersion => HigherCardGamble.RulesVersion;
    public override string ConfigurationKey => $"{Type}:{_game.Rules.ConfigurationKey}";
    public override long MaximumPayoutUnits => _game.Rules.MaximumPayoutUnits;
    public override bool CanOffer(long amount) => _game.CanOffer(amount);
    public override void ValidateRules(GameDefinition game) => ArgumentNullException.ThrowIfNull(game);

    protected override GambleState CreateState(GambleContext context, IRandomDrawSource draws) =>
        _game.Create(context.GambleId, context.SpinEvaluationId, context.InitialAmountUnits);

    protected override GambleState ApplyAction(GambleContext context, GambleState state, HigherCardAction action, IRandomDrawSource draws)
    {
        if (action.Kind is not ("deal" or "pick" or "collect")
            || (action.Kind == "pick" ? action.CardIndex is null or < 0 or > 3 : action.CardIndex is not null))
        {
            throw new ArgumentException("Expected deal, collect, or pick with an index from zero to three.", nameof(action));
        }
        return action.Kind switch
        {
            "deal" => _game.Deal(state, draws),
            "pick" => _game.Pick(state, action.CardIndex!.Value),
            _ => _game.Collect(state)
        };
    }

    protected override void ValidateState(GambleContext context, GambleState state)
    {
        _game.ValidateState(state);
        if (state.GambleId != context.GambleId || state.SpinEvaluationId != context.SpinEvaluationId
            || state.InitialAmountUnits != context.InitialAmountUnits)
        {
            throw new ArgumentException("The card state is not bound to this gamble and initial amount.", nameof(state));
        }

        long expectedSteps = 2L * state.AttemptsUsed;
        if (state.Status == GambleStatus.AwaitingPick)
        {
            expectedSteps--;
        }
        else if (state.Status == GambleStatus.Collected
            && (state.AttemptsUsed == 0 || _game.StatusAfterPick(state.AmountUnits, state.AttemptsUsed) == GambleStatus.Ready))
        {
            expectedSteps++;
        }
        if (context.Steps != expectedSteps)
        {
            throw new ArgumentException("The step count does not match the card decisions.", nameof(context));
        }
    }

    protected override GambleDescription<HigherCardView> DescribeState(GambleContext context, GambleState state)
    {
        ImmutableArray<string> actions = state.Status switch
        {
            GambleStatus.Ready => ["deal", "collect"],
            GambleStatus.AwaitingPick => ["pick"],
            _ => []
        };
        var view = new HigherCardView(
            state.AmountUnits,
            state.AttemptsUsed,
            _game.Rules.MaximumAttempts - state.AttemptsUsed,
            state.Cards.IsEmpty ? null : state.Cards[0],
            state.SelectedCardIndex,
            state.LastOutcome,
            state.SelectedCardIndex is not null ? state.Cards.Skip(1).ToImmutableArray() : []);
        return new GambleDescription<HigherCardView>(state.AmountUnits, actions.IsEmpty, actions, view);
    }
}
