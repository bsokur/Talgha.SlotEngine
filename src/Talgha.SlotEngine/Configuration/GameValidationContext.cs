using System.Collections.Immutable;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Gambles;
using Talgha.SlotEngine.Gambles.Configuration;
using Talgha.SlotEngine.Grid;
using Talgha.SlotEngine.Limits;
using Talgha.SlotEngine.Rounds;
using Talgha.SlotEngine.Scatters;
using Talgha.SlotEngine.Wilds;
using Talgha.SlotEngine.Wins;

namespace Talgha.SlotEngine.Configuration;

/// <summary>
/// Read-only rule view for <see cref="IGameRulesValidator"/>. It exposes the captured definition
/// data and resolved policies, without exposing spin execution or partially compiled payout limits.
/// </summary>
public sealed class GameValidationContext
{
    private readonly GameDefinition _game;

    internal GameValidationContext(GameDefinition game) => _game = game;

    public string GameId => _game.GameId;
    public string MathVersion => _game.MathVersion;
    public int VisibleRows => _game.VisibleRows;
    public int ReelCount => _game.ReelCount;
    public ImmutableArray<SymbolId> Symbols => _game.Symbols;
    public ImmutableArray<ReelStrip> Reels => _game.Reels;
    public ImmutableArray<Payline> Paylines => _game.Paylines;
    public ImmutableArray<PaytableEntry> Paytable => _game.Paytable;
    public ImmutableArray<SymbolId> PayingSymbols => _game.PayingSymbols;
    public BetDefinition Bets => _game.Bets;
    public GambleRules? GambleRules => _game.GambleRules;
    public GambleFeature? GambleFeature => _game.GambleFeature;
    public RoundRules? RoundRules => _game.RoundRules;
    public IGridGenerator GridGenerator => _game.GridGenerator;
    public IWinEvaluator Wins => _game.Wins;
    public IScatterEvaluator Scatters => _game.Scatters;
    public IWinLimitPolicy WinLimit => _game.WinLimit;
    public ExpandingWildPolicy? ExpandingWilds => _game.ExpandingWilds;

    public bool HasSymbol(SymbolId symbol) => _game.HasSymbol(symbol);

    // Preserve explicit legacy overrides; the default interface forwards to ValidateRules.
    internal void ValidateComponent(IGameComponent component) => component.Validate(_game);
}
