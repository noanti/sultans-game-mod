#!/bin/zsh
set -eu

plugin_dir="${0:A:h:h:h}"
runtime_root="${SULTAN_EQUIPMENT_RUNTIME:-$plugin_dir/.runtime}"
game_app="${SULTAN_GAME_APP:-$HOME/Library/Application Support/Steam/steamapps/common/Sultan's Game/Sultan's Game.app}"
debug_app="$runtime_root/Sultan Equipment Debug.app"
debug_executable="$debug_app/Contents/MacOS/Sultan's Game"

if [[ ! -f "$runtime_root/BepInEx/core/BepInEx.Unity.IL2CPP.dll" ]]; then
    print -u2 "Missing plugin runtime: $runtime_root"
    exit 1
fi

mkdir -p "$debug_app/Contents/MacOS" "$runtime_root/BepInEx/plugins" "$runtime_root/BepInEx/config"
# Unity's log listener injects a class, unsupported by this game's arm64 build.
loader_config="$runtime_root/BepInEx/config/BepInEx.cfg"
touch "$loader_config"
if /usr/bin/grep -q '^\[Logging\][[:space:]]*$' "$loader_config"; then
    /usr/bin/sed -i '' -E '/^[[:space:]]*UnityLogListening[[:space:]]*=/d; /^\[Logging\][[:space:]]*$/a\
UnityLogListening = false
' "$loader_config"
else
    print -r -- $'\n[Logging]\nUnityLogListening = false' >> "$loader_config"
fi
# The game reapplies these PlayerPrefs after processing Unity's launch arguments.
defaults write local.sultan.equipmentdebug GameFullScreen -string Windowed
defaults write local.sultan.equipmentdebug GameResolution -string 1280x720
defaults write local.sultan.equipmentdebug "Screenmanager Fullscreen mode" -int 3
defaults write local.sultan.equipmentdebug "Screenmanager Resolution Width" -int 1280
defaults write local.sultan.equipmentdebug "Screenmanager Resolution Height" -int 720
open -a Steam
if [[ ! -f "$debug_executable" || "$game_app/Contents/MacOS/Sultan's Game" -nt "$debug_executable" ]]; then
    cp "$game_app/Contents/MacOS/Sultan's Game" "$debug_executable"
    cp "$game_app/Contents/Info.plist" "$debug_app/Contents/Info.plist"
    /usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier local.sultan.equipmentdebug" "$debug_app/Contents/Info.plist"
    /usr/libexec/PlistBuddy -c "Set :CFBundleName Sultan Equipment Debug" "$debug_app/Contents/Info.plist"
    codesign --force --sign - --entitlements "$plugin_dir/debug.entitlements.plist" "$debug_executable"
fi
for directory in Frameworks PlugIns Resources; do
    [[ -e "$debug_app/Contents/$directory" ]] || ln -s "$game_app/Contents/$directory" "$debug_app/Contents/$directory"
done
[[ -e "$runtime_root/Data" ]] || ln -s "$game_app/Contents/Resources/Data" "$runtime_root/Data"
[[ -e "$runtime_root/GameAssembly.dylib" ]] || ln -s "$game_app/Contents/Frameworks/GameAssembly.dylib" "$runtime_root/GameAssembly.dylib"
[[ -e "$debug_app/Contents/MacOS/Data" ]] || ln -s "$game_app/Contents/Resources/Data" "$debug_app/Contents/MacOS/Data"
[[ -e "$debug_app/Contents/MacOS/GameAssembly.dylib" ]] || ln -s "$game_app/Contents/Frameworks/GameAssembly.dylib" "$debug_app/Contents/MacOS/GameAssembly.dylib"

if [[ "${1:-}" == "--interop-only" ]]; then
    shift
else
    plugin_binary="$runtime_root/build/bin/net6.0/SultanEquipment.dll"
    cp "$plugin_binary" "$runtime_root/BepInEx/plugins/SultanEquipment.dll"
fi
cd "$runtime_root"
export DOORSTOP_ENABLED=1
export DOORSTOP_TARGET_ASSEMBLY="$runtime_root/BepInEx/core/BepInEx.Unity.IL2CPP.dll"
export DOORSTOP_CLR_RUNTIME_CORECLR_PATH="$runtime_root/dotnet/libcoreclr.dylib"
export DOORSTOP_CLR_CORLIB_DIR="$runtime_root/dotnet"
export SteamAppId=3117820 SteamGameId=3117820 SteamOverlayGameId=3117820
export DYLD_INSERT_LIBRARIES="$runtime_root/libdoorstop.dylib"
export DYLD_LIBRARY_PATH="$runtime_root:$runtime_root/dotnet"
exec "$debug_executable" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
    -logfile "$runtime_root/Player.log" "$@"
