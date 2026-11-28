using Talgha.SlotEngine.Configuration;
using Talgha.SlotEngine.Definitions;
using Talgha.SlotEngine.Randomness;
using Talgha.SlotEngine.Spins;

namespace Talgha.SlotEngine.Samples;

public static class TutorialExample
{
    public static void Run(string packagePath, long? stake = null)
    {
        var game = GamePackageLoader.Load(File.ReadAllText(packagePath));
        EvaluateSpin(game, Console.Out, stake);
    }

    public static SpinEvaluation EvaluateSpin(GameDefinition game, TextWriter output, long? stake = null)
    {
        ISlotEngine engine = new SlotEngine();
        var request = new SpinRequest("tutorial/0", stake ?? game.Bets.AllowedTotalStakeUnits[0]);
        var recording = new RecordingDrawSource(new FixedReelStops(game, new int[game.ReelCount]));
        var result = engine.Evaluate(game, request, recording);
        output.WriteLine($"{result.EvaluationId}: stake={result.StakeUnits}; payout={result.TotalPayoutUnits}; expanded reels={result.ExpandedReels.Length}");

        // The host can persist this JSON together with the package identity and draw transcript.
        string json = SpinResultSerializer.Serialize(result);
        var restored = SpinResultSerializer.Deserialize(json);
        var replay = new ReplayDrawSource(recording.Snapshot());
        var repeated = engine.Evaluate(game, request, replay);
        if (SpinResultSerializer.Serialize(restored) != SpinResultSerializer.Serialize(repeated))
        {
            throw new InvalidOperationException("Tutorial replay differed from the original result.");
        }

        output.WriteLine($"Replay verified: 1 evaluations; {recording.Snapshot().Length} draws.");
        return result;
    }
}
