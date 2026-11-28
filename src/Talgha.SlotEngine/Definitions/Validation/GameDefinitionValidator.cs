namespace Talgha.SlotEngine.Definitions.Validation;

internal static class GameDefinitionValidator
{
    public static void Validate(GameDefinition game)
    {
        ValidateIdentity(game);
        ValidateVisibleRows(game);
        ValidateSymbols(game);
        ValidateCollectionShape(game);
        ValidateReels(game);
        ValidatePaylines(game);
        ValidatePaytable(game);
    }

    private static void ValidateIdentity(GameDefinition game)
    {
        if (string.IsNullOrWhiteSpace(game.GameId))
        {
            Invalid("gameId", "is required");
        }

        if (string.IsNullOrWhiteSpace(game.MathVersion))
        {
            Invalid("mathVersion", "is required");
        }
    }

    private static void ValidateVisibleRows(GameDefinition game)
    {
        if (game.VisibleRows <= 0)
        {
            Invalid("visibleRows", "must be positive");
        }
    }

    private static void ValidateSymbols(GameDefinition game)
    {
        if (game.Symbols.IsEmpty || game.Symbols.Any(s => s.Value < 0))
        {
            Invalid("symbols", "must contain non-negative IDs");
        }

        if (game.Symbols.Distinct().Count() != game.Symbols.Length)
        {
            Invalid("symbols", "contains duplicate IDs");
        }
    }

    private static void ValidateCollectionShape(GameDefinition game)
    {
        if (game.Reels.IsEmpty || game.Reels.Any(r => r is null))
        {
            Invalid("reels", "must contain non-null reels");
        }

        if (game.Paylines.Any(p => p is null))
        {
            Invalid("paylines", "must not contain null paylines");
        }

        if (game.Paytable.Any(p => p is null))
        {
            Invalid("paytable", "must not contain null entries");
        }

        if ((long)game.ReelCount * game.VisibleRows > int.MaxValue)
        {
            Invalid("visibleRows", "grid dimensions exceed indexing capacity");
        }
    }

    private static void ValidateReels(GameDefinition game)
    {
        for (int r = 0; r < game.ReelCount; r++)
        {
            if (game.Reels[r].Symbols.Any(s => !game.HasSymbol(s)))
            {
                Invalid($"reels[{r}]", "contains an undeclared symbol");
            }
        }
    }

    private static void ValidatePaylines(GameDefinition game)
    {
        var ids = new HashSet<int>();
        var paths = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < game.Paylines.Length; index++)
        {
            var line = game.Paylines[index];
            if (!ids.Add(line.Id))
            {
                Invalid($"paylines[{index}].id", $"duplicates line ID {line.Id}");
            }

            if (line.Rows.Length != game.ReelCount || line.Rows.Any(row => row >= game.VisibleRows))
            {
                Invalid($"paylines[{index}].rows", $"must select a valid row on every reel for line {line.Id}");
            }

            if (!paths.Add(string.Join(",", line.Rows)))
            {
                Invalid($"paylines[{index}].rows", "duplicates an existing path");
            }
        }
    }

    private static void ValidatePaytable(GameDefinition game)
    {
        ValidatePaytableEntries(game);
        ValidateMultiplierProgression(game);
    }

    private static void ValidatePaytableEntries(GameDefinition game)
    {
        var keys = new HashSet<(SymbolId, int)>();
        foreach (var award in game.Paytable)
        {
            if (!game.HasSymbol(award.Symbol) || award.MatchCount > game.ReelCount)
            {
                Invalid("paytable", "contains an unknown symbol or impossible match length");
            }

            if (!keys.Add((award.Symbol, award.MatchCount)))
            {
                Invalid("paytable", "contains duplicate symbol/length entries");
            }
        }
    }

    private static void ValidateMultiplierProgression(GameDefinition game)
    {
        foreach (var group in game.Paytable.GroupBy(p => p.Symbol))
        {
            long previous = 0;
            foreach (var award in group.OrderBy(p => p.MatchCount))
            {
                if (award.Multiplier < previous)
                {
                    Invalid("paytable", "multipliers must not decrease as matches get longer");
                }

                previous = award.Multiplier;
            }
        }
    }

    private static void Invalid(string path, string message) =>
        throw new ArgumentException($"Invalid game definition: {path} {message}.", path);
}
