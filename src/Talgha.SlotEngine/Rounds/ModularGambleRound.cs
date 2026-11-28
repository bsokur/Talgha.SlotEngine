using System.Collections.Immutable;
using System.Text.Json;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Gambles.Modules;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Module-independent composition of one spin and one optional configured gamble.</summary>
internal static class ModularGambleRound
{
    internal static RoundState Start(GameDefinition game, string roundId, SpinEvaluation spin, IRandomDrawSource draws)
    {
        var state = new RoundState(roundId, game.RoundRules!.ConfigurationKey, 1, spin, null);
        var feature = game.GambleFeature;
        long amount = feature?.GetOfferedAmount(spin) ?? 0;
        if (feature is null || amount == 0)
        {
            return state;
        }

        long retained = feature.Funding.IsAdditionalAward ? spin.TotalPayoutUnits : 0;
        var context = Context(state, amount, 0);
        var data = feature.Module.Start(context, draws);
        return state with { Feature = Capture(feature.Module, context, retained, data) };
    }

    internal static RoundState Advance(GameDefinition game, RoundState state, RoundAction action, IRandomDrawSource draws)
    {
        if (state.Phase == RoundPhase.Completed)
        {
            throw new InvalidOperationException("The round's gameplay is complete.");
        }
        if (action is not RoundAction.PlayGamble play)
        {
            throw new ArgumentException("This round accepts module actions through PlayGamble.", nameof(action));
        }
        var saved = state.Feature!;
        var module = game.GambleFeature!.Module;
        long revision = checked(state.Revision + 1);
        long steps = checked(saved.Steps + 1);
        var context = Context(state, saved.InitialAmountUnits, saved.Steps);
        var data = module.Apply(context, saved.Data, play.Action, draws);
        return state with
        {
            Revision = revision,
            Feature = Capture(module, context with { Steps = steps }, saved.RetainedPayoutUnits, data)
        };
    }

    internal static void Validate(GameDefinition game, RoundState state)
    {
        if (state.Gamble is not null)
        {
            throw new ArgumentException("A modular round cannot contain legacy gamble state.", nameof(state));
        }
        var configured = game.GambleFeature;
        long offered = configured?.GetOfferedAmount(state.Spin) ?? 0;
        if (state.Feature is not { } saved)
        {
            if (offered != 0 || state.Revision != 1)
            {
                throw new ArgumentException("The round is missing its configured gamble state.", nameof(state));
            }
            return;
        }
        var feature = ValidateFeatureBinding(configured, state, saved, offered);
        var inspected = Inspect(feature.Module, Context(state, offered, saved.Steps), saved.Data);
        ValidateFeatureSummary(state, saved, inspected);
    }

    private static GambleFeature ValidateFeatureBinding(
        GambleFeature? configured,
        RoundState state,
        GambleFeatureState saved,
        long offered)
    {
        const string message = "The feature identity, funding, or progress does not match this round.";
        if (configured is null || offered <= 0 || saved.ModuleKey != configured.Module.ConfigurationKey)
        {
            throw new ArgumentException(message, nameof(state));
        }
        // Start creates revision one; every module action adds one step and one revision.
        if (saved.InitialAmountUnits != offered || saved.Steps < 0 || saved.Steps != state.Revision - 1)
        {
            throw new ArgumentException(message, nameof(state));
        }

        // Additional awards preserve the spin payout; spin-funded gambles put it at risk.
        long retainedPayout = configured.Funding.IsAdditionalAward ? state.Spin.TotalPayoutUnits : 0;
        if (saved.RetainedPayoutUnits != retainedPayout)
        {
            throw new ArgumentException(message, nameof(state));
        }
        return configured;
    }

    private static void ValidateFeatureSummary(RoundState state, GambleFeatureState saved, GambleInspection inspected)
    {
        if (saved.AmountUnits != inspected.AmountUnits || saved.IsCompleted != inspected.IsCompleted)
        {
            throw new ArgumentException("The feature summary does not match its private state.", nameof(state));
        }
        if (saved.RetainedPayoutUnits > long.MaxValue - saved.AmountUnits)
        {
            throw new ArgumentException("The round entitlement exceeds integer accounting limits.", nameof(state));
        }
    }

    internal static RoundView Present(GameDefinition game, RoundState state)
    {
        GambleFeatureView? view = null;
        if (state.Feature is { } saved)
        {
            var module = game.GambleFeature!.Module;
            var inspection = Inspect(module, Context(state, saved.InitialAmountUnits, saved.Steps), saved.Data);
            view = new GambleFeatureView(
                module.Type,
                inspection.AmountUnits,
                inspection.IsCompleted,
                inspection.AllowedActions,
                inspection.View.Clone());
        }
        return new RoundView(
            state.RoundId,
            state.Revision,
            state.Phase,
            state.Spin,
            null,
            state.PendingPayoutUnits,
            state.FinalPayoutUnits,
            state.Phase == RoundPhase.Completed ? [] : [RoundActionKind.PlayGamble])
        {
            Feature = view
        };
    }

    private static GambleFeatureState Capture(IGambleModule module, GambleContext context, long retained, JsonElement data)
    {
        var inspection = Inspect(module, context, data);
        if (retained > long.MaxValue - inspection.AmountUnits)
        {
            throw new InvalidOperationException("The round entitlement exceeds integer accounting limits.");
        }
        return new GambleFeatureState(
            module.ConfigurationKey,
            context.InitialAmountUnits,
            retained,
            context.Steps,
            inspection.AmountUnits,
            inspection.IsCompleted,
            data.Clone());
    }

    private static GambleInspection Inspect(IGambleModule module, GambleContext context, JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("A module must supply an object snapshot.", nameof(data));
        }
        var inspection = module.Inspect(context, data);
        const string message = "The module returned inconsistent amounts, actions, or public information.";
        if (inspection is null || inspection.AmountUnits < 0 || inspection.AmountUnits > module.MaximumPayoutUnits)
        {
            throw new ArgumentException(message, nameof(data));
        }
        if (!HasValidActions(inspection.AllowedActions, inspection.IsCompleted))
        {
            throw new ArgumentException(message, nameof(data));
        }
        if (inspection.View.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException(message, nameof(data));
        }
        return inspection;
    }

    private static bool HasValidActions(ImmutableArray<string> actions, bool isCompleted)
    {
        if (actions.IsDefault || actions.Any(action => !IdentityText.IsValid(action)))
        {
            return false;
        }
        if (actions.Distinct(StringComparer.Ordinal).Count() != actions.Length)
        {
            return false;
        }

        // Only completed modules may expose no further actions.
        return isCompleted == actions.IsEmpty;
    }

    private static GambleContext Context(RoundState state, long initialAmount, long steps) =>
        new(RoundEngine.GambleId(state.RoundId), state.Spin.EvaluationId, initialAmount, steps);
}
