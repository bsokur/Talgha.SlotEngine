using System.Diagnostics.CodeAnalysis;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Rounds;

namespace Talgha.SlotEngine.Configuration;

/// <summary>
/// Named construction settings for an immutable <see cref="GameDefinition"/>.
/// <see cref="Build"/> captures the supplied collections and validates the complete composition.
/// The builder and its policy group are not retained by the resulting definition.
/// </summary>
public sealed class GameDefinitionBuilder
{
    public GameDefinitionBuilder()
    {
    }

    /// <summary>Copies an existing definition's data and policy selections for an explicit variation.</summary>
    [SetsRequiredMembers]
    public GameDefinitionBuilder(GameDefinition game)
    {
        ArgumentNullException.ThrowIfNull(game);
        GameId = game.GameId;
        MathVersion = game.MathVersion;
        VisibleRows = game.VisibleRows;
        Symbols = game.Symbols;
        Reels = game.Reels;
        Paylines = game.Paylines;
        Paytable = game.Paytable;
        Bets = game.Bets;
        GambleRules = game.GambleRules;
        GambleFeature = game.GambleFeature;
        RoundRules = game.RoundRules;
        Policies = new GamePolicies
        {
            GridGenerator = game.GridGenerator,
            Wins = game.Wins,
            Scatters = game.Scatters,
            WinLimit = game.WinLimit,
            ExpandingWilds = game.ExpandingWilds
        };
    }

    public required string GameId { get; init; }
    public required string MathVersion { get; init; }
    public required int VisibleRows { get; init; }
    public required IEnumerable<SymbolId> Symbols { get; init; }
    public required IEnumerable<ReelStrip> Reels { get; init; }
    public required IEnumerable<Payline> Paylines { get; init; }
    public required IEnumerable<PaytableEntry> Paytable { get; init; }
    public required BetDefinition Bets { get; init; }
    public GambleRules? GambleRules { get; init; }
    public GambleFeature? GambleFeature { get; init; }
    /// <summary>Optional complete-round rules. Omission retains the standalone calculator configuration.</summary>
    public RoundRules? RoundRules { get; init; }
    public GamePolicies Policies { get; init; } = new();

    public GameDefinition Build() => new(this);
}
