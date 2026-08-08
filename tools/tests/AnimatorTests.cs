using System;
using System.Collections.Generic;
using ClippyAssistant;

public class AnimTest {
    static int fails = 0;
    static void Check(string what, bool ok) {
        Console.WriteLine((ok ? "  PASS  " : "  FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Main(string[] args) {
        // Optional: the repository's Tips folder, so the tip files themselves can
        // be checked against the pools the code raises. run-tests.sh passes it.
        WatchTests.TipsDir = args.Length > 0 ? args[0] : null;

        // A synthetic agent in clippy.js shape (not Microsoft data): frame 1 always
        // branches back to frame 1 (weight 100) and declares an exit branch to 2.
        string agent = @"clippy.ready('Test', {
            overlayCount: 1,
            framesize: [124, 93],
            animations: {
                Idle: { useExitBranching: true, frames: [
                    { duration: 100, images: [[0,0]] },
                    { duration: 100, images: [[124,0]], exitBranch: 2,
                      branching: { branches: [ { frameIndex: 1, weight: 100 } ] } },
                    { duration: 100, images: [[248,0]] }
                ]},
                Wave: { frames: [
                    { duration: 50, images: [[0,93]] },
                    { duration: 50, images: [[124,93]] }
                ]}
            }
        });";

        string err;
        object root = Json.Parse(Json.StripJsWrapper(agent), out err);
        Check("agent JSON parses (" + (err ?? "no error") + ")", root != null);
        Check("overlayCount read", Json.Int(Json.Member(root, "overlayCount"), -1) == 1);
        List<object> fs = Json.AsArray(Json.Member(root, "framesize"));
        Check("framesize read", fs != null && Json.Int(fs[0], 0) == 124 && Json.Int(fs[1], 0) == 93);
        Dictionary<string, object> anims = Json.AsObject(Json.Member(root, "animations"));
        Check("two animations found", anims != null && anims.Count == 2);
        Check("useExitBranching read",
              Json.Bool(Json.Member(Json.Member(anims["Idle"], "useExitBranching"), null) ?? Json.Member(anims["Idle"], "useExitBranching"), false));

        // --- Animator: weighted branching should hold on the looping frame -------
        AnimationClip idle = new AnimationClip();
        idle.Name = "Idle"; idle.UseExitBranching = true;
        AnimationFrame f0 = new AnimationFrame(); f0.Duration = 0.1f;
        AnimationFrame f1 = new AnimationFrame(); f1.Duration = 0.1f; f1.ExitBranch = 2;
        f1.BranchFrames = new int[] { 1 }; f1.BranchWeights = new int[] { 100 };
        AnimationFrame f2 = new AnimationFrame(); f2.Duration = 0.1f;
        idle.Frames = new AnimationFrame[] { f0, f1, f2 };

        Animator a = new Animator();
        a.Play(idle);
        Check("starts on frame 0", a.Current == f0);
        a.Update(0.1f);
        Check("advances to frame 1", a.Current == f1);
        for (int i = 0; i < 30; i++) a.Update(0.1f);
        Check("weight-100 branch keeps it on frame 1", a.Current == f1);
        Check("not finished while branching", !a.Finished);

        a.RequestExit();
        a.Update(0.1f);
        Check("exit branch jumps to frame 2", a.Current == f2);
        a.Update(0.1f);
        Check("finishes after exit branch", a.Finished);

        // --- Animator: plain sequential clip ------------------------------------
        AnimationClip wave = new AnimationClip();
        AnimationFrame w0 = new AnimationFrame(); w0.Duration = 0.05f;
        AnimationFrame w1 = new AnimationFrame(); w1.Duration = 0.05f;
        wave.Frames = new AnimationFrame[] { w0, w1 };
        Animator b = new Animator();
        b.Play(wave);
        Check("sequential: frame 0", b.Current == w0);
        b.Update(0.05f);
        Check("sequential: frame 1", b.Current == w1);
        b.Update(0.05f);
        Check("sequential clip finishes", b.Finished);

        // --- long dt must not stall a fast clip ---------------------------------
        Animator c = new Animator();
        c.Play(wave);
        c.Update(1.0f);
        Check("one long frame consumes many short frames", c.Finished);

        // --- an animation that waits must not wait on a blank frame -------------
        // Agents end nearly every animation with an empty frame of zero duration: an
        // end marker, not a picture. Waiting on it is what made Bonzi and Peedy
        // disappear, so the frame before it must stay on screen.
        AnimationClip held = new AnimationClip();
        held.UseExitBranching = true;
        AnimationFrame i0 = new AnimationFrame();
        i0.Duration = 0.1f;
        i0.Overlays = new UnityEngine.Rect[] { new UnityEngine.Rect(0f, 0f, 0.1f, 0.1f) };
        AnimationFrame i1 = new AnimationFrame();
        i1.Duration = 0.1f;
        i1.Overlays = new UnityEngine.Rect[] { new UnityEngine.Rect(0.1f, 0f, 0.1f, 0.1f) };
        i1.ExitBranch = 2;
        AnimationFrame blank = new AnimationFrame();       // no overlays, no duration
        blank.Duration = 0f;
        held.Frames = new AnimationFrame[] { i0, i1, blank };

        Animator e = new Animator();
        e.Play(held);
        e.Update(0.1f);
        Check("waiting: reached the last visible frame", e.Current == i1);
        e.Update(0.1f);
        Check("waiting: holds rather than finishing", e.Waiting && !e.Finished);
        Check("waiting: still showing something", e.Current == i1);
        Check("waiting: never shows the blank end frame", e.Current != blank);
        for (int i = 0; i < 20; i++) e.Update(0.1f);
        Check("waiting: stays visible however long it waits", e.Current == i1);
        e.RequestExit();
        e.Update(0.1f);
        Check("exit from the wait uses the visible frame's branch", e.Current == blank);
        Check("and then the clip is done", e.Finished);

        // --- looping grid clip never finishes -----------------------------------
        AnimationClip grid = new AnimationClip();
        grid.Loop = true;
        grid.Frames = new AnimationFrame[] { w0, w1 };
        Animator d = new Animator();
        d.Play(grid);
        for (int i = 0; i < 50; i++) d.Update(0.05f);
        Check("looping clip keeps running", !d.Finished);

        // --- the frame picker's range and the pack's named animations -----------
        // The options panel offers a frame number per animation. A blank end frame
        // draws nothing, so offering it would be a number that visibly does nothing.
        Check("frame picker stops before a blank end frame", held.DrawnFrameCount == 2);
        Check("and covers a clip that has no blank frames", grid.DrawnFrameCount == 2);
        AnimationClip empty = new AnimationClip();
        empty.Frames = new AnimationFrame[] { blank };
        Check("a clip that draws nothing at all reports its own length",
              empty.DrawnFrameCount == 1);

        held.Name = "Idle";
        grid.Name = "Wave";
        CharacterPack pack = new CharacterPack();
        pack.RegisterNamed(grid);
        pack.RegisterNamed(held);
        Check("named animations are listed", pack.AnimationNames.Count == 2);
        Check("in alphabetical order, not the order they loaded",
              pack.AnimationNames[0] == "Idle" && pack.AnimationNames[1] == "Wave");
        Check("and can be asked for by name", pack.GetByName("Wave") == grid);
        Check("case does not matter, so a hand-edited setting still finds one",
              pack.GetByName("wave") == grid);
        Check("a name the pack does not have is null", pack.GetByName("Nope") == null);

        AnimationClip clash = new AnimationClip();
        clash.Name = "Wave";
        clash.Frames = new AnimationFrame[] { w0 };
        pack.RegisterNamed(clash);
        Check("a duplicate name does not appear twice", pack.AnimationNames.Count == 2);
        pack.RegisterNamed(empty);
        Check("a clip with no name is not offered", pack.AnimationNames.Count == 2);

        // --- sound keys ---------------------------------------------------------
        // A frame naming several sounds picks one of them, which is how a pack
        // built from the game's own audio says the same thing four ways.
        Check("a plain sound key is itself",
              CharacterPack.PickSoundKey("bleet1") == "bleet1");
        Check("no key stays no key", CharacterPack.PickSoundKey(null) == null);
        Check("spacing around a choice is not part of its name",
              CharacterPack.PickSoundKey(" oof1 | oof1 ") == "oof1");

        Dictionary<string, int> drawn = new Dictionary<string, int>();
        for (int i = 0; i < 400; i++)
        {
            string picked = CharacterPack.PickSoundKey("a|b|c");
            drawn[picked] = drawn.ContainsKey(picked) ? drawn[picked] + 1 : 1;
        }
        Check("every choice comes up", drawn.Count == 3);
        Check("and nothing else does",
              drawn.ContainsKey("a") && drawn.ContainsKey("b") && drawn.ContainsKey("c"));

        Console.WriteLine();
        fails += TopicTests.Run();

        Console.WriteLine();
        fails += KeyMarkupTests.Run();

        Console.WriteLine();
        fails += WatchTests.Run();

        Console.WriteLine(fails == 0 ? "\nALL PASS" : "\n" + fails + " FAILURE(S)");
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
