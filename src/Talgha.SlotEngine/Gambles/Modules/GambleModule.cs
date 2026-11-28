using System.Text.Json;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Gambles.Modules;

/// <summary>
/// Adapts strongly typed module logic to the engine's registered JSON boundary. Each module owns its types
/// and their codecs; the round processor does not need a list of their private fields or player decisions.
/// </summary>
public abstract class GambleModule<TState, TAction, TView> : IGambleModule
    where TState : notnull
    where TAction : notnull
    where TView : notnull
{
    public abstract string Type { get; }
    public abstract string RulesVersion { get; }
    public abstract string ConfigurationKey { get; }
    public abstract long MaximumPayoutUnits { get; }
    public abstract bool CanOffer(long amount);
    public abstract void ValidateRules(GameDefinition game);

    public JsonElement Start(GambleContext context, IRandomDrawSource draws)
    {
        ValidateContext(context);
        ArgumentNullException.ThrowIfNull(draws);
        if (context.Steps != 0 || !CanOffer(context.InitialAmountUnits))
        {
            throw new ArgumentException("Creation requires an eligible initial amount and zero steps.", nameof(context));
        }
        var state = CreateState(context, draws);
        DescribeValidatedState(context, state);
        return GambleJson.Serialize(state);
    }

    public JsonElement Apply(GambleContext context, JsonElement state, JsonElement action, IRandomDrawSource draws)
    {
        ValidateContext(context);
        ArgumentNullException.ThrowIfNull(draws);
        var current = GambleJson.Deserialize<TState>(state);
        var description = DescribeValidatedState(context, current);
        if (description.IsCompleted)
        {
            throw new InvalidOperationException("The gamble is complete.");
        }
        var decision = GambleJson.Deserialize<TAction>(action);
        var nextContext = context with { Steps = checked(context.Steps + 1) };
        var next = ApplyAction(context, current, decision, draws);
        DescribeValidatedState(nextContext, next);
        return GambleJson.Serialize(next);
    }

    public GambleInspection Inspect(GambleContext context, JsonElement state)
    {
        ValidateContext(context);
        var description = DescribeValidatedState(context, GambleJson.Deserialize<TState>(state));
        return new GambleInspection(
            description.AmountUnits,
            description.IsCompleted,
            description.AllowedActions,
            GambleJson.Serialize(description.View));
    }

    protected abstract TState CreateState(GambleContext context, IRandomDrawSource draws);
    protected abstract TState ApplyAction(GambleContext context, TState state, TAction action, IRandomDrawSource draws);
    protected abstract void ValidateState(GambleContext context, TState state);
    protected abstract GambleDescription<TView> DescribeState(GambleContext context, TState state);

    private GambleDescription<TView> DescribeValidatedState(GambleContext context, TState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateState(context, state);
        var description = DescribeState(context, state)
            ?? throw new InvalidOperationException("A module must provide a state description.");
        if (description.AmountUnits < 0 || description.AmountUnits > MaximumPayoutUnits
            || description.AllowedActions.IsDefault || description.View is null
            || description.AllowedActions.Any(action => !IdentityText.IsValid(action))
            || description.AllowedActions.Distinct(StringComparer.Ordinal).Count() != description.AllowedActions.Length
            || description.IsCompleted != description.AllowedActions.IsEmpty)
        {
            throw new InvalidOperationException("Module payout, permitted actions, or public view is inconsistent.");
        }
        return description;
    }

    private static void ValidateContext(GambleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IdentityText.Require(context.GambleId, nameof(context.GambleId));
        IdentityText.Require(context.SpinEvaluationId, nameof(context.SpinEvaluationId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(context.InitialAmountUnits);
        ArgumentOutOfRangeException.ThrowIfNegative(context.Steps);
    }
}
