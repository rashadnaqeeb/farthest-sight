#!/bin/sh
# Build the test rig: a private copy of the game's Mono build and its own Wine prefix, with the
# prefix's audio switched off and MelonLoader's console window and start screen off. Each step is
# skipped when already done, so it is safe to run again.
#   tools/rig/setup.sh [rig path]        (default ~/ff-rig)
# The game copy is an APFS clone: seconds, and almost no disk space.
# The prefix is made by NotProton on the first launch; run setup.sh again after that launch so
# the audio switch lands in it (launch.sh refuses to start a prefix that still has audio).
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"

rig="${1:-$HOME/ff-rig}"
mkdir -p "$rig"
rig=$(cd "$rig" && pwd -P)
refuse_steam "$rig"
mkdir -p "$rig/compatdata/$APP_ID" "$rig/saves" "$rig/logs"

if [ ! -e "$rig/game" ]; then
  [ -f "$STEAM_GAME/$EXE_NAME" ] || die "no Mono build at $STEAM_GAME"
  cp -cR "$STEAM_GAME" "$rig/game"
  rm -f "$rig/game/Mods/"*.dll
  rm -rf "$rig/game/UserData/$MOD_NAME"
  echo "cloned the Mono build"
fi

# MelonLoader: no console window (it would be one more window on the owner's screen), no start screen.
cfg="$rig/game/UserData/Loader.cfg"
if [ -f "$cfg" ]; then
  sed -i '' -e 's/^hide_console = .*/hide_console = true/' -e 's/^disable_start_screen = .*/disable_start_screen = true/' "$cfg"
fi

# No audio driver in the rig prefix: the game gets no sound device at all. (An empty driver list
# is Wine's documented way.) The prefix exists only after the first launch.
user_reg="$(rig_prefix "$rig")/user.reg"
if [ -f "$user_reg" ] && ! grep -q '^\[Software\\\\Wine\\\\Drivers\]' "$user_reg"; then
  printf '\n[Software\\\\Wine\\\\Drivers] %s\n#time=1dc0000000000000\n"Audio"=""\n' "$(date +%s)" >> "$user_reg"
  echo "switched the prefix's audio driver off"
fi

echo "rig ready at $rig"
