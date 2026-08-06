#!/usr/bin/env python3
"""Generate the default 'Clippo' character pack for the Besiege assistant mod.

Everything here is drawn procedurally with PIL -- the character is an original
bent-wire paperclip design, not a Microsoft asset. Run this to regenerate the
sprite sheets, the speech-bubble skin and the mod icons:

    python3 tools/generate_character_art.py

Output goes to ClippyAssistant/Characters/Clippo/ and ClippyAssistant/Resources/.

To build a different character pack, either copy this script and change the
drawing routines, or ignore it entirely and hand-draw sprite sheets that match
the layout described in ClippyAssistant/Characters/README.md.
"""

import math
import os

from PIL import Image, ImageDraw, ImageFilter

# ---------------------------------------------------------------------------
# Output layout
# ---------------------------------------------------------------------------

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
PACK_DIR = os.path.join(ROOT, "ClippyAssistant", "Characters", "Clippo")
RES_DIR = os.path.join(ROOT, "ClippyAssistant", "Resources")

CELL = 128          # final pixel size of one animation frame
SS = 4              # supersampling factor used while drawing
COLS = 6            # sprite sheet columns

# Normalised-space -> supersampled-pixel mapping.
# Sized so that the tallest poses (greet/idea stretch, plus sparkles) still fit
# inside the cell with a little margin.
UNIT = 35 * SS      # pixels per 1.0 of normalised space
CX = (CELL * SS) / 2.0
CY = (CELL * SS) * 0.60

# ---------------------------------------------------------------------------
# Palette
# ---------------------------------------------------------------------------

WIRE_DARK = (58, 64, 78, 255)        # outline / shadow of the wire
WIRE_MID = (176, 186, 202, 255)      # body of the wire
WIRE_LIGHT = (246, 249, 255, 210)    # specular highlight along the wire
EYE_WHITE = (252, 253, 255, 255)
EYE_LINE = (58, 64, 78, 255)
PUPIL = (38, 42, 52, 255)
SPARK = (255, 214, 92, 255)

BUBBLE_FILL = (252, 252, 246, 250)
BUBBLE_EDGE = (58, 64, 78, 255)
BUTTON_FILL = (236, 238, 232, 255)
BUTTON_HOVER = (255, 236, 168, 255)


# ---------------------------------------------------------------------------
# Geometry helpers
# ---------------------------------------------------------------------------

def arc_points(cx, cy, radius, a0, a1, steps=28):
    """Sample an arc in normalised space. Angles in degrees, CCW."""
    pts = []
    for i in range(steps + 1):
        a = math.radians(a0 + (a1 - a0) * i / float(steps))
        pts.append((cx + radius * math.cos(a), cy + radius * math.sin(a)))
    return pts


def line_points(p0, p1, steps=10):
    return [(p0[0] + (p1[0] - p0[0]) * i / float(steps),
             p0[1] + (p1[1] - p0[1]) * i / float(steps))
            for i in range(steps + 1)]


def paperclip_path():
    """A single continuous wire bent into the classic paperclip shape.

    Four vertical arms joined by three half-turns, sampled densely so the
    per-frame deformations below stay smooth.
    """
    outer_l, outer_r = -0.58, 0.58
    inner_l, inner_r = -0.26, 0.26
    bottom_outer, top_outer = -0.78, 1.10
    bottom_inner, top_inner = -0.34, 0.62

    pts = []
    # Arm 1: outer left, top -> bottom.
    pts += line_points((outer_l, 0.98), (outer_l, bottom_outer), 24)
    # Bottom half-turn, outer left -> outer right.
    pts += arc_points(0.0, bottom_outer, outer_r, 180, 360, 34)
    # Arm 2: outer right, bottom -> top.
    pts += line_points((outer_r, bottom_outer), (outer_r, top_outer), 26)
    # Top half-turn, outer right -> inner left.
    top_c = (outer_r + inner_l) / 2.0
    pts += arc_points(top_c, top_outer, (outer_r - inner_l) / 2.0, 0, 180, 30)
    # Arm 3: inner left, top -> bottom.
    pts += line_points((inner_l, top_outer), (inner_l, bottom_inner), 20)
    # Bottom half-turn, inner left -> inner right.
    pts += arc_points(0.0, bottom_inner, inner_r, 180, 360, 22)
    # Arm 4: inner right, bottom -> top (free end).
    pts += line_points((inner_r, bottom_inner), (inner_r, top_inner), 14)
    return pts


CLIP_PATH = paperclip_path()

# Eyes ride on top of the upper loops, the way a googly-eyed office mascot would.
EYE_L = (-0.21, 0.82)
EYE_R = (0.23, 0.82)
EYE_R_OUTER = 0.185
PIVOT = (0.0, -0.78)   # bottom of the clip: everything bends/leans around here


class Pose(object):
    """One frame's worth of deformation, in normalised space."""

    def __init__(self, bob=0.0, slide=0.0, lean=0.0, bend=0.0,
                 squash=1.0, stretch=1.0, scale=1.0,
                 eye_x=0.0, eye_y=0.0, blink=0.0,
                 brow=0.0, brow_tilt=0.0, brow_lift=0.0,
                 alpha=1.0, sparks=(), dots=0):
        self.bob = bob                # vertical offset
        self.slide = slide            # horizontal offset
        self.lean = lean              # whole-body rotation (degrees)
        self.bend = bend              # extra rotation applied with height
        self.squash = squash          # horizontal scale
        self.stretch = stretch        # vertical scale
        self.scale = scale            # uniform scale
        self.eye_x = eye_x            # pupil offset
        self.eye_y = eye_y
        self.blink = blink            # 0 open .. 1 shut
        self.brow = brow              # brow height above the eye
        self.brow_tilt = brow_tilt    # +ve = inner ends down (cross)
        self.brow_lift = brow_lift    # both brows raised (surprise)
        self.alpha = alpha
        self.sparks = sparks          # [(x, y, size)] in normalised space
        self.dots = dots              # thought dots to reveal (0..3)


def deform(pt, pose):
    x, y = pt
    # Bend: rotate more the further above the pivot we are.
    if pose.bend:
        h = (y - PIVOT[1]) / 2.0
        a = math.radians(pose.bend * h)
        dx, dy = x - PIVOT[0], y - PIVOT[1]
        x = PIVOT[0] + dx * math.cos(a) - dy * math.sin(a)
        y = PIVOT[1] + dx * math.sin(a) + dy * math.cos(a)
    # Squash / stretch about the pivot.
    x = PIVOT[0] + (x - PIVOT[0]) * pose.squash * pose.scale
    y = PIVOT[1] + (y - PIVOT[1]) * pose.stretch * pose.scale
    # Whole-body lean.
    if pose.lean:
        a = math.radians(pose.lean)
        dx, dy = x - PIVOT[0], y - PIVOT[1]
        x = PIVOT[0] + dx * math.cos(a) - dy * math.sin(a)
        y = PIVOT[1] + dx * math.sin(a) + dy * math.cos(a)
    return (x + pose.slide, y + pose.bob)


def to_px(pt):
    """Normalised space -> supersampled canvas pixels (y grows downward)."""
    return (CX + pt[0] * UNIT, CY - pt[1] * UNIT)


# ---------------------------------------------------------------------------
# Drawing
# ---------------------------------------------------------------------------

def stroke(draw, pts, colour, width):
    if len(pts) < 2:
        return
    draw.line(pts, fill=colour, width=width, joint="curve")
    r = width / 2.0
    for p in (pts[0], pts[-1]):
        draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=colour)


def draw_eye(draw, centre, pose, mirror):
    cx, cy = centre
    r = EYE_R_OUTER * UNIT * pose.scale
    ry = r * max(0.06, 1.0 - pose.blink)

    if pose.blink > 0.9:
        stroke(draw, [(cx - r, cy), (cx + r, cy)], EYE_LINE, int(5 * SS))
        return

    draw.ellipse([cx - r, cy - ry, cx + r, cy + ry], fill=EYE_WHITE,
                 outline=EYE_LINE, width=int(2.2 * SS))
    # Pupil, clamped so it stays inside the sclera.
    px = cx + pose.eye_x * r * 0.55
    py = cy + pose.eye_y * ry * 0.55
    pr = min(r * 0.42, ry * 0.92)
    if pr > 1:
        draw.ellipse([px - pr, py - pr, px + pr, py + pr], fill=PUPIL)
        hr = pr * 0.34
        draw.ellipse([px - pr * 0.35 - hr, py - pr * 0.4 - hr,
                      px - pr * 0.35 + hr, py - pr * 0.4 + hr],
                     fill=(255, 255, 255, 235))


def draw_brow(draw, centre, pose, mirror):
    cx, cy = centre
    r = EYE_R_OUTER * UNIT * pose.scale
    lift = (1.05 + pose.brow + pose.brow_lift) * r
    half = r * 0.72
    tilt = pose.brow_tilt * r * 0.55
    inner = -1.0 if mirror else 1.0   # which end points at the nose
    p0 = (cx - half, cy - lift - (tilt if inner < 0 else -tilt))
    p1 = (cx + half, cy - lift - (-tilt if inner < 0 else tilt))
    stroke(draw, [p0, p1], EYE_LINE, int(2.9 * SS))


def draw_spark(draw, centre, size):
    cx, cy = centre
    s = size * UNIT
    draw.polygon([(cx, cy - s), (cx + s * 0.28, cy - s * 0.28),
                  (cx + s, cy), (cx + s * 0.28, cy + s * 0.28),
                  (cx, cy + s), (cx - s * 0.28, cy + s * 0.28),
                  (cx - s, cy), (cx - s * 0.28, cy - s * 0.28)], fill=SPARK)


def render_frame(pose):
    img = Image.new("RGBA", (CELL * SS, CELL * SS), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    pts = [to_px(deform(p, pose)) for p in CLIP_PATH]
    stroke(draw, pts, WIRE_DARK, int(6.6 * SS))
    stroke(draw, pts, WIRE_MID, int(4.0 * SS))
    hi = [(x - 1.1 * SS, y - 1.1 * SS) for (x, y) in pts]
    stroke(draw, hi, WIRE_LIGHT, int(1.5 * SS))

    for dot in range(pose.dots):
        p = to_px(deform((0.42 + dot * 0.20, 1.18 + dot * 0.14), pose))
        r = (0.045 + dot * 0.018) * UNIT
        draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=WIRE_DARK)

    eye_l = to_px(deform(EYE_L, pose))
    eye_r = to_px(deform(EYE_R, pose))
    draw_eye(draw, eye_l, pose, False)
    draw_eye(draw, eye_r, pose, True)
    draw_brow(draw, eye_l, pose, False)
    draw_brow(draw, eye_r, pose, True)

    for (sx, sy, ss) in pose.sparks:
        draw_spark(draw, to_px(deform((sx, sy), pose)), ss)

    img = img.resize((CELL, CELL), Image.LANCZOS)
    if pose.alpha < 1.0:
        a = img.getchannel("A").point(lambda v: int(v * pose.alpha))
        img.putalpha(a)
    return img


# ---------------------------------------------------------------------------
# Animations
# ---------------------------------------------------------------------------

def ease(t):
    return t * t * (3 - 2 * t)


def anim_idle(n=24):
    poses = []
    for i in range(n):
        t = i / float(n)
        blink = 0.0
        if 0.70 <= t < 0.76:
            blink = 1.0
        elif 0.76 <= t < 0.80:
            blink = 0.5
        poses.append(Pose(
            bob=0.035 * math.sin(t * 2 * math.pi),
            lean=2.2 * math.sin(t * 2 * math.pi + 0.7),
            bend=2.0 * math.sin(t * 2 * math.pi),
            stretch=1.0 + 0.012 * math.cos(t * 2 * math.pi),
            eye_x=0.25 * math.sin(t * 2 * math.pi),
            blink=blink))
    return poses


def anim_talk(n=12):
    poses = []
    for i in range(n):
        t = i / float(n)
        poses.append(Pose(
            bob=0.05 * math.sin(t * 4 * math.pi),
            lean=3.5 * math.sin(t * 2 * math.pi),
            bend=5.0 * math.sin(t * 2 * math.pi + 1.1),
            squash=1.0 + 0.03 * math.sin(t * 4 * math.pi),
            stretch=1.0 - 0.03 * math.sin(t * 4 * math.pi),
            eye_x=0.3 * math.sin(t * 2 * math.pi),
            brow=0.10 + 0.10 * math.sin(t * 4 * math.pi)))
    return poses


def anim_greet(n=18):
    poses = []
    for i in range(n):
        t = i / float(n - 1)
        if t < 0.25:            # anticipate: squash down
            k = ease(t / 0.25)
            poses.append(Pose(squash=1 + 0.16 * k, stretch=1 - 0.18 * k,
                              brow=-0.05, blink=0.35 * k))
        elif t < 0.55:          # spring up
            k = ease((t - 0.25) / 0.30)
            poses.append(Pose(bob=0.30 * k, squash=1.16 - 0.30 * k,
                              stretch=0.82 + 0.36 * k, bend=-14 * k,
                              brow_lift=0.35 * k, eye_y=-0.3 * k))
        else:                   # wave the free end and settle
            k = (t - 0.55) / 0.45
            poses.append(Pose(bob=0.30 * (1 - ease(k)),
                              lean=9 * math.sin(k * 3 * math.pi) * (1 - k),
                              bend=-14 * (1 - ease(k)) + 8 * math.sin(k * 3 * math.pi),
                              stretch=1.18 - 0.18 * ease(k),
                              brow_lift=0.35 * (1 - k), eye_x=0.4 * math.sin(k * 3 * math.pi)))
    return poses


def anim_idea(n=18):
    poses = []
    for i in range(n):
        t = i / float(n - 1)
        sparks = ()
        if t > 0.35:
            g = ease(min(1.0, (t - 0.35) / 0.3))
            sparks = ((-0.55, 1.30, 0.10 * g), (0.10, 1.52, 0.13 * g), (0.72, 1.28, 0.09 * g))
        poses.append(Pose(
            bob=0.22 * ease(min(1.0, t / 0.35)) - 0.06 * max(0.0, t - 0.6),
            stretch=1.0 + 0.22 * ease(min(1.0, t / 0.35)),
            squash=1.0 - 0.10 * ease(min(1.0, t / 0.35)),
            brow_lift=0.45 * ease(min(1.0, t / 0.35)),
            eye_y=-0.45, blink=0.0, sparks=sparks))
    return poses


def anim_alert(n=16):
    poses = []
    for i in range(n):
        t = i / float(n - 1)
        damp = 1.0 - t * 0.55
        poses.append(Pose(
            slide=0.13 * math.sin(t * 6 * math.pi) * damp,
            lean=-9 * math.sin(t * 6 * math.pi) * damp,
            bend=7 * math.sin(t * 6 * math.pi + 0.8) * damp,
            stretch=1.05, squash=0.97,
            brow=-0.12, brow_tilt=0.55,
            eye_x=0.5 * math.sin(t * 6 * math.pi)))
    return poses


def anim_celebrate(n=20):
    poses = []
    for i in range(n):
        t = i / float(n - 1)
        hop = abs(math.sin(t * 2 * math.pi))
        sparks = ((-0.70, 1.15, 0.09 * hop), (0.15, 1.55, 0.12 * hop), (0.85, 1.10, 0.10 * hop))
        poses.append(Pose(
            bob=0.34 * hop,
            lean=16 * math.sin(t * 4 * math.pi),
            bend=-9 * hop,
            squash=1.0 - 0.10 * hop, stretch=1.0 + 0.14 * hop,
            brow_lift=0.4, eye_y=-0.2, sparks=sparks))
    return poses


def anim_sad(n=16):
    poses = []
    for i in range(n):
        t = i / float(n - 1)
        k = ease(min(1.0, t / 0.55))
        wob = 0.03 * math.sin(t * 3 * math.pi) * k
        poses.append(Pose(
            bob=-0.16 * k + wob,
            lean=13 * k, bend=17 * k,
            squash=1.0 + 0.10 * k, stretch=1.0 - 0.14 * k,
            brow=-0.05, brow_tilt=-0.6,
            eye_y=0.55, blink=0.30 * k))
    return poses


def anim_think(n=24):
    poses = []
    for i in range(n):
        t = i / float(n)
        dots = min(3, int(t * 4.2))
        poses.append(Pose(
            bob=0.02 * math.sin(t * 2 * math.pi),
            lean=-6.0, bend=6.0,
            eye_x=-0.55 + 0.15 * math.sin(t * 2 * math.pi), eye_y=-0.45,
            brow=0.16, brow_tilt=0.18,
            blink=1.0 if 0.86 <= t < 0.92 else 0.0,
            dots=dots))
    return poses


def anim_leave(n=12):
    poses = []
    for i in range(n):
        t = i / float(n - 1)
        k = ease(t)
        poses.append(Pose(
            bob=-0.55 * k,
            scale=1.0 - 0.55 * k,
            lean=22 * k, bend=10 * k,
            blink=0.45 + 0.5 * k, brow_tilt=-0.3,
            alpha=1.0 - k))
    return poses


ANIMATIONS = [
    # name, frames, fps, loop
    ("idle", anim_idle(), 12, True),
    ("talk", anim_talk(), 14, True),
    ("greet", anim_greet(), 16, False),
    ("idea", anim_idea(), 14, False),
    ("alert", anim_alert(), 18, False),
    ("celebrate", anim_celebrate(), 16, False),
    ("sad", anim_sad(), 10, False),
    ("think", anim_think(), 10, True),
    ("leave", anim_leave(), 18, False),
]


def write_sheet(name, poses):
    cols = min(COLS, len(poses))
    rows = int(math.ceil(len(poses) / float(cols)))
    sheet = Image.new("RGBA", (cols * CELL, rows * CELL), (0, 0, 0, 0))
    for i, pose in enumerate(poses):
        sheet.paste(render_frame(pose), ((i % cols) * CELL, (i // cols) * CELL))
    path = os.path.join(PACK_DIR, name + ".png")
    sheet.save(path)
    return cols, rows


# ---------------------------------------------------------------------------
# UI skin: speech bubble, tail, buttons
# ---------------------------------------------------------------------------

def rounded_panel(size, radius, fill, edge, edge_w, ss=4):
    w, h = size
    img = Image.new("RGBA", (w * ss, h * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([edge_w * ss * 0.5, edge_w * ss * 0.5,
                         w * ss - edge_w * ss * 0.5 - 1, h * ss - edge_w * ss * 0.5 - 1],
                        radius=radius * ss, fill=fill, outline=edge, width=int(edge_w * ss))
    return img.resize((w, h), Image.LANCZOS)


def write_ui():
    # 9-sliced speech bubble: 64x64 with a 22px border.
    rounded_panel((64, 64), 18, BUBBLE_FILL, BUBBLE_EDGE, 2.0).save(
        os.path.join(PACK_DIR, "bubble.png"))

    # Tail, drawn separately so it can point at the character from any side.
    ss = 4
    t = Image.new("RGBA", (28 * ss, 28 * ss), (0, 0, 0, 0))
    d = ImageDraw.Draw(t)
    d.polygon([(1 * ss, 2 * ss), (27 * ss, 9 * ss), (6 * ss, 27 * ss)],
              fill=BUBBLE_FILL, outline=BUBBLE_EDGE, width=int(2.0 * ss))
    # Erase the edge where the tail meets the bubble body.
    d.line([(1 * ss, 2 * ss), (27 * ss, 9 * ss)], fill=BUBBLE_FILL, width=int(2.4 * ss))
    t.resize((28, 28), Image.LANCZOS).save(os.path.join(PACK_DIR, "tail.png"))

    rounded_panel((32, 32), 9, BUTTON_FILL, BUBBLE_EDGE, 1.8).save(
        os.path.join(PACK_DIR, "button.png"))
    rounded_panel((32, 32), 9, BUTTON_HOVER, BUBBLE_EDGE, 1.8).save(
        os.path.join(PACK_DIR, "button_hover.png"))

    # Options window background. Deliberately neutral white with a soft rim: the
    # mod tints it with panel_colour, so keeping the art colourless means the
    # palette in character.txt fully controls the result (including transparency).
    rounded_panel((32, 32), 8, (255, 255, 255, 255), (198, 203, 212, 255), 1.5).save(
        os.path.join(PACK_DIR, "panel.png"))

    write_bubble_icons()


def write_bubble_icons():
    """The three icon buttons down the right edge of the speech bubble.

    Drawn in flat white on transparent so the mod can tint them to whatever the
    pack's text colour is. Every pack uses these -- a downloaded clippy.js agent
    ships no interface art of its own -- so they come from here via the usual
    skin fallback.
    """
    size, ss = 48, 4
    n = size * ss

    def new():
        img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
        return img, ImageDraw.Draw(img)

    def save(img, name):
        img.resize((size, size), Image.LANCZOS).save(os.path.join(PACK_DIR, name))

    white = (255, 255, 255, 255)

    # Cog: a ring with square teeth around it, and a hole in the middle.
    img, d = new()
    cx = cy = n / 2.0
    outer, inner, hole = n * 0.30, n * 0.19, n * 0.10
    teeth, tw, th = 8, n * 0.085, n * 0.11
    for i in range(teeth):
        a = math.radians(i * 360.0 / teeth)
        ca, sa = math.cos(a), math.sin(a)
        r0, r1 = outer - n * 0.02, outer + th
        # A tooth as a quad, so it stays square-ended rather than wedge-shaped.
        pts = []
        for r, w in ((r0, tw), (r1, tw * 0.8)):
            for s in (-1, 1):
                pts.append((cx + ca * r - sa * w * s, cy + sa * r + ca * w * s))
        d.polygon([pts[0], pts[1], pts[3], pts[2]], fill=white)
    d.ellipse([cx - outer, cy - outer, cx + outer, cy + outer], fill=white)
    d.ellipse([cx - hole, cy - hole, cx + hole, cy + hole], fill=(0, 0, 0, 0))
    # Thin the ring so the cog reads as a cog and not a disc.
    d.ellipse([cx - inner, cy - inner, cx + inner, cy + inner], fill=(0, 0, 0, 0))
    d.ellipse([cx - hole, cy - hole, cx + hole, cy + hole], fill=white)
    save(img, "icon_options.png")

    # Right-pointing chevron for "next tip".
    img, d = new()
    w = n * 0.10
    d.line([(n * 0.38, n * 0.26), (n * 0.64, n * 0.50), (n * 0.38, n * 0.74)],
           fill=white, width=int(w), joint="curve")
    for p in ((n * 0.38, n * 0.26), (n * 0.64, n * 0.50), (n * 0.38, n * 0.74)):
        d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=white)
    save(img, "icon_next.png")

    # Checkmark for "got it".
    img, d = new()
    pts = [(n * 0.26, n * 0.52), (n * 0.44, n * 0.70), (n * 0.75, n * 0.31)]
    d.line(pts, fill=white, width=int(w), joint="curve")
    for p in pts:
        d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=white)
    save(img, "icon_done.png")


def write_icons():
    """Mod list icon / workshop thumbnail / pack preview."""
    hero = render_frame(Pose(bob=0.03, lean=-3, bend=4, brow_lift=0.2, eye_x=0.2))
    hero = hero.resize((236, 236), Image.LANCZOS)

    for path, size, bg in (
        (os.path.join(RES_DIR, "icon.png"), 256, (246, 238, 205, 255)),
        (os.path.join(RES_DIR, "thumb.png"), 512, (246, 238, 205, 255)),
        (os.path.join(PACK_DIR, "preview.png"), 256, (250, 250, 244, 255)),
    ):
        img = Image.new("RGBA", (size, size), bg)
        d = ImageDraw.Draw(img)
        d.rounded_rectangle([2, 2, size - 3, size - 3], radius=int(size * 0.08),
                            outline=BUBBLE_EDGE, width=max(2, size // 96))
        c = hero.resize((int(size * 0.86), int(size * 0.86)), Image.LANCZOS)
        # Soft drop shadow so the wire reads on the light background.
        sh = Image.new("RGBA", c.size, (0, 0, 0, 0))
        sh.putalpha(c.getchannel("A").point(lambda v: int(v * 0.32)))
        sh = sh.filter(ImageFilter.GaussianBlur(size / 90.0))
        img.paste(sh, (int(size * 0.09), int(size * 0.10)), sh)
        img.paste(c, (int(size * 0.07), int(size * 0.07)), c)
        img.save(path)


def write_character_manifest(sheets):
    lines = [
        "# Character pack manifest -- see ../README.md for the full format.",
        "# Lines starting with '#' are comments. Keys are case-insensitive.",
        "",
        "name = Clippo",
        "author = Procedurally generated (tools/generate_character_art.py)",
        "description = A helpful bent-wire office assistant. Original art, not a "
        "Microsoft asset -- for the real Clippy, install the clippy.js agents.",
        "",
        "# Size of one animation cell inside the sheets, in pixels.",
        "cell_width = %d" % CELL,
        "cell_height = %d" % CELL,
        "# On-screen size of the character, in pixels, at UI scale 1.",
        "draw_width = 112",
        "draw_height = 112",
        "",
        "# Speech bubble / button skin. 'border' is the 9-slice inset in pixels.",
        "bubble = bubble.png",
        "bubble_border = 22",
        "tail = tail.png",
        "button = button.png",
        "button_hover = button_hover.png",
        "button_border = 10",
        "panel = panel.png",
        "icon_options = icon_options.png",
        "icon_next = icon_next.png",
        "icon_done = icon_done.png",
        "panel_border = 10",
        "preview = preview.png",
        "",
        "# Text colours used inside the bubble (r,g,b or r,g,b,a; 0-255).",
        "text_colour = 34, 38, 46",
        "dim_text_colour = 108, 114, 126",
        "",
        "# Options panel palette. Defaults follow Besiege's block mapper: a dark",
        "# slab, near-white capitalised labels, a pale accent for active toggles",
        "# and slider fills, and red for the destructive action.",
        "panel_colour        = 18, 20, 26, 160",
        "panel_text_colour   = 236, 239, 244",
        "panel_row_colour    = 92, 99, 112, 190",
        "panel_accent_colour = 226, 232, 240",
        "panel_danger_colour = 168, 62, 56, 220",
        "",
        "# anim <state> = <file>, frames=<n>, cols=<n>, fps=<n>, loop=<true|false>",
        "# Recognised states: idle, talk, greet, idea, alert, celebrate, sad,",
        "# think, leave. Anything missing falls back to idle.",
    ]
    for name, poses, fps, loop in ANIMATIONS:
        cols, rows = sheets[name]
        lines.append("anim %s = %s.png, frames=%d, cols=%d, fps=%d, loop=%s"
                     % (name, name, len(poses), cols, fps, "true" if loop else "false"))
    lines.append("")
    path = os.path.join(PACK_DIR, "character.txt")
    with open(path, "w") as fh:
        fh.write("\n".join(lines))


def write_contact_sheet(sheets):
    """Dev aid: one image showing the first frame of every animation."""
    n = len(ANIMATIONS)
    img = Image.new("RGBA", (CELL * n, CELL), (245, 245, 240, 255))
    for i, (name, poses, fps, loop) in enumerate(ANIMATIONS):
        img.paste(render_frame(poses[len(poses) // 3]), (i * CELL, 0),
                  render_frame(poses[len(poses) // 3]))
    return img


def main():
    for d in (PACK_DIR, RES_DIR):
        if not os.path.isdir(d):
            os.makedirs(d)

    sheets = {}
    for name, poses, fps, loop in ANIMATIONS:
        sheets[name] = write_sheet(name, poses)
        print("  %-10s %3d frames  %dx%d grid" % (name, len(poses),
                                                  sheets[name][0], sheets[name][1]))
    write_ui()
    write_icons()
    write_character_manifest(sheets)
    print("Character pack written to %s" % PACK_DIR)


if __name__ == "__main__":
    main()
