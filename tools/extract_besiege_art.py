#!/usr/bin/env python3
"""Build the Sheep and Peasant character packs from your own Besiege install.

    python3 tools/extract_besiege_art.py            # both
    python3 tools/extract_besiege_art.py Sheep      # just one
    python3 tools/extract_besiege_art.py --list     # show what would be read

Besiege renders a thumbnail of every level-editor entity and ships it as a
256x256 texture. Those are pictures of the sheep and the peasant, already cut
out against transparency, which is exactly what a 2D assistant needs -- so this
reads them straight out of the game's own asset files and animates the still.

The animation is all transform, no redrawing: scaling, squashing, tilting and
spinning one image about the character's feet. That is the whole joke. A sheep
that breathes by getting fatter, and shrinks into the floor when dismissed,
reads better than any attempt to redraw Spiderling's art frame by frame.

Each one is given its own voice as well, out of the same files: the clips the
game itself hands that entity, which is why the sheep bleats and the peasant
chops wood. Those are read out of the FMOD banks in the .resource files and
written back out as plain WAV.

The art and the audio are Spiderling's, and are deliberately kept out of version
control -- see .gitignore -- so that publishing this mod does not redistribute
the game's assets. Everyone running the mod owns Besiege, so everyone can build
these packs from the copy they already have, which also means they always match
the version of the game they are running.

Output, per character:

    ClippyAssistant/Characters/<Name>/
        character.txt        the manifest
        <state>.png          one sprite sheet per animation
        preview.png          the still, for the character selector
        sounds/<key>.wav     the character's voice

No speech-bubble or button art is written: a pack that ships none borrows the
bundled Clippo pack's, which is what the downloaded agents do too.
"""

import contextlib
import math
import os
import struct
import sys
import wave

try:
    import numpy as np
except ImportError:
    sys.exit("This needs numpy and Pillow: pip install numpy Pillow")

try:
    from PIL import Image
except ImportError:
    sys.exit("This needs numpy and Pillow: pip install numpy Pillow")


HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
CHARACTERS_DIR = os.path.join(ROOT, "ClippyAssistant", "Characters")

# Which texture stands in for which character, and what it sounds like. Both
# are entity thumbnails from the level editor, which is why they are cut out and
# lit from the same angle.
#
# The sounds are not chosen by ear: they are the clips Besiege itself hands to
# that entity, found by walking the level-editor scene's prefab for each one and
# reading the AudioClip references off its components. A sheep bleats because
# SheepV2 carries a SoundController holding SheepBleet1..4; a peasant thuds and
# clanks because that is the entire sound set PeasantV2 owns.
#
#   sounds : group -> the game's clip names, written out as <group><n>.wav
#   plays  : animation -> which group it fires, on the frame named by SOUND_FRAME
#
# Only animations that play once appear in `plays`. Idle, talk and think loop
# for as long as the mood lasts, and a bleat every eight-tenths of a second
# stops being funny well before the tip has been read.
CHARACTERS = {
    "Sheep": dict(
        texture="SheepV2",
        name="Sheep",
        description="The Besiege sheep, doing very little, comically.",
        sounds=dict(
            bleet=["SheepBleet1", "SheepBleet2", "SheepBleet3", "SheepBleet4"],
            dismay=["SheepDie1", "SheepDie2", "SheepDie3"],
        ),
        plays=dict(greet="bleet", idea="bleet", alert="bleet", celebrate="bleet",
                   sad="dismay", leave="dismay"),
    ),
    "Peasant": dict(
        texture="PeasantV2",
        name="Peasant",
        description="A Besiege peasant and its bundle of sticks, comically.",
        # WoodAxeHit is the peasant at work -- it is what the game plays for the
        # farmer and the villager, both of which are this same peasant with a
        # different hat. The metal hits and the squelch are PeasantV2's own.
        sounds=dict(
            chop=["WoodAxeHit1", "WoodAxeHit2", "WoodAxeHit3", "WoodAxeHit4"],
            clank=["KnightHitMetal", "KnightHitMetal2", "KnightHitMetal3"],
            oof=["knightHitBleed"],
        ),
        plays=dict(greet="chop", idea="chop", celebrate="chop", alert="clank",
                   sad="oof", leave="oof"),
    ),
}

# Which frame of an animation the sound lands on. One-based, and the second
# frame rather than the first: the character is still at rest on frame one, and
# a noise that arrives before any movement sounds like it belongs to whatever
# was on screen before.
SOUND_FRAME = 2

# The asset file the thumbnails and the clips live in, relative to Besiege_Data.
ASSET_FILE = "sharedassets0.assets"

# Frames are drawn on a canvas with room to spare and then cropped, all of them
# together, to the box the animations actually use -- so the cell ends up as
# large as the widest hop needs and no larger, without anyone having to work out
# in advance how far a hop reaches.
WORK = 340              # working canvas, generous on purpose
ART_HEIGHT = 116        # the character's resting height
FEET_Y = 250            # where its feet sit: the pivot everything turns about
CELL_MARGIN = 3         # breathing room left around the cropped box
COLS = 6                # sprite sheet columns

# How tall the character itself stands on screen at UI scale 1. The frame is
# bigger than that -- it has to hold the jumps -- so the draw size is worked out
# from this and the cell, rather than being a number in its own right.
ON_SCREEN_HEIGHT = 108.0

TEXTURE2D = 28
AUDIOCLIP = 83

# A clip is trimmed to where it is actually audible: the game's are all padded
# out to a round two or three seconds, and a sound that starts half a second
# after the frame it belongs to has come and gone is just a sound out of time.
SILENCE = 0.02          # RMS window, seconds
QUIET = 0.02            # below this fraction of the loudest window, call it silence
PAD = 0.03              # seconds of the original kept either side of that
FADE = 0.004            # seconds faded in and out, so a hard cut does not click

# Loudness every clip is brought to, and the peak it may not be pushed past.
# Both as a fraction of full scale: -24 dBFS RMS, -1 dBFS peak.
RMS_TARGET = 32768 * 10.0 ** (-24.0 / 20.0)
PEAK_CEILING = 32768 * 10.0 ** (-1.0 / 20.0)


# ---------------------------------------------------------------------------
# Finding the game
# ---------------------------------------------------------------------------

def find_besiege():
    env = os.environ.get("BESIEGE_DIR")
    if env:
        return env
    home = os.path.expanduser("~")
    candidates = [
        os.path.join(home, ".steam/steam/steamapps/common/Besiege"),
        os.path.join(home, ".local/share/Steam/steamapps/common/Besiege"),
        os.path.join(home, "Library/Application Support/Steam/steamapps/common/Besiege"),
    ]
    vdf = os.path.join(home, ".steam/steam/steamapps/libraryfolders.vdf")
    if os.path.isfile(vdf):
        with open(vdf, "r", errors="replace") as fh:
            for line in fh:
                if '"path"' in line:
                    parts = line.split('"')
                    if len(parts) >= 4:
                        candidates.append(os.path.join(parts[3], "steamapps/common/Besiege"))
    for d in candidates:
        if os.path.isfile(os.path.join(d, "Besiege_Data", ASSET_FILE)):
            return d
    return None


# ---------------------------------------------------------------------------
# Unity serialized files
#
# Besiege is Unity 5.4, whose release builds strip the type trees, so there is
# no self-description to read: the layout of the two things needed here -- the
# object table and Texture2D -- is hardcoded for that version. Both have been
# stable for the whole 5.x line.
# ---------------------------------------------------------------------------

class Reader(object):
    def __init__(self, data, pos=0, little=True):
        self.d = data
        self.p = pos
        self.e = "<" if little else ">"

    def _u(self, fmt):
        n = struct.calcsize(fmt)
        v = struct.unpack(self.e + fmt, self.d[self.p:self.p + n])[0]
        self.p += n
        return v

    def i16(self): return self._u("h")
    def u16(self): return self._u("H")
    def i32(self): return self._u("i")
    def u32(self): return self._u("I")
    def i64(self): return self._u("q")
    def u8(self): return self._u("B")

    def cstr(self):
        end = self.d.index(b"\0", self.p)
        s = self.d[self.p:end].decode("utf-8", "replace")
        self.p = end + 1
        return s

    def string(self):
        n = self.i32()
        s = self.d[self.p:self.p + n].decode("utf-8", "replace")
        self.p += n
        self.align()
        return s

    def align(self, k=4):
        self.p = (self.p + k - 1) // k * k


def read_object_table(path):
    """[(class_id, offset, size)] for every object in a .assets file."""
    with open(path, "rb") as fh:
        head = Reader(fh.read(20), little=False)
        meta_size = head.u32()
        head.u32()                      # file size
        version = head.u32()
        data_off = head.u32()
        big_endian = head.u8()
        fh.seek(20)
        meta = fh.read(meta_size + 64)

    if version not in (15, 16, 17):
        raise SystemExit("unexpected asset format version %d" % version)

    r = Reader(meta, little=(big_endian == 0))
    r.cstr()                            # unity version
    r.u32()                             # target platform
    if r.u8():
        raise SystemExit("this file has type trees; the reader does not need them")

    types = []
    for _ in range(r.i32()):
        class_id = r.i32()
        if version >= 16:
            r.u8()                      # is stripped
        if version >= 17:
            r.u16()                     # script type index
        if (version < 16 and class_id < 0) or (version >= 16 and class_id == 114):
            r.p += 16                   # script id
        r.p += 16                       # old type hash
        types.append(class_id)

    objects = []
    for _ in range(r.i32()):
        r.align()
        r.i64()                         # path id
        start = r.u32()
        size = r.u32()
        type_id = r.i32()
        if version < 16:
            class_id = r.u16()
        else:
            class_id = types[type_id] if 0 <= type_id < len(types) else -1
        if 11 <= version < 17:
            r.i16()                     # script type index
        if version in (15, 16):
            r.u8()                      # stripped
        objects.append((class_id, start + data_off, size))
    return objects


def read_texture(data, start, size):
    r = Reader(data, pos=start)
    tex = dict(name=r.string())
    tex["width"] = r.i32()
    tex["height"] = r.i32()
    r.i32()                             # complete image size
    tex["format"] = r.i32()
    r.i32()                             # mip count
    r.u8(); r.u8()                      # readable, read allowed
    r.align()
    r.i32()                             # image count
    r.i32()                             # dimension
    r.p += 16                           # filter, aniso, mip bias, wrap
    r.i32()                             # lightmap format
    r.i32()                             # colour space
    tex["data_size"] = r.i32()
    tex["data_pos"] = r.p
    r.p += tex["data_size"]
    # Large textures live in the .resS beside the file rather than in it.
    tex["stream_off"], tex["stream_size"], tex["stream_path"] = 0, 0, ""
    if r.p - start + 8 <= size:
        tex["stream_off"] = r.u32()
        tex["stream_size"] = r.u32()
        tex["stream_path"] = r.string()
    return tex


def read_audio(data, start):
    """An AudioClip's header. The samples themselves live in the .resource."""
    r = Reader(data, pos=start)
    clip = dict(name=r.string())
    r.i32()                             # load type
    clip["channels"] = r.i32()
    clip["frequency"] = r.i32()
    r.i32()                             # bits per sample
    r.p += 4                            # length in seconds
    r.u8()                              # is tracker format
    r.align()
    r.i32()                             # subsound index
    r.u8(); r.u8(); r.u8()              # preload, load in background, legacy 3D
    r.align()
    clip["stream_path"] = r.string()
    clip["stream_off"] = r.i64()
    clip["stream_size"] = r.i64()
    clip["format"] = r.i32()
    return clip


def find_assets(path, textures, clips):
    """({name: texture}, {name: clip}) for the names asked for."""
    with open(path, "rb") as fh:
        data = fh.read()
    found_tex, found_clip = {}, {}
    for class_id, start, size in read_object_table(path):
        if class_id == TEXTURE2D and textures:
            try:
                tex = read_texture(data, start, size)
            except (struct.error, ValueError, IndexError):
                continue
            if tex["name"] in textures:
                tex["file"] = path
                found_tex[tex["name"]] = tex
        elif class_id == AUDIOCLIP and clips:
            try:
                clip = read_audio(data, start)
            except (struct.error, ValueError, IndexError):
                continue
            if clip["name"] in clips:
                clip["file"] = path
                found_clip[clip["name"]] = clip
    return found_tex, found_clip


# ---------------------------------------------------------------------------
# Texture decoding
# ---------------------------------------------------------------------------

def _dxt_colour(raw, dxt1):
    off = 0 if dxt1 else 8
    c0 = raw[:, off].astype(np.uint16) | (raw[:, off + 1].astype(np.uint16) << 8)
    c1 = raw[:, off + 2].astype(np.uint16) | (raw[:, off + 3].astype(np.uint16) << 8)
    bits = np.zeros(raw.shape[0], np.uint32)
    for i in range(4):
        bits |= raw[:, off + 4 + i].astype(np.uint32) << np.uint32(8 * i)

    def rgb565(c):
        return np.stack([((c >> 11) & 0x1F) * (255.0 / 31.0),
                         ((c >> 5) & 0x3F) * (255.0 / 63.0),
                         (c & 0x1F) * (255.0 / 31.0)], axis=-1).astype(np.float32)

    p0, p1 = rgb565(c0), rgb565(c1)
    wide = (c0 > c1)[:, None]
    pal = np.stack([p0, p1,
                    np.where(wide, (2 * p0 + p1) / 3.0, (p0 + p1) / 2.0),
                    np.where(wide, (p0 + 2 * p1) / 3.0, np.zeros_like(p0))], axis=1)
    idx = np.stack([(bits >> np.uint32(2 * i)) & 3 for i in range(16)], axis=-1)
    rgb = np.take_along_axis(pal, idx[:, :, None].astype(np.int64), axis=1)
    # DXT1's fourth entry is transparent in the narrow-range mode.
    alpha = np.where((idx == 3) & ~wide, 0.0, 255.0) if dxt1 else None
    return rgb, alpha


def _dxt5_alpha(raw):
    a0 = raw[:, 0].astype(np.float32)
    a1 = raw[:, 1].astype(np.float32)
    wide = a0 > a1
    pal = [a0, a1]
    for i in range(1, 7):
        eight = ((7 - i) * a0 + i * a1) / 7.0
        six = ((5 - i) * a0 + i * a1) / 5.0 if i <= 5 else None
        if i <= 5:
            pal.append(np.where(wide, eight, six))
        else:
            pal.append(np.where(wide, eight, np.full_like(a0, 0.0 if i == 6 else 255.0)))
    pal = np.stack(pal, axis=1)
    bits = np.zeros(raw.shape[0], np.uint64)
    for i in range(6):
        bits |= raw[:, 2 + i].astype(np.uint64) << np.uint64(8 * i)
    idx = np.stack([((bits >> np.uint64(3 * i)) & np.uint64(7)).astype(np.int64)
                    for i in range(16)], axis=-1)
    return np.take_along_axis(pal, idx, axis=1)


def decode(data, width, height, fmt):
    """Returns HxWx4 uint8, the right way up. DXT1/DXT5/RGBA32/RGB24 only."""
    if fmt in (10, 12):
        dxt1 = fmt == 10
        step = 8 if dxt1 else 16
        bw, bh = (width + 3) // 4, (height + 3) // 4
        raw = np.frombuffer(data[:bw * bh * step], np.uint8).reshape(-1, step)
        rgb, a1 = _dxt_colour(raw, dxt1)
        alpha = a1 if dxt1 else _dxt5_alpha(raw)
        px = np.concatenate([rgb, alpha[:, :, None]], axis=-1)
        px = px.reshape(bh, bw, 4, 4, 4).transpose(0, 2, 1, 3, 4)
        out = px.reshape(bh * 4, bw * 4, 4)[:height, :width]
    elif fmt == 4:
        out = np.frombuffer(data[:width * height * 4], np.uint8)
        out = out.reshape(height, width, 4).astype(np.float32)
    elif fmt == 3:
        rgb = np.frombuffer(data[:width * height * 3], np.uint8)
        rgb = rgb.reshape(height, width, 3).astype(np.float32)
        out = np.concatenate([rgb, np.full((height, width, 1), 255.0, np.float32)], -1)
    else:
        raise SystemExit("texture format %d is not one this reads" % fmt)
    return np.flipud(np.clip(out, 0, 255)).astype(np.uint8)   # Unity stores bottom-up


def texture_pixels(tex):
    if tex["stream_size"]:
        res = os.path.join(os.path.dirname(tex["file"]),
                           os.path.basename(tex["stream_path"]))
        with open(res, "rb") as fh:
            fh.seek(tex["stream_off"])
            data = fh.read(tex["stream_size"])
    else:
        with open(tex["file"], "rb") as fh:
            fh.seek(tex["data_pos"])
            data = fh.read(tex["data_size"])
    return decode(data, tex["width"], tex["height"], tex["format"])


# ---------------------------------------------------------------------------
# Sound
#
# Unity does not store an AudioClip's samples itself: it hands them to FMOD,
# and what sits in the .resource is a one-sample FSB5 bank. Only the banks
# holding plain PCM are read here.
#
# The rest of Besiege's audio is FMOD's flavour of Vorbis, which strips the
# setup header out of every stream and shares one copy between them -- rebuilding
# it needs a table of known headers looked up by checksum, which is a dependency
# this tool has no way to satisfy offline. That rules out the human voices
# (KnightDeath_1, _4 and _5 are what Besiege screams when a peasant dies), so the
# peasant here is heard working and being hit rather than speaking.
# ---------------------------------------------------------------------------

# FSB5's sample rates, indexed by the four bits in the sample header.
FSB_RATES = [4000, 8000, 11000, 11025, 16000, 22050, 24000, 32000,
             44100, 48000, 96000]
FSB_PCM16 = 2


def fsb_samples(blob):
    """(rate, int16 samples as [frame, channel]) from a one-sample FSB5 bank."""
    if blob[:4] != b"FSB5":
        raise SystemExit("expected an FSB5 bank; the game's audio is stored differently")
    version, count, headers, names, size, mode = struct.unpack_from("<6I", blob, 4)
    if mode != FSB_PCM16:
        raise SystemExit("FSB5 mode %d is not PCM16" % mode)

    head = 60 if version == 1 else 64
    bits = struct.unpack_from("<Q", blob, head)[0]
    rate = FSB_RATES[(bits >> 1) & 0xF]
    channels = ((bits >> 5) & 0x3) + 1
    frames = (bits >> 34) & 0x3FFFFFFF

    start = head + headers + names
    pcm = np.frombuffer(blob[start:start + size], "<i2")
    pcm = pcm[:len(pcm) // channels * channels].reshape(-1, channels)
    return rate, pcm[:frames]


def trim(pcm, rate):
    """The audible part of a clip, faded at both ends."""
    cut = pcm.astype(np.float32)
    window = max(1, int(rate * SILENCE))
    mono = cut.mean(axis=1)
    whole = len(mono) // window * window
    if whole == 0:
        return cut
    loudness = np.sqrt((mono[:whole].reshape(-1, window) ** 2).mean(axis=1))
    audible = np.nonzero(loudness > loudness.max() * QUIET)[0]
    if len(audible) == 0:
        return cut

    pad = int(rate * PAD)
    first = max(0, audible[0] * window - pad)
    last = min(len(cut), (audible[-1] + 1) * window + pad)
    cut = cut[first:last]

    fade = min(int(rate * FADE), len(cut) // 2)
    if fade > 0:
        ramp = np.linspace(0.0, 1.0, fade, dtype=np.float32)[:, None]
        cut[:fade] *= ramp
        cut[-fade:] *= ramp[::-1]
    return cut


def level(pcm):
    """Brings a clip to a common loudness.

    Besiege's mix is 21 dB wide across the clips used here, because these are 3D
    sounds heard from wherever the camera happens to be -- an armour hit is
    quiet because it is meant to be heard next to a catapult. Played flat as an
    interface noise, the peasant's greeting is loud and its alarm inaudible.

    Matched on RMS rather than peak, because peak says nothing about how loud a
    thing sounds: a single axe transient and a two-second bleat can share a peak
    and be nowhere near each other. The peak ceiling is only there to stop a very
    quiet clip from being amplified into clipping.
    """
    rms = float(np.sqrt((pcm.astype(np.float64) ** 2).mean()))
    peak = float(np.abs(pcm).max())
    if rms <= 0.0 or peak <= 0.0:
        return pcm
    return pcm * min(RMS_TARGET / rms, PEAK_CEILING / peak)


def read_sound(clip):
    """One clip's samples, trimmed and levelled, as (rate, channels, int16)."""
    resource = os.path.join(os.path.dirname(clip["file"]),
                            os.path.basename(clip["stream_path"]))
    with open(resource, "rb") as fh:
        fh.seek(clip["stream_off"])
        blob = fh.read(clip["stream_size"])
    rate, pcm = fsb_samples(blob)
    samples = level(trim(pcm, rate))
    return rate, pcm.shape[1], np.clip(np.round(samples), -32768, 32767).astype(np.int16)


def write_wav(path, rate, channels, pcm):
    with contextlib.closing(wave.open(path, "wb")) as out:
        out.setnchannels(channels)
        out.setsampwidth(2)
        out.setframerate(rate)
        out.writeframes(pcm.tobytes())


# ---------------------------------------------------------------------------
# Turning a thumbnail into a resting pose
# ---------------------------------------------------------------------------

def rest_pose(pixels):
    """The character alone, centred in a cell with its feet on the pivot.

    The thumbnails are rendered over a drop shadow, and the shadow is pure black
    at alpha 64 while every pixel of the character is at 255 -- so it comes off
    cleanly on alpha alone. It has to go: a shadow that squashes and spins along
    with the sheep is not a shadow, it is a stain.
    """
    px = pixels.copy()
    px[px[..., 3] < 200] = 0

    ys, xs = np.nonzero(px[..., 3] > 0)
    if len(xs) == 0:
        raise SystemExit("that texture is empty once the shadow is removed")
    art = Image.fromarray(px).crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))

    width = max(1, int(round(art.width * float(ART_HEIGHT) / art.height)))
    art = art.resize((width, ART_HEIGHT), Image.LANCZOS)

    cell = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    cell.paste(art, ((WORK - width) // 2, FEET_Y - ART_HEIGHT), art)
    return cell


def transform(cell, sx=1.0, sy=1.0, rot=0.0, lean=0.0, dx=0.0, dy=0.0):
    """One frame: the rest pose scaled, tilted, turned and moved.

    Everything happens about the character's feet, which is what makes it read
    as weight rather than as a picture being resized -- squash it and it settles
    into the floor, stretch it and it reaches up, spin it and it topples.
    """
    a = math.radians(rot)
    cos, sin = math.cos(a), math.sin(a)
    sx = max(0.02, sx)
    sy = max(0.02, sy)

    # scale, then lean (top slides sideways), then turn.
    m = np.array([[cos, -sin], [sin, cos]], np.float64).dot(
        np.array([[1.0, -lean], [0.0, 1.0]], np.float64)).dot(
        np.array([[sx, 0.0], [0.0, sy]], np.float64))

    pivot = np.array([WORK / 2.0, float(FEET_Y)])
    inv = np.linalg.inv(m)
    offset = pivot - inv.dot(pivot + np.array([dx, dy]))
    return cell.transform((WORK, WORK), Image.AFFINE,
                          (inv[0, 0], inv[0, 1], offset[0],
                           inv[1, 0], inv[1, 1], offset[1]),
                          resample=Image.BICUBIC)


# ---------------------------------------------------------------------------
# The animations
#
# Each returns a list of keyword dicts, one per frame, for transform() above.
# ---------------------------------------------------------------------------

def _wave(i, n, cycles=1.0, phase=0.0):
    return math.sin(2.0 * math.pi * (cycles * i / float(n)) + phase)


def anim_idle(n=24):
    """Breathing, by getting fatter and shorter rather than by moving."""
    out = []
    for i in range(n):
        b = _wave(i, n)
        out.append(dict(sy=1.0 + 0.030 * b, sx=1.0 - 0.024 * b,
                        rot=1.1 * _wave(i, n, phase=math.pi / 3.0)))
    return out


def anim_talk(n=12):
    """Bobbing along with the words, twice per loop so it keeps up with them."""
    out = []
    for i in range(n):
        b = _wave(i, n, cycles=2.0)
        out.append(dict(sy=1.0 + 0.055 * b, sx=1.0 - 0.042 * b,
                        dy=-3.0 * max(0.0, b), rot=2.2 * _wave(i, n)))
    return out


def anim_greet(n=20):
    """Drops in from above, lands hard, and wobbles to a stop."""
    out = []
    for i in range(n):
        u = i / float(n - 1)
        if u < 0.35:                      # falling, turning as it comes
            t = u / 0.35
            out.append(dict(sx=0.86 + 0.14 * t, sy=1.10 - 0.10 * t,
                            dy=-70.0 * (1.0 - t) ** 2, rot=-16.0 * (1.0 - t)))
        else:                             # landed: squash, then decaying bounce
            t = (u - 0.35) / 0.65
            damp = math.exp(-4.5 * t)
            out.append(dict(sy=1.0 - 0.26 * damp * math.cos(9.0 * t),
                            sx=1.0 + 0.20 * damp * math.cos(9.0 * t),
                            rot=3.0 * damp * math.sin(7.0 * t)))
    return out


def anim_leave(n=16):
    """Crouches, then screws itself into the floor and is gone."""
    out = []
    for i in range(n):
        u = i / float(n - 1)
        if u < 0.28:                      # gathering itself
            t = u / 0.28
            out.append(dict(sy=1.0 - 0.22 * t, sx=1.0 + 0.14 * t, rot=-4.0 * t))
        else:
            t = (u - 0.28) / 0.72
            s = (1.0 - t) ** 1.6
            out.append(dict(sx=0.78 * s + 0.02, sy=0.78 * s + 0.02,
                            rot=-4.0 + 40.0 * t, dy=26.0 * t * t))
    return out


def anim_idea(n=18):
    """Ducks, then shoots up thin and tall -- the shape of remembering something."""
    out = []
    for i in range(n):
        u = i / float(n - 1)
        if u < 0.25:
            t = u / 0.25
            out.append(dict(sy=1.0 - 0.16 * t, sx=1.0 + 0.11 * t))
        else:
            t = (u - 0.25) / 0.75
            damp = math.exp(-3.2 * t)
            out.append(dict(sy=1.0 + 0.30 * damp * math.cos(6.5 * t),
                            sx=1.0 - 0.17 * damp * math.cos(6.5 * t),
                            dy=-16.0 * damp * max(0.0, math.cos(6.5 * t))))
    return out


def anim_alert(n=18):
    """A flat-out shake, fading as the fright wears off."""
    out = []
    for i in range(n):
        u = i / float(n - 1)
        fade = 1.0 - u
        out.append(dict(rot=10.0 * fade * math.sin(2.0 * math.pi * 3.0 * u),
                        sx=1.0 + 0.06 * fade, sy=1.0 - 0.03 * fade,
                        dx=3.0 * fade * math.sin(2.0 * math.pi * 3.2 * u)))
    return out


def anim_celebrate(n=22):
    """Two hops: stretched in the air, flattened on landing."""
    out = []
    for i in range(n):
        u = i / float(n - 1)
        hop = abs(math.sin(2.0 * math.pi * u))
        air = hop ** 0.7
        out.append(dict(dy=-46.0 * air,
                        sy=1.0 + 0.17 * air - 0.16 * (1.0 - air) ** 3,
                        sx=1.0 - 0.12 * air + 0.13 * (1.0 - air) ** 3,
                        rot=6.0 * math.sin(4.0 * math.pi * u)))
    return out


def anim_sad(n=18):
    """Wilts: leans over, settles down, and stays there."""
    out = []
    for i in range(n):
        t = (i / float(n - 1)) ** 0.7
        out.append(dict(sy=1.0 - 0.15 * t, sx=1.0 + 0.06 * t,
                        lean=0.20 * t, rot=3.0 * t, dy=5.0 * t))
    return out


def anim_think(n=24):
    """Rocking slowly from one side to the other, weighing it up."""
    out = []
    for i in range(n):
        b = _wave(i, n)
        out.append(dict(rot=7.0 * b, lean=0.05 * b,
                        sy=1.0 + 0.014 * _wave(i, n, cycles=2.0)))
    return out


# How finely the animations are sampled. Frames and frame rate are multiplied
# together, so a movement takes exactly as long as it did and is simply drawn at
# more points along the way. Raising it costs sheet size and nothing else; the
# poses are functions of time, so there is no extra work to author.
SMOOTHNESS = 2

# state, builder, frames, fps, loop -- both counts before SMOOTHNESS.
ANIMATIONS = [
    ("idle", anim_idle, 24, 12, True),
    ("talk", anim_talk, 12, 14, True),
    ("greet", anim_greet, 20, 16, False),
    ("idea", anim_idea, 18, 16, False),
    ("alert", anim_alert, 18, 20, False),
    ("celebrate", anim_celebrate, 22, 16, False),
    ("sad", anim_sad, 18, 10, False),
    ("think", anim_think, 24, 10, True),
    ("leave", anim_leave, 16, 16, False),
]


# ---------------------------------------------------------------------------
# Writing a pack
# ---------------------------------------------------------------------------

def used_box(frames, size):
    """The smallest box holding every frame, so the cell can be cut to it."""
    box = None
    for frame in frames:
        b = frame.getbbox()
        if b is None:
            continue
        box = b if box is None else (min(box[0], b[0]), min(box[1], b[1]),
                                     max(box[2], b[2]), max(box[3], b[3]))
    if box is None:
        raise SystemExit("every frame came out empty")
    return (max(0, box[0] - CELL_MARGIN), max(0, box[1] - CELL_MARGIN),
            min(size, box[2] + CELL_MARGIN), min(size, box[3] + CELL_MARGIN))


def write_sheet(pack_dir, state, frames, box):
    cell_w, cell_h = box[2] - box[0], box[3] - box[1]
    cols = min(COLS, len(frames))
    rows = int(math.ceil(len(frames) / float(cols)))
    sheet = Image.new("RGBA", (cols * cell_w, rows * cell_h), (0, 0, 0, 0))
    for i, frame in enumerate(frames):
        sheet.paste(frame.crop(box), ((i % cols) * cell_w, (i // cols) * cell_h))
    sheet.save(os.path.join(pack_dir, state + ".png"))
    return cols


def write_sounds(pack_dir, spec, clips):
    """Writes sounds/*.wav and returns {group: "key1|key2|..."} for the manifest.

    A group is written out numbered even when it holds one clip, so that adding a
    second later does not rename the first.
    """
    groups = spec.get("sounds") or {}
    if not groups:
        return {}

    sounds_dir = os.path.join(pack_dir, "sounds")
    if not os.path.isdir(sounds_dir):
        os.makedirs(sounds_dir)

    written = {}
    for group in sorted(groups):
        keys = []
        for i, name in enumerate(groups[group]):
            key = "%s%d" % (group, i + 1)
            rate, channels, pcm = read_sound(clips[name])
            write_wav(os.path.join(sounds_dir, key + ".wav"), rate, channels, pcm)
            keys.append(key)
            print("    %-10s %-18s %4.2fs" % (key, name, len(pcm) / float(rate)))
        written[group] = "|".join(keys)
    return written


def write_manifest(pack_dir, spec, sheets, cell_w, cell_h, sounds):
    lines = [
        "# Character pack manifest -- see ../README.md for the full format.",
        "# Built by tools/extract_besiege_art.py from the game's own files.",
        "",
        "name = %s" % spec["name"],
        "author = Spiderling (Besiege), animated by tools/extract_besiege_art.py",
        "description = %s" % spec["description"],
        "",
        "# Size of one animation cell inside the sheets, in pixels. Bigger than",
        "# the character: the cell has to hold its jumps as well as its rest.",
        "cell_width = %d" % cell_w,
        "cell_height = %d" % cell_h,
        "# On-screen size of the cell at UI scale 1, chosen so the character",
        "# itself stands about %d pixels tall." % int(ON_SCREEN_HEIGHT),
        "draw_width = %d" % int(round(cell_w * ON_SCREEN_HEIGHT / ART_HEIGHT)),
        "draw_height = %d" % int(round(cell_h * ON_SCREEN_HEIGHT / ART_HEIGHT)),
        "",
        "preview = preview.png",
        "",
        "# No bubble or button art: a pack that ships none borrows the bundled",
        "# Clippo pack's, which is what the downloaded agents do as well.",
        "",
        "# anim <state> = <file>, frames=<n>, cols=<n>, fps=<n>, loop=<true|false>",
    ]
    if sounds:
        lines.append("# sound=<key|key|...> picks one of the pack's sounds/ files at")
        lines.append("# random, and plays it as frame sound_frame comes up.")
    for state, builder, frames, fps, loop in ANIMATIONS:
        count, cols = sheets[state]
        line = ("anim %s = %s.png, frames=%d, cols=%d, fps=%d, loop=%s"
                % (state, state, count, cols, fps * SMOOTHNESS,
                   "true" if loop else "false"))
        group = (spec.get("plays") or {}).get(state)
        if group and group in sounds:
            line += ", sound=%s, sound_frame=%d" % (sounds[group], SOUND_FRAME)
        lines.append(line)
    lines.append("")
    with open(os.path.join(pack_dir, "character.txt"), "w") as fh:
        fh.write("\n".join(lines))


def build(folder, spec, tex, clips):
    pack_dir = os.path.join(CHARACTERS_DIR, folder)
    if not os.path.isdir(pack_dir):
        os.makedirs(pack_dir)

    rest = rest_pose(texture_pixels(tex))

    # The selector shows this, so it wants the character rather than the cell:
    # trimmed back to its own edges and scaled to something a row can hold.
    preview = rest.crop(rest.getbbox())
    preview.thumbnail((128, 128), Image.LANCZOS)
    preview.save(os.path.join(pack_dir, "preview.png"))

    # Every frame first, then the box that holds all of them: a cell cut to fit
    # one animation would clip the next.
    rendered = [(state, [transform(rest, **pose)
                         for pose in builder(frames * SMOOTHNESS)])
                for state, builder, frames, fps, loop in ANIMATIONS]
    box = used_box([f for _, frames in rendered for f in frames], WORK)
    cell_w, cell_h = box[2] - box[0], box[3] - box[1]

    sheets = {}
    for state, frames in rendered:
        sheets[state] = (len(frames), write_sheet(pack_dir, state, frames, box))
        print("    %-10s %2d frames" % (state, len(frames)))

    sounds = write_sounds(pack_dir, spec, clips)

    write_manifest(pack_dir, spec, sheets, cell_w, cell_h, sounds)
    print("  -> %s  (cell %dx%d)" % (pack_dir, cell_w, cell_h))


def main(argv):
    wanted = [a for a in argv if not a.startswith("-")] or list(CHARACTERS)
    unknown = [w for w in wanted if w not in CHARACTERS]
    if unknown:
        sys.exit("Unknown character(s): %s. Known: %s"
                 % (", ".join(unknown), ", ".join(sorted(CHARACTERS))))

    besiege = find_besiege()
    if not besiege:
        sys.exit("Could not find Besiege. Set BESIEGE_DIR to your install directory.")
    assets = os.path.join(besiege, "Besiege_Data", ASSET_FILE)
    print("Besiege: %s" % besiege)

    textures = set(CHARACTERS[w]["texture"] for w in wanted)
    clips = set(name for w in wanted
                for group in (CHARACTERS[w].get("sounds") or {}).values()
                for name in group)

    if "--list" in argv:
        for folder in wanted:
            spec = CHARACTERS[folder]
            print("  %-10s <- %s" % (folder, spec["texture"]))
            for group in sorted(spec.get("sounds") or {}):
                print("  %-10s    %-8s %s"
                      % ("", group, ", ".join(spec["sounds"][group])))
        return 0

    found, found_clips = find_assets(assets, textures, clips)
    missing = (textures - set(found)) | (clips - set(found_clips))
    if missing:
        sys.exit("Not in %s: %s. Is this a different version of Besiege?"
                 % (ASSET_FILE, ", ".join(sorted(missing))))

    for folder in wanted:
        spec = CHARACTERS[folder]
        print("%s:" % folder)
        build(folder, spec, found[spec["texture"]], found_clips)

    print("\nPick them in the assistant's options window, under Character.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
