#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
package=build/local.aura.wallpaper
mkdir -p build
stage=$(mktemp -d build/aura.XXXXXXXX)
trap 'rm -rf "$stage"' EXIT
cp -R plasma/. "$stage/"
cp -R ui "$stage/contents/ui/web"
version=$(sha256sum ui/*.js ui/*.mjs ui/index.html ui/style.css | sha256sum | cut -d' ' -f1)
sed -i "s/const rendererVersion='development'/const rendererVersion='$version'/" "$stage/contents/ui/web/plasma.js"
cp *LICENSE*.txt *license*.txt NOTICE.txt ONNX-notices.txt "$stage/"
rm -rf "$package"
mv "$stage" "$package"
echo "Built $package"
if [[ ${1:-} == --install ]]; then
    action=--install
    if [[ -d ${XDG_DATA_HOME:-$HOME/.local/share}/plasma/wallpapers/local.aura.wallpaper ]]; then
        action=--upgrade
    fi
    kpackagetool6 --type Plasma/Wallpaper "$action" "$PWD/$package"
fi
