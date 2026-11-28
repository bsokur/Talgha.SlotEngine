using System.Text.Json.Serialization;
using System.Text.Json;
using Talgha.SlotEngine.Gambles.Modules;

namespace Talgha.SlotEngine.Rounds;

/// <summary>Typed gameplay decisions. Request identity, authorization, and payment are outside this contract.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(RoundAction.Start), "start")]
[JsonDerivedType(typeof(RoundAction.Deal), "deal")]
[JsonDerivedType(typeof(RoundAction.Pick), "pick")]
[JsonDerivedType(typeof(RoundAction.Collect), "collect")]
[JsonDerivedType(typeof(RoundAction.PlayGamble), "gamble")]
public abstract record RoundAction
{
    private protected RoundAction() { }

    /// <summary>Starts a new round, using a host-assigned unique ID and an already authorized stake.</summary>
    public sealed record Start(string RoundId, long StakeUnits) : RoundAction;
    public sealed record Deal : RoundAction;
    public sealed record Pick(int CardIndex) : RoundAction;
    public sealed record Collect : RoundAction;

    /// <summary>Action encoded by the configured module. Unknown payloads are rejected by that module before draws.</summary>
    public sealed record PlayGamble(JsonElement Action) : RoundAction
    {
        public static PlayGamble From<T>(T action) => new(GambleJson.Serialize(action));
    }
}
