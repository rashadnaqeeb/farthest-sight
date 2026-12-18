#!/bin/sh
# Decompile the game's code into decompiled/ (gitignored). Run after every game update.
#   tools/decompile.sh [game folder]
# The game folder defaults to the Steam install. Only the Mono build's managed assemblies are read.
set -e
here=$(cd "$(dirname "$0")/.." && pwd)
game="${1:-$HOME/Library/Application Support/Steam/steamapps/common/Farthest Frontier}"
managed="$game/Farthest Frontier (Mono)/Farthest Frontier_Data/Managed"
[ -f "$managed/Assembly-CSharp.dll" ] || { echo "error: no Mono build at $game" >&2; exit 1; }
command -v ilspycmd >/dev/null || { echo "error: ilspycmd not found (dotnet tool install -g ilspycmd)" >&2; exit 1; }
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"

out="$here/decompiled"
rm -rf "$out"
mkdir -p "$out"
for asm in Assembly-CSharp Assembly-CSharp-firstpass; do
	echo "decompiling $asm"
	ilspycmd -p -o "$out/$asm" -r "$managed" "$managed/$asm.dll" > "$out/$asm.log" 2>&1
done
# The game's version, as MelonLoader reports it, if the game has run since the update.
log="$game/Farthest Frontier (Mono)/MelonLoader/Latest.log"
if [ -f "$log" ]; then grep -m1 "Game Version" "$log" | sed 's/^\[[^]]*\] //' > "$out/VERSION"; fi
find "$out" -name '*.cs' | wc -l | xargs echo "files:"
