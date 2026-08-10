#!/usr/bin/env bash
#
# Runs the headless tests for the parts of the mod that have no Unity dependency:
# the JSON reader and the clippy.js-compatible animator.
#
#   ./tools/run-tests.sh
#
# Uses Besiege's own compiler and Mono runtime, like tools/verify-build.sh.

set -euo pipefail
REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SRC_DIR="$REPO_DIR/ClippyAssistant/ClippyAssistantScripts"
BUILD_DIR="${TMPDIR:-/tmp}/besiege-clippy-build"

find_besiege() {
    if [[ -n "${BESIEGE_DIR:-}" ]]; then echo "$BESIEGE_DIR"; return; fi
    for dir in "$HOME/.steam/steam/steamapps/common/Besiege" \
               "$HOME/.local/share/Steam/steamapps/common/Besiege"; do
        [[ -f "$dir/Besiege_Data/Managed/mcs.dll" ]] && { echo "$dir"; return; }
    done
    local vdf="$HOME/.steam/steam/steamapps/libraryfolders.vdf"
    if [[ -f "$vdf" ]]; then
        while read -r lib; do
            [[ -f "$lib/steamapps/common/Besiege/Besiege_Data/Managed/mcs.dll" ]] && \
                { echo "$lib/steamapps/common/Besiege"; return; }
        done < <(grep -oE '"path"[[:space:]]+"[^"]+"' "$vdf" | sed -E 's/.*"([^"]+)"$/\1/')
    fi
    return 1
}

BESIEGE="$(find_besiege)" || { echo "Set BESIEGE_DIR to your Besiege install." >&2; exit 1; }
DATA="$BESIEGE/Besiege_Data"
export LIBMONO="$DATA/Mono/x86_64/libmono.so" MANAGED="$DATA/Managed" MONOETC="$DATA/Mono/etc"

mkdir -p "$BUILD_DIR"
for tool in besiegecc monohost; do
    if [[ ! -x "$BUILD_DIR/$tool" || "$REPO_DIR/tools/$tool.c" -nt "$BUILD_DIR/$tool" ]]; then
        gcc -O1 -o "$BUILD_DIR/$tool" "$REPO_DIR/tools/$tool.c" -ldl
    fi
done

"$BUILD_DIR/besiegecc" -target:exe -out:"$BUILD_DIR/tests.exe" -lib:"$MANAGED" \
    -r:UnityEngine.dll -r:System.dll -r:Assembly-CSharp.dll \
    "$SRC_DIR/Json.cs" "$SRC_DIR/AnimationClip.cs" "$SRC_DIR/TipTopics.cs" \
    "$SRC_DIR/TipLibrary.cs" "$SRC_DIR/CharacterPack.cs" "$SRC_DIR/AgentPack.cs" \
    "$SRC_DIR/TextConfig.cs" "$SRC_DIR/Log.cs" \
    "$SRC_DIR/KeyMarkup.cs" "$SRC_DIR/LevelWatch.cs" "$SRC_DIR/GameContext.cs" \
    "$REPO_DIR/tools/tests/AnimatorTests.cs" "$REPO_DIR/tools/tests/TopicTests.cs" \
    "$REPO_DIR/tools/tests/KeyMarkupTests.cs" "$REPO_DIR/tools/tests/WatchTests.cs" >/dev/null

TARGET_ASM="$BUILD_DIR/tests.exe" "$BUILD_DIR/monohost" "$REPO_DIR/ClippyAssistant/Tips"

# Every [key:...] in a tip has to name a control the game actually has, or the
# tip prints the name instead of a key. The game writes its whole scheme to
# Controls.xml, so that file is the list to check against -- entry names in it
# are the same ones ControlScheme exposes at runtime.
CONTROLS="$DATA/Controls.xml"
if [[ -f "$CONTROLS" ]] && command -v python3 >/dev/null 2>&1; then
    python3 - "$CONTROLS" "$REPO_DIR/ClippyAssistant/Tips" <<'PY'
import glob, os, re, sys, xml.etree.ElementTree as ET

controls, tips = sys.argv[1], sys.argv[2]
known = set()
for category in ET.parse(controls).getroot():
    for entry in category.findall('ControlEntry'):
        known.add((category.tag + '/' + entry.get('Name')).lower())

bad = []
used = 0
for path in sorted(glob.glob(os.path.join(tips, '*.txt'))):
    for number, line in enumerate(open(path), 1):
        if line.lstrip().startswith('#'):
            continue
        for match in re.finditer(r'\[keys?:([^\]]+)\]', line):
            name = match.group(1).strip()
            used += 1
            if name.lower().startswith('mod/'):
                continue          # the mod's own keys, declared in Mod.xml
            if name.lower() not in known:
                bad.append('%s:%d  %s' % (os.path.basename(path), number, name))

print()
print('Tip keybindings')
for problem in bad:
    print('  FAIL  ' + problem + ' is not a control Besiege has')
if not bad:
    print('  PASS  all %d key references resolve' % used)
sys.exit(1 if bad else 0)
PY
fi
