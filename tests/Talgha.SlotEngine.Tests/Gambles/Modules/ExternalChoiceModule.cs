using System.Text.Json;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;

namespace Talgha.SlotEngine.Tests.Gambles.Modules;

// Deliberately lives outside the engine assembly and resolves in one choice, with no card/deal phases.
internal sealed class ExternalChoiceModule(long maximumPayoutUnits) : IGambleModule
{
    public const string ModuleType = "test-choice";
    public const string ModuleVersion = "test-choice-v1";
    public string Type => ModuleType;
    public string RulesVersion => ModuleVersion;
    public string ConfigurationKey => $"{ModuleVersion}:maximum={MaximumPayoutUnits}";
    public long MaximumPayoutUnits { get; } = maximumPayoutUnits;

    public bool CanOffer(long amount) => amount > 0 && amount <= MaximumPayoutUnits / 2;

    public void ValidateRules(GameDefinition game)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumPayoutUnits, 2);
    }

    public JsonElement Start(GambleContext context, IRandomDrawSource draws)
    {
        if (!CanOffer(context.InitialAmountUnits) || context.Steps != 0)
        {
            throw new ArgumentException("An eligible initial amount and zero steps are required.", nameof(context));
        }
        int target = new DrawSequence(context.GambleId, draws).Next("test-choice-v1/target", 2);
        return GambleJson.Serialize(new State(
            context.GambleId,
            context.SpinEvaluationId,
            context.InitialAmountUnits,
            target,
            null,
            context.InitialAmountUnits));
    }

    public JsonElement Apply(GambleContext context, JsonElement state, JsonElement action, IRandomDrawSource draws)
    {
        var saved = Read(context, state);
        if (saved.Selected is not null)
        {
            throw new InvalidOperationException("The choice has already resolved.");
        }
        var choice = GambleJson.Deserialize<Choice>(action);
        ArgumentOutOfRangeException.ThrowIfNegative(choice.Index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(choice.Index, 1);
        return GambleJson.Serialize(saved with
        {
            Selected = choice.Index,
            AmountUnits = choice.Index == saved.Target ? checked(saved.InitialAmountUnits * 2) : 0
        });
    }

    public GambleInspection Inspect(GambleContext context, JsonElement state)
    {
        var saved = Read(context, state);
        bool completed = saved.Selected is not null;
        return new GambleInspection(
            saved.AmountUnits,
            completed,
            completed ? [] : ["choose"],
            GambleJson.Serialize(new PublicView(completed ? saved.Target : null, saved.Selected)));
    }

    private State Read(GambleContext context, JsonElement json)
    {
        var state = GambleJson.Deserialize<State>(json);
        bool completed = state.Selected is not null;
        long expectedAmount = completed
            ? state.Selected == state.Target ? checked(state.InitialAmountUnits * 2) : 0
            : state.InitialAmountUnits;
        if (state.GambleId != context.GambleId || state.SpinEvaluationId != context.SpinEvaluationId
            || state.InitialAmountUnits != context.InitialAmountUnits || !CanOffer(state.InitialAmountUnits)
            || state.Target is < 0 or > 1 || state.Selected is < 0 or > 1
            || context.Steps != (completed ? 1 : 0) || state.AmountUnits != expectedAmount)
        {
            throw new ArgumentException("The choice state does not match its context or rules.", nameof(json));
        }
        return state;
    }

    public sealed record Choice(int Index);
    public sealed record PublicView(int? RevealedTarget, int? Selected);
    public sealed record State(string GambleId, string SpinEvaluationId, long InitialAmountUnits, int Target, int? Selected, long AmountUnits);
    public sealed record Settings(long MaximumPayoutUnits);

    internal sealed class Factory : IGambleModuleFactory
    {
        public string Type => ModuleType;
        public string RulesVersion => ModuleVersion;
        public IGambleModule Compile(JsonElement settings) => new ExternalChoiceModule(GambleJson.Deserialize<Settings>(settings).MaximumPayoutUnits);
    }
}
