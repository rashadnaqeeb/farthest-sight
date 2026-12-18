#!/bin/sh
# Copy the built mod into the rig. A build never does this itself.
#   tools/rig/deploy.sh <rig path> [--module-only]
# Build first: dotnet build. Then, with the game running, a module-only deploy followed by
#   curl -X POST --data '' http://127.0.0.1:8781/reload
# swaps the new module in without a restart. A full deploy needs the game stopped (MelonLoader
# holds the host dll open while it runs).
# Every deploy writes the markers that switch the dev server on, mute speech and game audio
# from the first frame, and cap the frame rate at 30. The rig never speaks aloud.
set -e
here=$(cd "$(dirname "$0")" && pwd)
. "$here/common.sh"
repo=$(cd "$here/../.." && pwd)

rig=$(rig_path "${1:-}")
shift
config=Debug
module_only=0
for arg in "$@"; do
  case $arg in
    --module-only) module_only=1 ;;
    *) die "unknown option $arg" ;;
  esac
done

stage="$repo/build/$config"
[ -f "$stage/$MOD_NAME.dll" ] && [ -f "$stage/module/$MOD_NAME.Module.dll" ] \
  || die "nothing staged in $stage: run dotnet build first"

data=$(rig_data_dir "$rig")
mkdir -p "$data/module"

# The module is loaded from bytes and never locked: always safe to overwrite.
cp -f "$stage/module/$MOD_NAME.Module.dll" "$data/module/"
if [ -f "$stage/module/$MOD_NAME.Module.pdb" ]; then cp -f "$stage/module/$MOD_NAME.Module.pdb" "$data/module/"; fi

# Assets: the string tables and sounds.
if [ -d "$repo/assets" ]; then
  rsync -a --delete "$repo/assets/" "$data/assets/"
fi

if [ "$module_only" = 0 ]; then
  if rig_running "$rig"; then die "the rig game is running: stop it first, or use --module-only"; fi
  cp -f "$stage/$MOD_NAME.dll" "$(rig_mods_dir "$rig")/"
  cp -f "$repo/vendor/prism.dll" "$repo/vendor/loadstar.dll" "$data/"
  # The dev server's C# evaluator. MelonLoader resolves UserLibs for every mod.
  if [ "$config" = Debug ]; then cp -f "$repo/vendor/Mono.CSharp.dll" "$rig/game/UserLibs/"; fi
  # Sommelier's forwarder sits beside prism.dll, as `sommelier patch` would put it. It only
  # speaks when a Sommelier helper is running, which the rig's launch script never starts,
  # and launch.sh points it at a port where none listens.
  bridge="$HOME/Library/Application Support/Sommelier/win/x64/prism_orca_bridge.dll"
  if [ -f "$bridge" ]; then cp -f "$bridge" "$data/"; fi
fi

# Only debug builds go to the rig: a release build has no mute and no dev server.
if [ "$config" = Debug ]; then
  : > "$data/dev-server"
  : > "$data/dev-mute"
  echo 30 > "$data/dev-fps"   # the rig runs in the background: keep it off the owner's GPU
fi

echo "deployed $config to $rig/game$( [ "$module_only" = 1 ] && echo ' (module and assets only)')"
