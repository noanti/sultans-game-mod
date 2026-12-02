#!/bin/zsh
set -eu

plugin_dir="${0:A:h:h:h}"
runtime_root="${SULTAN_EQUIPMENT_RUNTIME:-$plugin_dir/.runtime}"
download_root="/tmp/sultan-equipment-downloads"
revision="463074f78ed86779cd5c72b5b3708fd1277ddbca"
reference="$download_root/fm26-player-export-macos-$revision"

[[ "$(uname -s)" == Darwin && "$(uname -m)" == arm64 ]] || {
    print -u2 "This loader is for native Apple Silicon macOS."
    exit 1
}
command -v dotnet >/dev/null || {
    print -u2 "Install a .NET SDK before preparing the runtime."
    exit 1
}
mkdir -p "$download_root" "$runtime_root/BepInEx/core" "$runtime_root/dotnet"
if [[ ! -d "$reference" ]]; then
    curl -fL --retry 3 \
        "https://codeload.github.com/DadMych/fm26-player-export-macos/tar.gz/$revision" \
        -o "$download_root/reference.tar.gz"
    tar -xzf "$download_root/reference.tar.gz" -C "$download_root"
fi
# Copy the loader only; the reference project's installer and FM plugins are unused.
cp -R "$reference/dist/bepinex-core/." "$runtime_root/BepInEx/core/"
cp "$reference/dist/dotnet-extras/"*.dll "$runtime_root/BepInEx/core/"
cp "$reference/libdoorstop.dylib" "$runtime_root/"
cp "$reference/libdobby.arm64.dylib" "$runtime_root/BepInEx/core/libdobby.dylib"
cp "$reference/NOTICE.md" "$runtime_root/THIRD-PARTY-NOTICE.md"
cp "$reference/LICENSE" "$runtime_root/REFERENCE-LICENSE"
if [[ ! -f "$runtime_root/dotnet/libcoreclr.dylib" ]]; then
    curl -fL --retry 3 \
        "https://builds.dotnet.microsoft.com/dotnet/Runtime/6.0.7/dotnet-runtime-6.0.7-osx-arm64.tar.gz" \
        -o "$download_root/dotnet-runtime.tar.gz"
    mkdir -p "$download_root/dotnet"
    tar -xzf "$download_root/dotnet-runtime.tar.gz" -C "$download_root/dotnet"
    cp -R "$download_root/dotnet/shared/Microsoft.NETCore.App/6.0.7/." "$runtime_root/dotnet/"
fi
DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet build "$plugin_dir/runtime-patcher/RuntimePatcher.csproj" \
    --nologo -p:MSBuildProjectExtensionsPath=/tmp/sultan-equipment-runtime-patcher/obj/ \
    -p:BaseIntermediateOutputPath=/tmp/sultan-equipment-runtime-patcher/obj/ \
    -p:RuntimeRoot="$runtime_root"
DOTNET_ROLL_FORWARD=Major dotnet /tmp/sultan-equipment-runtime-patcher/bin/net6.0/RuntimePatcher.dll \
    "$runtime_root/BepInEx/core/BepInEx.Preloader.Core.dll"
print "Runtime ready. Start development/macos/launch.sh; interop assemblies are generated locally on first boot."
