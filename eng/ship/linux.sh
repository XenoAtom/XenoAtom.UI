#!/usr/bin/env bash
# Makes an archive for Linux from the folder that `dotnet publish -r linux-x64` has written (or linux-arm64). It has the program, its icons and the file with which a desktop shows it
# in its menu. A user unpacks it into ~/.local, and an administrator into /usr/local.
#
#   eng/ship/linux.sh <publish folder> <output folder> --program gallery --name Gallery --id com.example.gallery --version 1.2.0 --icon icon.svg --icon icon.png
#
#   --program     The file name of the program in the publish folder. It is also the command, and only small letters, digits and hyphens fit all shells.
#   --name        The name that the user sees
#   --id          The AppId of the ApplicationInfo. Windows with this id belong to the icon.
#   --version     Three numbers
#   --icon        An SVG, or a PNG that is as wide as high. It can be given several times. With an SVG, also give a PNG with 256 or 512 pixels for the desktops that need one.
#   --comment     One sentence about the app
#   --categories  Where the menu shows it, such as Development;IDE; from https://specifications.freedesktop.org/menu-spec/latest/category-registry.html
#   --license     The license of the app, or of something in it. It can be given several times.
set -euo pipefail

fail() { echo "error: $1" >&2; exit 1; }
[ $# -ge 2 ] || { sed -n '2,/^set /p' "$0" | sed '$d; s/^# \{0,1\}//'; exit 2; }
publish=$1 output=$2
shift 2
program='' name='' id='' version='' comment='' categories='Utility;' icons=() licenses=()
while [ $# -gt 0 ]; do
  [ $# -ge 2 ] || fail "$1 has no value"
  case $1 in
    --program) program=$2 ;;
    --name) name=$2 ;;
    --id) id=$2 ;;
    --version) version=$2 ;;
    --icon) icons+=("$2") ;;
    --comment) comment=$2 ;;
    --categories) categories=${2:+${2%;};} ;;
    --license) licenses+=("$2") ;;
    *) fail "there is no option $1" ;;
  esac
  shift 2
done

for option in program name id version categories; do [ -n "${!option}" ] || fail "--$option is missing"; done
[ ${#icons[@]} -gt 0 ] || fail "--icon is missing"
[ -f "$publish/$program" ] || fail "$publish has no program $program"
[[ $program =~ ^[a-z0-9][a-z0-9-]*$ ]] || fail "$program is no command: it has only small letters, digits and hyphens. AssemblyName in the project sets it."
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "$version is no version with three numbers"
[[ $id =~ ^[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)+$ ]] || fail "$id is no id: it has parts with letters, digits, _ and -, and dots between them"
[[ $name$comment$categories != *[$'\n\r\\']* ]] || fail "a name, a comment and the categories are one line, without a backslash"

# The number at a place of a file, the first byte first
number() { local value=0 byte; for byte in $(od -An -v -tu1 -j "$2" -N "$3" "$1"); do value=$((value * 256 + byte)); done; echo "$value"; }

# An ELF file says in its bytes 18 and 19 for which processor it is, the last byte first.
[ "$(od -An -v -tx1 -N 4 "$publish/$program" | tr -d ' \n')" = 7f454c46 ] || fail "$program is no program for Linux"
case $(number "$publish/$program" 18 1) in
  62) arch=x64 ;;
  183) arch=arm64 ;;
  *) fail "$program is for another processor than x64 and Arm64" ;;
esac

mkdir -p "$output"
case $(cd "$output" && pwd -P)/ in "$(cd "$publish" && pwd -P)"/*) fail "$output is in $publish, and what is there goes into the app" ;; esac
archive=$output/$program-$version-linux-$arch.tar.gz

work=$(mktemp -d)
trap 'rm -rf "$work" "$archive.next"' EXIT
root=$work/root
lib=$root/lib/$program
mkdir -p "$lib" "$root/bin" "$root/share/applications"

# What only a developer needs stays outside. The rest is where the program looks for it: beside itself. A link would show its own folder, so the command is a script.
(cd "$publish" && find . \( -type f -o -type l \) ! -name '*.pdb' ! -name '*.dbg' ! -name 'XenoAtom.*.xml' -print0 | tar --null -cf - -T -) | tar -xf - -C "$lib"
chmod -R u+w,go-w,a+rX "$lib"
chmod a+x "$lib/$program"

cat > "$root/bin/$program" <<SCRIPT
#!/bin/sh
exec "\$(dirname "\$(readlink -f "\$0")")/../lib/$program/$program" "\$@"
SCRIPT
chmod 755 "$root/bin/$program"

for icon in "${icons[@]}"; do
  [ -f "$icon" ] || fail "there is no icon $icon"
  case $icon in
    *.svg) size=scalable ;;
    *.png)
      [ "$(od -An -v -tx1 -N 4 "$icon" | tr -d ' \n')" = 89504e47 ] || fail "$icon is no PNG"
      width=$(number "$icon" 16 4) height=$(number "$icon" 20 4)
      [ "$width" = "$height" ] || fail "$icon is $width x $height, and an icon is as wide as high"
      case $width in 16 | 22 | 24 | 32 | 48 | 64 | 128 | 256 | 512) ;; *) fail "$icon has $width pixels, and desktops look for 16, 22, 24, 32, 48, 64, 128, 256 and 512" ;; esac
      size=${width}x$height
      ;;
    *) fail "$icon is neither an SVG nor a PNG" ;;
  esac
  mkdir -p "$root/share/icons/hicolor/$size/apps"
  cp "$icon" "$root/share/icons/hicolor/$size/apps/$id.${icon##*.}"
done

# Wayland finds the file by its name, and X11 by StartupWMClass. The app gives its id to both.
{
  echo '[Desktop Entry]'
  echo 'Type=Application'
  echo "Name=$name"
  [ -z "$comment" ] || echo "Comment=$comment"
  echo "Exec=$program"
  echo "Icon=$id"
  echo "Categories=$categories"
  echo "StartupWMClass=$id"
  echo 'StartupNotify=true'
  echo 'Terminal=false'
} > "$root/share/applications/$id.desktop"

# The packages of the native libraries name the work of others in them. This must be in the app too.
packages=$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')
for library in "$publish"/lib*; do
  case $(basename "$library") in libSDL3*) package=sdl3 ;; libaccesskit*) package=accesskit ;; *) continue ;; esac
  notices=$(ls -d "$packages/xenoatom.interop.$package"/*/licenses/THIRD-PARTY-NOTICES.txt 2> /dev/null | sort -V | tail -1)
  [ -n "$notices" ] || fail "the notices of $package are not in $packages"
  cp "$notices" "$work/$package-notices.txt"
  licenses+=("$work/$package-notices.txt")
done

if [ ${#licenses[@]} -gt 0 ]; then
  mkdir -p "$root/share/licenses/$program"
  for license in "${licenses[@]}"; do
    copy=$root/share/licenses/$program/$(basename "$license")
    [ ! -e "$copy" ] || fail "two licenses have the file name $(basename "$license")"
    cp "$license" "$copy"
  done
fi

find "$root" -type d -exec chmod 755 {} +
find "$root/share" -type f -exec chmod 644 {} +

# Without the user of this computer in it. The tar of macOS names the options in another way, and would add files of its own.
if [[ $(tar --version) == *bsdtar* ]]; then owner=(--uid 0 --gid 0 --uname root --gname root --no-xattrs --no-mac-metadata); else owner=(--owner=0 --group=0 --numeric-owner); fi
(cd "$root" && tar "${owner[@]}" -czf - *) > "$archive.next"
mv "$archive.next" "$archive"
echo "$archive has $(($(wc -c < "$archive") / 1000)) KB."
