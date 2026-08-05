#!/usr/bin/env bash
#
# Compiles the mod's C# with Besiege's OWN compiler, without launching the game.
#
#   ./tools/verify-build.sh
#
# Why this exists: the mod ships as a ScriptAssembly, so Besiege compiles it at
# load time. If that compile fails badly enough the game dies during startup --
# and because you cannot then reach the mods menu, you are locked out of Besiege
# until the mod folder is removed. Run this after every C# edit.
#
# It works by loading the game's own libmono.so and calling
# Mono.CSharp.CompilerCallableEntryPoint.InvokeCompiler in mcs.dll, which is the
# exact code path the game uses. Needs gcc (once, to build the host).
#
# Set BESIEGE_DIR if your install is not auto-detected.

set -euo pipefail

REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SRC_DIR="$REPO_DIR/ClippyAssistant/ClippyAssistantScripts"
BUILD_DIR="${TMPDIR:-/tmp}/besiege-clippy-build"

find_besiege() {
    if [[ -n "${BESIEGE_DIR:-}" ]]; then echo "$BESIEGE_DIR"; return; fi
    local candidates=(
        "$HOME/.steam/steam/steamapps/common/Besiege"
        "$HOME/.local/share/Steam/steamapps/common/Besiege"
    )
    local vdf="$HOME/.steam/steam/steamapps/libraryfolders.vdf"
    if [[ -f "$vdf" ]]; then
        while read -r lib; do candidates+=("$lib/steamapps/common/Besiege"); done \
            < <(grep -oE '"path"[[:space:]]+"[^"]+"' "$vdf" | sed -E 's/.*"([^"]+)"$/\1/')
    fi
    for dir in "${candidates[@]}"; do
        [[ -f "$dir/Besiege_Data/Managed/mcs.dll" ]] && { echo "$dir"; return; }
    done
    return 1
}

if ! BESIEGE="$(find_besiege)"; then
    echo "Could not find Besiege. Set BESIEGE_DIR to your install directory." >&2
    exit 1
fi

DATA="$BESIEGE/Besiege_Data"
export LIBMONO="$DATA/Mono/x86_64/libmono.so"
export MANAGED="$DATA/Managed"
export MONOETC="$DATA/Mono/etc"

mkdir -p "$BUILD_DIR"
HOST="$BUILD_DIR/besiegecc"
if [[ ! -x "$HOST" || "$REPO_DIR/tools/besiegecc.c" -nt "$HOST" ]]; then
    echo "Building compiler host..."
    gcc -O1 -o "$HOST" "$REPO_DIR/tools/besiegecc.c" -ldl
fi

echo "Compiling $(ls "$SRC_DIR"/*.cs | wc -l) source files with Besiege's compiler..."
set +e
"$HOST" -target:library -out:"$BUILD_DIR/ClippyAssistantScripts.dll" -lib:"$MANAGED" \
    -r:UnityEngine.dll -r:UnityEngine.UI.dll -r:Assembly-CSharp.dll \
    -r:Assembly-CSharp-firstpass.dll -r:System.dll -r:System.Core.dll \
    "$SRC_DIR"/*.cs
rc=$?
set -e

if [[ $rc -ne 0 ]]; then
    cat >&2 <<'EOF'

Build FAILED. Do not launch Besiege with this code -- fix it first.

If the output above shows a SIGSEGV inside Mono.CSharp rather than a normal
compile error, you have hit a construct this old compiler cannot handle. The one
known case is any `enum` declaration; use int constants instead. See
docs/MODDING-NOTES.md.
EOF
    exit $rc
fi

echo "Build OK -> $BUILD_DIR/ClippyAssistantScripts.dll"
echo "(That output is only a check. The game compiles the .cs files itself.)"
