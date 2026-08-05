#!/usr/bin/env bash
#
# Installs the mod into Besiege's Mods folder.
#
#   ./tools/install.sh            symlink the mod (best for development -- edits
#                                 to tips and .cs files are picked up on restart)
#   ./tools/install.sh --copy     copy the mod instead (for handing it to someone)
#   ./tools/install.sh --uninstall
#
# By default this also downloads the clippy.js agents (Clippy, Merlin, Rover, ...)
# and installs them as character packs, decoding their sounds into .ogg files.
# Pass --no-agents to skip that, or run tools/fetch_agents.py yourself to pick
# individual agents. Those assets are Microsoft's Office Assistant artwork and
# sounds; they are fetched to your machine and kept out of version control.
#
# Set BESIEGE_DIR to point at your install if it is not auto-detected, e.g.
#   BESIEGE_DIR="$HOME/.steam/steam/steamapps/common/Besiege" ./tools/install.sh

set -euo pipefail

REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
MOD_NAME="ClippyAssistant"
SRC="$REPO_DIR/$MOD_NAME"

find_besiege() {
    if [[ -n "${BESIEGE_DIR:-}" ]]; then
        echo "$BESIEGE_DIR"
        return
    fi

    local candidates=(
        "$HOME/.steam/steam/steamapps/common/Besiege"
        "$HOME/.local/share/Steam/steamapps/common/Besiege"
        "$HOME/Library/Application Support/Steam/steamapps/common/Besiege"
    )
    # Any additional Steam library folders configured on this machine.
    local vdf="$HOME/.steam/steam/steamapps/libraryfolders.vdf"
    if [[ -f "$vdf" ]]; then
        while read -r lib; do
            candidates+=("$lib/steamapps/common/Besiege")
        done < <(grep -oE '"path"[[:space:]]+"[^"]+"' "$vdf" | sed -E 's/.*"([^"]+)"$/\1/')
    fi

    for dir in "${candidates[@]}"; do
        if [[ -d "$dir/Besiege_Data/Mods" ]]; then
            echo "$dir"
            return
        fi
    done
    return 1
}

if ! BESIEGE="$(find_besiege)"; then
    echo "Could not find Besiege. Set BESIEGE_DIR to your install directory." >&2
    exit 1
fi

MODS="$BESIEGE/Besiege_Data/Mods"
DEST="$MODS/$MOD_NAME"
echo "Besiege:  $BESIEGE"
echo "Mods dir: $MODS"

# Agents are fetched by default; --no-agents opts out.
FETCH_AGENTS=1
ARGS=()
for arg in "$@"; do
    case "$arg" in
        --no-agents) FETCH_AGENTS=0 ;;
        *) ARGS+=("$arg") ;;
    esac
done
set -- "${ARGS[@]+"${ARGS[@]}"}"

case "${1:-}" in
    --uninstall)
        FETCH_AGENTS=0
        if [[ -L "$DEST" ]]; then
            rm "$DEST"
            echo "Removed symlink $DEST"
        elif [[ -d "$DEST" ]]; then
            rm -rf "$DEST"
            echo "Removed $DEST"
        else
            echo "Nothing installed at $DEST"
        fi
        exit 0
        ;;
    --copy)
        rm -rf "$DEST"
        cp -r "$SRC" "$DEST"
        echo "Copied mod to $DEST"
        ;;
    "")
        # Replace whatever is there, then link.
        [[ -L "$DEST" ]] && rm "$DEST"
        [[ -d "$DEST" ]] && rm -rf "$DEST"
        ln -s "$SRC" "$DEST"
        echo "Linked $DEST -> $SRC"
        ;;
    *)
        echo "Unknown option: $1" >&2
        exit 1
        ;;
esac

if [[ $FETCH_AGENTS -eq 1 ]]; then
    echo
    if command -v python3 >/dev/null 2>&1; then
        python3 "$REPO_DIR/tools/fetch_agents.py" || \
            echo "Agent download failed; the mod still works with its built-in character." >&2
    else
        echo "python3 not found; skipping agent download." >&2
    fi
fi

cat <<'EOF'

Done. Next:
  1. Start Besiege and enable "Clippy Assistant" in the mods menu.
  2. Enter a level. The mod loads then (not at startup), and the assistant appears.
     No restart needed. It stays on screen afterwards, including on the main menu.
  3. In game: Ctrl+J toggles the assistant, Ctrl+L asks for a tip,
     right-click the character for options, drag it to move it.

Note: the mod ID is generated into Mod.xml the first time the game loads the mod.
If you installed with a symlink, that write lands in your working copy -- commit it,
it is meant to stay stable for the life of the mod.
EOF
