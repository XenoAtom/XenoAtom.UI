#!/usr/bin/env bash
# Makes an app for macOS from the folder that `dotnet publish -r osx-arm64` has written (or osx-x64). If the app can draw with Vulkan, the driver is inside, so nobody needs the Vulkan SDK.
#
#   eng/ship/macos.sh <publish folder> <output folder> --program gallery --name Gallery --id com.example.gallery --version 1.2.0 --icon icon.png
#
#   --program   The file name of the program in the publish folder
#   --name      The name that the user sees, in the Finder and in the menu of the app
#   --id        The AppId of the ApplicationInfo
#   --version   Three numbers
#   --icon      A PNG with 512 x 512 pixels or more, as wide as high
#   --languages The languages of the app, such as en,de. The first is the one of the texts that have no translation. Without this option it is en.
#   --license   The license of something else in the app. It can be given several times.
#   --driver    Another library with Vulkan than MoltenVK, such as the one of a Vulkan SDK. Name its license with --license.
#   --sign      The name of a certificate, or - for a signature without one. Without this option nothing is signed.
set -euo pipefail

fail() { echo "error: $1" >&2; exit 1; }
[ $# -ge 2 ] || { sed -n '2,/^set /p' "$0" | sed '$d; s/^# \{0,1\}//'; exit 2; }
[ "$(uname)" = Darwin ] || fail "this needs the tools of macOS"
publish=$1 output=$2
shift 2
program='' name='' id='' version='' icon='' languages=en driver='' sign='' licenses=()
while [ $# -gt 0 ]; do
  [ $# -ge 2 ] || fail "$1 has no value"
  case $1 in
    --program) program=$2 ;;
    --name) name=$2 ;;
    --id) id=$2 ;;
    --version) version=$2 ;;
    --icon) icon=$2 ;;
    --languages) languages=$2 ;;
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
[[ $languages =~ ^[A-Za-z]{2,3}(-[A-Za-z0-9]+)*(,[A-Za-z]{2,3}(-[A-Za-z0-9]+)*)*$ ]] || fail "$languages is no list of languages such as en,de,pt-BR"
read -r width height < <(sips -g pixelWidth -g pixelHeight "$icon" | awk '/^ *pixel(Width|Height):/ { printf "%s ", $2 } END { print "" }')
[ "${width:-0}" -ge 512 ] && [ "$width" = "$height" ] || fail "$icon needs 512 x 512 pixels or more, and is ${width:-?} x ${height:-?}"

mkdir -p "$output"
case $(cd "$output" && pwd -P)/ in "$(cd "$publish" && pwd -P)"/*) fail "$output is in $publish, and what is there goes into the app" ;; esac
target=$output/$name.app
next=$output/.$name.app.next

work=$(mktemp -d)
trap 'rm -rf "$work" "$next"' EXIT

# The packages of the native libraries name the work of others in them. This must be in the app too.
packages=$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')
for library in "$publish"/lib*; do
  if [ -n "$driver" ] && [[ $library == */libMoltenVK* ]]; then continue; fi
  case $(basename "$library") in libSDL3*) package=sdl3 ;; libaccesskit*) package=accesskit ;; libMoltenVK*) package=moltenvk ;; *) continue ;; esac
  notices=$(ls -d "$packages/xenoatom.interop.$package"/*/licenses/THIRD-PARTY-NOTICES.txt 2> /dev/null | sort -V | tail -1)
  [ -n "$notices" ] || fail "the notices of $package are not in $packages"
  cp "$notices" "$work/$package-notices.txt"
  licenses+=("$work/$package-notices.txt")
done
if [ -z "$driver" ] && [ -f "$publish/libMoltenVK.dylib" ]; then
  cp "$(dirname "$(ls -d "$packages"/xenoatom.interop.moltenvk/*/licenses/THIRD-PARTY-NOTICES.txt | sort -V | tail -1)")/LICENSE" "$work/MoltenVK.txt"
  licenses+=("$work/MoltenVK.txt")
fi

app=$work/$name.app
bin=$app/Contents/MacOS
resources=$app/Contents/Resources
mkdir -p "$bin" "$resources/Licenses"

# What only a developer needs stays outside. The rest is where the program looks for it: beside itself.
rsync -a --exclude '*.pdb' --exclude '*.dSYM' --exclude 'XenoAtom.*.xml' --exclude 'Pomme*.xml' "$publish/" "$bin/"

if [ -n "$driver" ]; then
  # The name of the loader of Vulkan, which the app looks for beside itself first. A driver has the same functions, and an app with one driver needs no loader.
  rm -f "$bin/libMoltenVK.dylib"
  cp "$driver" "$bin/libvulkan.1.dylib"
fi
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
put CFBundleDevelopmentRegion string "${languages%%,*}"
put CFBundleDisplayName string "$name"
put CFBundleExecutable string "$program"
put CFBundleIconFile string icon
put CFBundleIdentifier string "$id"
put CFBundleInfoDictionaryVersion string 6.0
put CFBundleName string "$name"
# The system tells the app only a language of this list, and .NET takes the one of the texts from there.
put CFBundleLocalizations json "[\"${languages//,/\",\"}\"]"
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
