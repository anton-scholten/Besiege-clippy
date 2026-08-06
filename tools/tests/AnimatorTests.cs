using System;
using System.Collections.Generic;
using ClippyAssistant;

public class AnimTest {
    static int fails = 0;
    static void Check(string what, bool ok) {
        Console.WriteLine((ok ? "  PASS  " : "  FAIL  ") + what);
        if (!ok) fails++;
    }

    public static void Main() {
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

        // --- looping grid clip never finishes -----------------------------------
        AnimationClip grid = new AnimationClip();
        grid.Loop = true;
        grid.Frames = new AnimationFrame[] { w0, w1 };
        Animator d = new Animator();
        d.Play(grid);
        for (int i = 0; i < 50; i++) d.Update(0.05f);
        Check("looping clip keeps running", !d.Finished);

        Console.WriteLine();
        fails += TopicTests.Run();

        Console.WriteLine();
        fails += KeyMarkupTests.Run();

        Console.WriteLine(fails == 0 ? "\nALL PASS" : "\n" + fails + " FAILURE(S)");
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
