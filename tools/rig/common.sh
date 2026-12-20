# Shared by the rig scripts. Source it; do not run it.
# The rig is a private copy of the game's Mono build and its own Wine prefix (default ~/ff-rig),
# so nothing here may ever point into Steam's own folders.

APP_ID=1044720
STEAM_ROOT="$HOME/Library/Application Support/Steam"
STEAM_GAME="$STEAM_ROOT/steamapps/common/Farthest Frontier/Farthest Frontier (Mono)"
EXE_NAME="Farthest Frontier.exe"
MOD_NAME=FarthestSight
DEV_PORT="${FS_DEV_PORT:-8781}"
DEV_URL="http://127.0.0.1:$DEV_PORT"

die() { echo "error: $*" >&2; exit 1; }

# refuse_steam <path>: die when the path is inside Steam's folder.
refuse_steam() {
  steam=$(cd "$STEAM_ROOT" 2>/dev/null && pwd -P || echo "$STEAM_ROOT")
  case "$1/" in
    "$steam"/*|*/steamapps/*|*/Steam/*) die "refusing a path under Steam's folder: $1" ;;
  esac
}

# rig_path <arg>: print the absolute rig path, refusing anything under Steam's folder.
rig_path() {
  [ -n "${1:-}" ] || die "give the rig path, for example: $0 ~/ff-rig"
  [ -d "$1" ] || die "no such folder: $1"
  rig=$(cd "$1" && pwd -P)
  refuse_steam "$rig"
  [ -f "$rig/game/$EXE_NAME" ] || die "$rig/game is not a copy of the game (run setup.sh first)"
  printf '%s\n' "$rig"
}

rig_mods_dir() { printf '%s\n' "$1/game/Mods"; }
rig_data_dir() { printf '%s\n' "$1/game/UserData/$MOD_NAME"; }
rig_prefix() { printf '%s\n' "$1/compatdata/$APP_ID/pfx"; }
# The game keeps its saves in Saved Games (it moved them out of AppData/LocalLow in an update).
rig_saves_dir() { printf '%s\n' "$1/compatdata/$APP_ID/pfx/drive_c/users/steamuser/Saved Games/Farthest Frontier"; }

# The rig's game processes, if any. Wine shows the path with Z: and backslashes, the launcher
# shows the Mac path, so match the rig's full path with either separator. The owner's game never matches.
rig_pids() {
  pattern=$(printf '%s' "$1/game/$EXE_NAME" | sed -e 's/[.[\*^$()+?{|]/\\&/g' -e 's#/#[/\\\\]#g')
  pgrep -f "$pattern" 2>/dev/null || true
}

rig_running() { [ -n "$(rig_pids "$1")" ]; }

# Any copy of the game at all, the owner's included: both would attach to Steam as the same game.
any_game_running() { pgrep -f "Farthest Frontier.exe" >/dev/null 2>&1; }

# dev_up <rig>: the dev server answers AND it is this rig's game. Another copy of the game with a
# debug build would answer on the same port; nothing here may ever talk to it.
dev_up() {
  curl -s -m 2 "$DEV_URL/health" 2>/dev/null | grep '^mod folder: ' | tr '\\' '/' | grep -qF "$1/game/"
}
