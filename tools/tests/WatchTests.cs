using System;
using ClippyAssistant;

/// <summary>
/// Tests for LevelWatch's scene rule.
///
/// Most of what LevelWatch does cannot run outside the game -- it reads the live
/// machine, the god tool flags and the time slider. The rule that decides whether
/// the player is on a campaign level can, and it is the piece most likely to be
/// wrong, because it is a heuristic over scene names rather than something the
/// game states outright. The names below are Besiege's own, from the scene list
/// in Besiege_Data/globalgamemanagers: campaign levels live in Scenes/LEVELS and
/// are numbered, everything else is named in words.
/// </summary>
static class WatchTests
{
    /// <summary>The repository's Tips folder, or null to skip the tip-file checks.</summary>
    public static string TipsDir;

    /// <summary>
    /// Every event pool the new watchers can raise. LevelWatch keeps the same list
    /// in ToolEvents; a name here with no section in events.txt is a trigger that
    /// silently does nothing, which is not the sort of thing that shows up in game.
    /// </summary>
    static readonly string[] PolledEvents =
    {
        "godtool.pyro", "godtool.grab", "godtool.invincible", "godtool.ammo",
        "godtool.fuel", "godtool.zerog", "godtool.cannonballs", "godtool.nofire",
        "godtool.explode", "godtool.nobounds", "time.slow", "level.long"
    };

    static int _passed;
    static int _failed;

    static void Check(bool condition, string what)
    {
        if (condition) { _passed++; Console.WriteLine("  PASS  " + what); }
        else { _failed++; Console.WriteLine("  FAIL  " + what); }
    }

    public static int Run()
    {
        Console.WriteLine("Campaign levels");

        Check(LevelWatch.IsCampaignLevel("1"), "the first level counts");
        Check(LevelWatch.IsCampaignLevel("70"), "and the last of the numbered ones");
        Check(LevelWatch.IsCampaignLevel("71 TakeOff"), "a space level counts");
        Check(LevelWatch.IsCampaignLevel("82 Castle"), "and the last of those");

        Check(!LevelWatch.IsCampaignLevel("SANDBOX"), "a sandbox does not");
        Check(!LevelWatch.IsCampaignLevel("BARREN EXPANSE"), "nor a named sandbox");
        Check(!LevelWatch.IsCampaignLevel("LONE ORB"), "nor the space one");
        Check(!LevelWatch.IsCampaignLevel("TITLE SCREEN"), "nor the title screen");
        Check(!LevelWatch.IsCampaignLevel("LevelSelect2"), "nor a level select, digit or not");
        Check(!LevelWatch.IsCampaignLevel("MasterSceneMultiplayer"), "nor multiplayer");

        Check(!LevelWatch.IsCampaignLevel(""), "no scene is not a campaign level");
        Check(!LevelWatch.IsCampaignLevel(null), "and neither is nothing at all");

        EventPools();

        Console.WriteLine();
        Console.WriteLine(_failed == 0
            ? "WATCH TESTS PASS (" + _passed + " assertions)"
            : "WATCH TESTS FAILED (" + _failed + " of " + (_passed + _failed) + ")");
        return _failed;
    }

    /// <summary>Every polled event has somewhere to draw a tip from.</summary>
    static void EventPools()
    {
        if (TipsDir == null)
        {
            return;
        }

        Console.WriteLine("Event pools");
        TipLibrary library = new TipLibrary();
        library.ParseFile("events.txt",
            System.IO.File.ReadAllText(System.IO.Path.Combine(TipsDir, "events.txt")));

        for (int i = 0; i < PolledEvents.Length; i++)
        {
            Check(library.HasPool(PolledEvents[i]), PolledEvents[i] + " has tips");
        }
    }
}
