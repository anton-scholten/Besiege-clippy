#!/usr/bin/env python3
"""Download the clippy.js agents and install them as character packs.

    python3 tools/fetch_agents.py                 # all agents
    python3 tools/fetch_agents.py Clippy Merlin   # just these
    python3 tools/fetch_agents.py --list          # show what is available

For each agent this writes:

    ClippyAssistant/Characters/<Agent>/
        agent.js         animation data, copied as-is
        map.png          sprite sheet, copied as-is
        sounds/<key>.ogg one file per sound

The sounds ship inside sounds-ogg.js as base64 data URIs, which Unity cannot
load directly; they are decoded here into real .ogg files so the mod can hand
them to Besiege's resource loader at runtime.

The agent artwork and sounds are Microsoft's Office Assistant assets (the
clippy.js project unpacked them from Microsoft Agent; only its library code is
MIT). This script fetches them from the public repository onto your own machine.
They are deliberately kept out of version control -- see .gitignore -- so that
publishing this mod does not redistribute them.
"""

import base64
import io
import os
import re
import sys
import tarfile
import urllib.request

REPO = "clippyjs/clippy.js"
TARBALL = "https://codeload.github.com/%s/tar.gz/refs/heads/master" % REPO

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
CHARACTERS_DIR = os.path.join(ROOT, "ClippyAssistant", "Characters")

# 'key':'data:audio/ogg;base64,....'
SOUND_RE = re.compile(r"""['"]([\w-]+)['"]\s*:\s*['"]data:audio/[\w-]+;base64,([A-Za-z0-9+/=]+)['"]""")


def download(url):
    request = urllib.request.Request(url, headers={"User-Agent": "besiege-clippy-installer"})
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


def collect(tar):
    """Group the archive's agent files by agent name."""
    agents = {}
    for member in tar.getmembers():
        if not member.isfile():
            continue
        parts = member.name.split("/")
        # <repo>-master/agents/<Agent>/<file>
        if len(parts) < 4 or parts[1] != "agents":
            continue
        agents.setdefault(parts[2], {})[parts[3]] = member
    return agents


def extract_sounds(text):
    """Decode the base64 data URIs in a sounds-*.js file into {key: bytes}."""
    sounds = {}
    for key, payload in SOUND_RE.findall(text):
        try:
            sounds[key] = base64.b64decode(payload)
        except Exception as exc:
            print("      ! sound %s: %s" % (key, exc))
    return sounds


def install(tar, name, files):
    target = os.path.join(CHARACTERS_DIR, name)
    os.makedirs(target, exist_ok=True)

    if "agent.js" not in files or "map.png" not in files:
        print("  %-10s skipped (missing agent.js or map.png)" % name)
        return False

    for filename in ("agent.js", "map.png"):
        with tar.extractfile(files[filename]) as src:
            data = src.read()
        with open(os.path.join(target, filename), "wb") as out:
            out.write(data)

    # Prefer ogg: Unity decodes it natively on every desktop platform, mp3 does not.
    sound_count = 0
    for candidate in ("sounds-ogg.js", "sounds-mp3.js"):
        if candidate not in files:
            continue
        with tar.extractfile(files[candidate]) as src:
            text = src.read().decode("utf-8", errors="replace")
        sounds = extract_sounds(text)
        if not sounds:
            continue

        extension = ".ogg" if "ogg" in candidate else ".mp3"
        sounds_dir = os.path.join(target, "sounds")
        os.makedirs(sounds_dir, exist_ok=True)
        for key, blob in sounds.items():
            with open(os.path.join(sounds_dir, key + extension), "wb") as out:
                out.write(blob)
        sound_count = len(sounds)
        break

    size = os.path.getsize(os.path.join(target, "map.png")) // 1024
    print("  %-10s installed  (map.png %d KB, %d sounds)" % (name, size, sound_count))
    return True


def main(argv):
    wanted = [a for a in argv if not a.startswith("-")]
    list_only = "--list" in argv

    print("Fetching %s ..." % REPO)
    try:
        blob = download(TARBALL)
    except Exception as exc:
        print("Could not download the agents: %s" % exc, file=sys.stderr)
        print("Check your connection, or install agents by hand -- see "
              "ClippyAssistant/Characters/README.md", file=sys.stderr)
        return 1

    with tarfile.open(fileobj=io.BytesIO(blob), mode="r:gz") as tar:
        agents = collect(tar)
        if not agents:
            print("No agents found in the archive.", file=sys.stderr)
            return 1

        if list_only:
            print("Available agents: %s" % ", ".join(sorted(agents)))
            return 0

        names = wanted if wanted else sorted(agents)
        unknown = [n for n in names if n not in agents]
        for n in unknown:
            print("  %-10s not in the repository (available: %s)"
                  % (n, ", ".join(sorted(agents))))
        names = [n for n in names if n in agents]

        print("Installing %d agent(s) into %s" % (len(names), CHARACTERS_DIR))
        installed = sum(1 for n in names if install(tar, n, agents[n]))

    print("\nDone. Select a character by right-clicking the assistant in game.")
    return 0 if installed else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
