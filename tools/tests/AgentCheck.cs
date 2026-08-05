using System;
using System.Collections.Generic;
using System.IO;
using ClippyAssistant;

public class AgentCheck {
    public static void Main(string[] args) {
        int bad = 0;
        foreach (string dir in Directory.GetDirectories(args[0])) {
            string file = Path.Combine(dir, "agent.js");
            if (!File.Exists(file)) continue;
            string name = Path.GetFileName(dir);

            string err;
            object root = Json.Parse(Json.StripJsWrapper(File.ReadAllText(file)), out err);
            if (root == null) { Console.WriteLine("  {0,-8} PARSE FAILED: {1}", name, err); bad++; continue; }

            var anims = Json.AsObject(Json.Member(root, "animations"));
            var fs = Json.AsArray(Json.Member(root, "framesize"));
            int overlays = Json.Int(Json.Member(root, "overlayCount"), -1);
            int frames = 0, branchy = 0, exits = 0, sounds = 0, maxOverlay = 0;
            foreach (var a in anims) {
                var fl = Json.AsArray(Json.Member(a.Value, "frames"));
                if (fl == null) continue;
                foreach (var f in fl) {
                    frames++;
                    if (Json.Member(f, "sound") != null) sounds++;
                    if (Json.Member(f, "exitBranch") != null) exits++;
                    var br = Json.AsArray(Json.Member(Json.Member(f, "branching"), "branches"));
                    if (br != null && br.Count > 0) branchy++;
                    var imgs = Json.AsArray(Json.Member(f, "images"));
                    if (imgs != null && imgs.Count > maxOverlay) maxOverlay = imgs.Count;
                }
            }
            bool ok = anims != null && anims.Count > 0 && fs != null && fs.Count >= 2 && frames > 0;
            if (!ok) bad++;
            Console.WriteLine("  {0,-8} {1,3} anims {2,5} frames  branching:{3,4}  exitBranch:{4,3}  sound:{5,4}  frame {6}x{7}  overlays {8} (max used {9}) {10}",
                name, anims.Count, frames, branchy, exits, sounds,
                Json.Int(fs[0],0), Json.Int(fs[1],0), overlays, maxOverlay, ok ? "" : " <-- PROBLEM");
        }
        Console.WriteLine(bad == 0 ? "\nAll agents parsed cleanly." : "\n" + bad + " agent(s) failed.");
        Environment.Exit(bad == 0 ? 0 : 1);
    }
}
