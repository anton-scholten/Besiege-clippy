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
    "$REPO_DIR/tools/tests/AnimatorTests.cs" "$REPO_DIR/tools/tests/TopicTests.cs" >/dev/null

TARGET_ASM="$BUILD_DIR/tests.exe" "$BUILD_DIR/monohost"
