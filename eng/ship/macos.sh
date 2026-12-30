#!/usr/bin/env bash
# Makes an app for macOS from the folder that `dotnet publish -r osx-arm64` has written (or osx-x64). The driver for Vulkan is inside, so nobody needs the Vulkan SDK.
#
#   eng/ship/macos.sh <publish folder> <output folder> --program gallery --name Gallery --id com.example.gallery --version 1.2.0 --icon icon.png
#
#   --program   The file name of the program in the publish folder
#   --name      The name that the user sees, in the Finder and in the menu of the app
#   --id        The AppId of the ApplicationInfo
#   --version   Three numbers
#   --icon      A PNG with 512 x 512 pixels or more, as wide as high
#   --license   The license of something else in the app. It can be given several times.
#   --driver    Another library with Vulkan than MoltenVK, such as the one of a Vulkan SDK. Name its license with --license.
#   --sign      The name of a certificate, or - for a signature without one. Without this option nothing is signed.
set -euo pipefail

# The official release of MoltenVK. Take the hash of a new one from a file that you have checked, and try the app with it.
moltenvk=1.4.2
moltenvk_sha256=f95765a6229cb7b915990a2890ce12ebe36a730b021545d3d52ae69ce4c4024e

fail() { echo "error: $1" >&2; exit 1; }
[ $# -ge 2 ] || { sed -n '2,/^set /p' "$0" | sed '$d; s/^# \{0,1\}//'; exit 2; }
[ "$(uname)" = Darwin ] || fail "this needs the tools of macOS"
publish=$1 output=$2
shift 2
program='' name='' id='' version='' icon='' driver='' sign='' licenses=()
while [ $# -gt 0 ]; do
  [ $# -ge 2 ] || fail "$1 has no value"
  case $1 in
    --program) program=$2 ;;
    --name) name=$2 ;;
    --id) id=$2 ;;
    --version) version=$2 ;;
    --icon) icon=$2 ;;
    --license) licenses+=("$2") ;;
    --driver) driver=$2 ;;
    --sign) sign=$2 ;;
    *) fail "there is no option $1" ;;
  esac
  shift 2
done

for option in program name id version icon; do [ -n "${!option}" ] || fail "--$option is missing"; done
[ -f "$publish/$program" ] || fail "$publish has no program $program"
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "$version is no version with three numbers"
[[ $id =~ ^[A-Za-z0-9.-]+$ ]] || fail "$id is no id: it has only letters, digits, dots and hyphens"
[[ $name != */* ]] || fail "a name has no slash"
read -r width height < <(sips -g pixelWidth -g pixelHeight "$icon" | awk '/^ *pixel(Width|Height):/ { printf "%s ", $2 } END { print "" }')
[ "${width:-0}" -ge 512 ] && [ "$width" = "$height" ] || fail "$icon needs 512 x 512 pixels or more, and is ${width:-?} x ${height:-?}"

mkdir -p "$output"
case $(cd "$output" && pwd -P)/ in "$(cd "$publish" && pwd -P)"/*) fail "$output is in $publish, and what is there goes into the app" ;; esac
target=$output/$name.app
next=$output/.$name.app.next

work=$(mktemp -d)
trap 'rm -rf "$work" "$next"' EXIT

if [ -z "$driver" ]; then
  cache=~/Library/Caches/io.xenoatom.ui.ship
  archive=$cache/MoltenVK-macos-$moltenvk.tar
  mkdir -p "$cache"
  if [ ! -f "$archive" ]; then
    curl -fsSL -o "$work/MoltenVK.tar" "https://github.com/KhronosGroup/MoltenVK/releases/download/v$moltenvk/MoltenVK-macos.tar"
    mv "$work/MoltenVK.tar" "$archive"
  fi
  echo "$moltenvk_sha256  $archive" | shasum -a 256 -c - > /dev/null 2>&1 || { rm -f "$archive"; fail "the archive of MoltenVK is not the one of the release. It is deleted."; }
  tar -xf "$archive" -C "$work" MoltenVK/LICENSE MoltenVK/MoltenVK/dynamic/dylib/macOS/libMoltenVK.dylib
  driver=$work/MoltenVK/MoltenVK/dynamic/dylib/macOS/libMoltenVK.dylib
  mv "$work/MoltenVK/LICENSE" "$work/MoltenVK.txt"
  licenses+=("$work/MoltenVK.txt")
fi

app=$work/$name.app
bin=$app/Contents/MacOS
resources=$app/Contents/Resources
mkdir -p "$bin" "$resources/Licenses"

# What only a developer needs stays outside. The rest is where the program looks for it: beside itself.
rsync -a --exclude '*.pdb' --exclude '*.dSYM' --exclude 'XenoAtom.*.xml' "$publish/" "$bin/"

# The package of SDL has the same library under two names.
if cmp -s "$bin/libSDL3.dylib" "$bin/libSDL3.0.dylib"; then rm "$bin/libSDL3.0.dylib"; fi

# The name of the loader of Vulkan, which the app looks for beside itself first. MoltenVK has the same functions, and an app with one driver needs no loader.
cp "$driver" "$bin/libvulkan.1.dylib"
chmod -R u+w,go-w "$app"

# A library for both kinds of processors needs only the one of the program.
arch=$(lipo -archs "$bin/$program")
[[ $arch != *' '* ]] || fail "$program is for more than one processor: $arch"
for library in "$bin"/*.dylib; do
  archs=$(lipo -archs "$library")
  [[ " $archs " == *" $arch "* ]] || fail "$(basename "$library") is for $archs, and the program for $arch"
  if [ "$archs" != "$arch" ]; then
    lipo -thin "$arch" "$library" -output "$work/thin.dylib"
    mv "$work/thin.dylib" "$library"
  fi
done

iconset=$work/icon.iconset
mkdir "$iconset"
for size in 16 32 128 256 512; do
  sips -s format png -z $size $size "$icon" --out "$iconset/icon_${size}x$size.png" > /dev/null
  if [ $((size * 2)) -le "$width" ]; then sips -s format png -z $((size * 2)) $((size * 2)) "$icon" --out "$iconset/icon_${size}x$size@2x.png" > /dev/null; fi
done
iconutil -c icns "$iconset" -o "$resources/icon.icns"
for license in ${licenses[@]+"${licenses[@]}"}; do
  copy=$resources/Licenses/$(basename "$license")
  [ ! -e "$copy" ] || fail "two licenses have the file name $(basename "$license")"
  cp "$license" "$copy"
done

# The system starts the app only from the version on that the program and all its libraries know.
minimum=$(for file in "$bin/$program" "$bin"/*.dylib; do vtool -show-build "$file" | awk '$1 == "minos" { print $2 }'; done | sort -V | tail -1)
plist=$app/Contents/Info.plist
plutil -create xml1 "$plist"
put() { plutil -insert "$1" "-$2" "$3" "$plist"; }
put CFBundleDevelopmentRegion string en
put CFBundleDisplayName string "$name"
put CFBundleExecutable string "$program"
put CFBundleIconFile string icon
put CFBundleIdentifier string "$id"
put CFBundleInfoDictionaryVersion string 6.0
put CFBundleName string "$name"
put CFBundlePackageType string APPL
put CFBundleShortVersionString string "$version"
put CFBundleVersion string "$version"
put LSMinimumSystemVersion string "${minimum:-14.0}"
put NSHighResolutionCapable bool true
put NSPrincipalClass string NSApplication
put NSSupportsAutomaticGraphicsSwitching bool true
plutil -lint -s "$plist"

if [ -n "$sign" ]; then
  options=(--force --options runtime)
  if [ "$sign" = - ]; then
    # Libraries without a team cannot be loaded into a program with the hardened runtime.
    options=(--force)
  else
    options+=(--timestamp)
  fi
  find "$bin" -type f ! -samefile "$bin/$program" -print0 | xargs -0 codesign "${options[@]}" --sign "$sign"
  codesign "${options[@]}" --sign "$sign" "$app"
  codesign --verify --strict --deep "$app"
fi

# The app of the last run stays until the new one is complete, beside it.
rm -rf "$next"
mv "$app" "$next"
if [ -e "$target" ] || [ -L "$target" ]; then
  [ "$(plutil -extract CFBundleIdentifier raw "$target/Contents/Info.plist" 2> /dev/null)" = "$id" ] || fail "$target is another app. Move it away."
  rm -rf "$target"
fi
mv "$next" "$target"
echo "$target has $(($(find "$target" -type f -exec stat -f %z {} + | awk '{ sum += $1 } END { print sum }') / 1000)) KB."
