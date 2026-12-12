#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>
/// Both playtesting bots play a whole Easy shift through the player's controls without getting stuck
/// or hitting a technical problem. Winning is not required: losing is a valid outcome.
/// Results go to PlaytestResults/smoke.csv. Balancing experiments live in BalancingExperiments.
/// </summary>
[Category("Bots")]
public class BotSmokeTests
{
    private const int Seed = 1;
    private const int TimeoutMs = 10 * 60 * 1000;

    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator SimpleBot_PlaysAWholeEasyShift() => Play(() => new SimpleBotStrategy(), "smoke_simple.csv");

    [UnityTest, Timeout(TimeoutMs)]
    public IEnumerator AdvancedBot_PlaysAWholeEasyShift() => Play(() => new AdvancedBotStrategy(), "smoke_advanced.csv");

    private static IEnumerator Play(System.Func<IBotStrategy> strategy, string file)
    {
        string path = ResultsWriter.Start(file);
        ShiftRecord result = null;
        yield return BotShiftRunner.Run("Easy", strategy, new ExperimentConfig(), Seed, "smoke", "baseline", r => result = r);

        ResultsWriter.Append(path, result);
        Assert.AreNotEqual(BotShiftRunner.TechnicalFailure, result.Outcome, result.DefeatCause);
        Assert.Greater(result.Requests, 0, "patients asked for help");
        Assert.Greater(result.Treated, 0, "the bot treated someone");
        Assert.Greater(result.Distance, 0f, "the bot walked");
    }
}
#endif
