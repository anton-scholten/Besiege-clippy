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
        Islands();

        Console.WriteLine();
        Console.WriteLine(_failed == 0
            ? "WATCH TESTS PASS (" + _passed + " assertions)"
            : "WATCH TESTS FAILED (" + _failed + " of " + (_passed + _failed) + ")");
        return _failed;
    }

    /// <summary>
    /// The scene-name-to-island rule, and that every island it can name has tips.
    ///
    /// Both ends of every range are checked rather than a level in the middle: the
    /// ranges are contiguous, so an off-by-one moves a boundary level to its
    /// neighbour and nothing else -- exactly the mistake that would otherwise ship,
    /// because it looks right on all fifty levels either side of it.
    /// </summary>
    static void Islands()
    {
        Console.WriteLine("Islands");

        Check(GameContext.IslandFor("1") == ClippyAssistant.Island.Ipsilon, "level 1 is Ipsilon");
        Check(GameContext.IslandFor("15") == ClippyAssistant.Island.Ipsilon, "and 15 is its last");
        Check(GameContext.IslandFor("16") == ClippyAssistant.Island.Tolbrynd, "16 starts Tolbrynd");
        Check(GameContext.IslandFor("34") == ClippyAssistant.Island.Tolbrynd, "and 34 ends it");
        Check(GameContext.IslandFor("35") == ClippyAssistant.Island.Valfross, "35 starts Valfross");
        Check(GameContext.IslandFor("44") == ClippyAssistant.Island.Valfross, "and 44 ends it");
        Check(GameContext.IslandFor("45") == ClippyAssistant.Island.Krolmar, "45 starts Krolmar");
        Check(GameContext.IslandFor("55") == ClippyAssistant.Island.Krolmar, "and 55 ends it");
        Check(GameContext.IslandFor("56") == ClippyAssistant.Island.SplinteredSea, "56 is at sea");
        Check(GameContext.IslandFor("70") == ClippyAssistant.Island.SplinteredSea, "and so is 70");

        Check(GameContext.IslandFor("71 TakeOff") == ClippyAssistant.Island.Space,
              "a space level reads its number past the title");
        Check(GameContext.IslandFor("82 Castle") == ClippyAssistant.Island.Space, "and the last one");

        Check(GameContext.IslandFor("LevelSelect") == ClippyAssistant.Island.Ipsilon,
              "the first level select is Ipsilon's");
        Check(GameContext.IslandFor("LevelSelect2") == ClippyAssistant.Island.Tolbrynd, "the second Tolbrynd's");
        Check(GameContext.IslandFor("LevelSelect3") == ClippyAssistant.Island.Valfross, "the third Valfross's");
        Check(GameContext.IslandFor("LevelSelect4") == ClippyAssistant.Island.Krolmar, "the fourth Krolmar's");
        Check(GameContext.IslandFor("LevelSelectWater") == ClippyAssistant.Island.SplinteredSea,
              "and the water one the sea's");
        Check(GameContext.IslandFor("LevelSelectSpace") == ClippyAssistant.Island.Space, "and space space");

        Check(GameContext.IslandFor("SANDBOX") == ClippyAssistant.Island.Nowhere, "a sandbox is nowhere");
        Check(GameContext.IslandFor("TITLE SCREEN") == ClippyAssistant.Island.Nowhere, "nor is the title screen");
        Check(GameContext.IslandFor("MasterSceneMultiplayer") == ClippyAssistant.Island.Nowhere,
              "nor multiplayer");
        Check(GameContext.IslandFor("") == ClippyAssistant.Island.Nowhere, "nor no scene at all");
        Check(GameContext.IslandFor(null) == ClippyAssistant.Island.Nowhere, "nor nothing at all");

        Check(GameContext.PoolForIsland(ClippyAssistant.Island.Nowhere) == null,
              "nowhere has no pool to ask for");

        IslandPools();
    }

    /// <summary>Every island the rule can name has a section in islands.txt.</summary>
    static void IslandPools()
    {
        if (TipsDir == null)
        {
            return;
        }

        TipLibrary library = new TipLibrary();
        library.ParseFile("islands.txt",
            System.IO.File.ReadAllText(System.IO.Path.Combine(TipsDir, "islands.txt")));

        for (int island = ClippyAssistant.Island.Ipsilon; island <= ClippyAssistant.Island.Space; island++)
        {
            string pool = GameContext.PoolForIsland(island);
            Check(pool != null && library.HasPool(pool),
                  "island " + island + " has tips (" + (pool ?? "no pool") + ")");
        }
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
