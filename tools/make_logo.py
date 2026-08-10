#!/usr/bin/env python3
"""Builds the Workshop logo from a fetched agent's own animation.

    python3 tools/make_logo.py                       # Clippy, GetAttention
    python3 tools/make_logo.py --agent Merlin --animation Idle1_1
    python3 tools/make_logo.py --scale 3 --list

Reads Clippy/Characters/<agent>/{agent.js,map.png} -- which tools/fetch_agents.py
puts there, on this machine only -- and writes two files into Clippy/Resources:

    icon.png            256px still  -- Mod.xml's <Icon>, the mods-menu logo
    thumb.png           512px still  -- Mod.xml's <WorkshopThumbnail>
    workshop.gif        the animation, at its authored durations, transparent
                        where the sheet is transparent, looping forever

These are the mod's real icons: this tool owns them, and
generate_character_art.py no longer writes them.

The GIF cannot be the <WorkshopThumbnail>. That element resolves to a <Texture>
resource, which the mod loader hands to Unity, and Unity decodes PNG and JPG only
-- a GIF loads as nothing. Steam does accept a GIF as an item's preview image
(1 MB limit), so upload it on the Workshop page itself; thumb.png is the still
that the game and the manifest use.

The artwork is Microsoft's Office Assistant, arranged by this script from the
sheet tools/fetch_agents.py downloads. It ships by an explicit decision of this
repository's owner; the rest of the fetched agent art stays out of git as before.
"""

import argparse
import json
import os
import sys

try:
    from PIL import Image, ImageDraw, ImageFilter
except ImportError:
    sys.exit("This needs Pillow: pip install --user Pillow")

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CHARACTERS = os.path.join(REPO, "Clippy", "Characters")
RESOURCES = os.path.join(REPO, "Clippy", "Resources")
OUT = os.path.join(RESOURCES, "workshop.gif")

# Matching the shipped icon.png, so a swapped icon still looks like this mod:
# same parchment, same rounded border, same inset. From generate_character_art.py.
ICON_BG = (246, 238, 205, 255)
ICON_EDGE = (120, 106, 74, 255)

# GIF keeps one palette entry for "see through", so a pixel is either fully
# transparent or fully opaque. The agent sheets are hard-edged apart from a
# little antialiasing, so the cut goes at half alpha.
ALPHA_CUT = 128
TRANSPARENT_INDEX = 255


def load_agent(agent):
    folder = os.path.join(CHARACTERS, agent)
    data = os.path.join(folder, "agent.js")
    sheet = os.path.join(folder, "map.png")
    for path in (data, sheet):
        if not os.path.exists(path):
            sys.exit("No %s.\nRun tools/fetch_agents.py %s first -- agent art is not "
                     "in this repository." % (os.path.relpath(path, REPO), agent))

    text = open(data, encoding="utf-8").read()
    start, end = text.find("{"), text.rfind("}")
    if start < 0 or end < 0:
        sys.exit("Could not find the JSON object in %s" % data)
    return json.loads(text[start:end + 1]), Image.open(sheet).convert("RGBA")


def frames_of(spec, sheet, name, scale):
    """One animation's frames as RGBA images, with their durations in ms."""
    animations = spec.get("animations", {})
    if name not in animations:
        sys.exit("%s has no animation %r. Try --list." % (agent_name, name))

    width, height = spec.get("framesize", [124, 93])
    out = []
    for frame in animations[name]["frames"]:
        images = frame.get("images") or []
        if not images:
            # A soundless, imageless frame is a pause. Hold the last picture.
            if out:
                out.append((out[-1][0], frame.get("duration", 100)))
            continue
        # Overlays are stacked in order, first at the bottom.
        canvas = Image.new("RGBA", (width, height), (0, 0, 0, 0))
        for x, y in images:
            canvas.alpha_composite(sheet.crop((x, y, x + width, y + height)))
        if scale != 1:
            canvas = canvas.resize((width * scale, height * scale), Image.LANCZOS)
        out.append((canvas, frame.get("duration", 100)))
    return out


def quantise(frames):
    """RGBA frames to paletted ones sharing a palette, index 255 transparent.

    One palette for the whole animation rather than one per frame: a per-frame
    palette makes the colours shift very slightly as it plays, which on a face
    reads as a flicker.
    """
    flat = Image.new("RGB", (sum(f.width for f, _ in frames), frames[0][1] and frames[0][0].height))
    x = 0
    for image, _ in frames:
        flat.paste(image.convert("RGB"), (x, 0))
        x += image.width
    # 255 colours, leaving the last index for transparency.
    palette = flat.quantize(colors=TRANSPARENT_INDEX, method=Image.MEDIANCUT)

    out = []
    for image, duration in frames:
        paletted = image.convert("RGB").quantize(palette=palette, dither=Image.NONE)
        mask = image.getchannel("A").point(lambda a: 255 if a < ALPHA_CUT else 0)
        paletted.paste(TRANSPARENT_INDEX, mask)
        out.append((paletted, duration))
    return out


def write_icon(frames, name, size):
    """A still icon from the liveliest frame of the animation.

    The frame with the most ink in it, which for a "look at me" animation is the
    one with the eyes and brows at full stretch -- the pose the animation exists
    to reach, and the one worth freezing.
    """
    hero = max((f for f, _ in frames), key=lambda f: sum(f.getchannel("A").getdata()))

    # Trim to what is actually drawn before scaling, or the framing is decided by
    # however much empty sheet the author left around the character.
    box = hero.getchannel("A").point(lambda a: 255 if a >= ALPHA_CUT else 0).getbbox()
    if box:
        hero = hero.crop(box)
    side = max(hero.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.alpha_composite(hero, ((side - hero.width) // 2, (side - hero.height) // 2))

    inner = int(size * 0.80)
    art = square.resize((inner, inner), Image.LANCZOS)
    at = (size - inner) // 2

    icon = Image.new("RGBA", (size, size), ICON_BG)
    ImageDraw.Draw(icon).rounded_rectangle(
        [2, 2, size - 3, size - 3], radius=int(size * 0.08),
        outline=ICON_EDGE, width=max(2, size // 96))

    # The same soft drop shadow, so the wire reads against the light parchment.
    shadow = Image.new("RGBA", art.size, (0, 0, 0, 0))
    shadow.putalpha(art.getchannel("A").point(lambda v: int(v * 0.32)))
    shadow = shadow.filter(ImageFilter.GaussianBlur(size / 90.0))
    icon.paste(shadow, (at + int(size * 0.02), at + int(size * 0.03)), shadow)
    icon.alpha_composite(art, (at, at))

    icon.save(os.path.join(RESOURCES, name))
    return os.path.join(RESOURCES, name)


def main():
    global agent_name
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--agent", default="Clippy")
    parser.add_argument("--animation", default="GetAttention")
    parser.add_argument("--scale", type=int, default=2,
                        help="whole-number upscale; the sheets are only 124x93 (default 2)")
    parser.add_argument("--out", default=OUT)
    parser.add_argument("--list", action="store_true", help="list the agent's animations and exit")
    args = parser.parse_args()

    agent_name = args.agent
    spec, sheet = load_agent(args.agent)

    if args.list:
        for name in sorted(spec.get("animations", {})):
            count = len(spec["animations"][name]["frames"])
            total = sum(f.get("duration", 0) for f in spec["animations"][name]["frames"])
            print("%-28s %3d frames  %5d ms" % (name, count, total))
        return

    frames = frames_of(spec, sheet, args.animation, max(1, args.scale))
    if not frames:
        sys.exit("%s/%s has no drawable frames." % (args.agent, args.animation))

    paletted = quantise(frames)
    first, durations = paletted[0][0], [d for _, d in paletted]

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    first.save(args.out, save_all=True,
               append_images=[image for image, _ in paletted[1:]],
               duration=durations,
               loop=0,                      # 0 means forever
               transparency=TRANSPARENT_INDEX,
               disposal=2,                  # clear to transparent between frames
               optimize=False)              # optimising drops the shared palette

    size = os.path.getsize(args.out)
    print("%s\n  %s/%s, %d frames, %d ms, %dx%d, %.0f KB%s"
          % (os.path.relpath(args.out, REPO), args.agent, args.animation, len(paletted),
             sum(durations), first.width, first.height, size / 1024.0,
             "" if size < 1024 * 1024 else "  -- over Steam's 1 MB preview limit"))

    for name, side in (("icon.png", 256), ("thumb.png", 512)):
        written = write_icon(frames, name, side)
        print("%s\n  %dx%d still, from the animation's fullest frame"
              % (os.path.relpath(written, REPO), side, side))


if __name__ == "__main__":
    main()
