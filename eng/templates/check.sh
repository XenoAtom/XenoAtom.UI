#!/usr/bin/env bash
# Packs the libraries and the template into a folder, and creates an app from them as a user does: it builds without a warning, its tests pass, and the
# native program has no endpoint for agents. Nothing of this reaches the packages, the templates or the settings of this computer.
#   eng/templates/check.sh [folder]     keeps what it makes in the folder, which must be new or empty
set -euo pipefail
cd "$(dirname "$0")/../.."
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
if [ $# -gt 0 ]; then
  mkdir -p "$1"
  work=$(cd "$1" && pwd -P)
  [ -z "$(ls -A "$work")" ] || { echo "error: $work is not empty"; exit 1; }
else
  work=$(cd "$(mktemp -d)" && pwd -P)
  trap 'rm -rf "$work"' EXIT
fi

fail() { echo "error: $1"; exit 1; }

step() { echo "== $1 (after $SECONDS s)"; }

step "Pack"
common=$(dotnet nuget locals global-packages --list | sed 's/^[^:]*: //')
dotnet msbuild eng/templates/pack.proj -restore -t:Pack -m -v:q -nologo -p:PackageOutputPath="$work/feed"

# The new packages have the version of the last commit, also when the code has changed since then. So they go into a folder of their own, and the one of the
# computer only helps with the packages of others.
export NUGET_PACKAGES="$work/packages"
fallback=
[ -d "$common" ] && [ ! -d "$common/xenoatom.ui" ] && fallback="<fallbackPackageFolders><add key=\"computer\" value=\"$common\" /></fallbackPackageFolders>"
cat > "$work/NuGet.config" <<EOF
<configuration>
  <packageSources><clear /><add key="local" value="$work/feed" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="local"><package pattern="XenoAtom.UI" /><package pattern="XenoAtom.UI.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
  $fallback
</configuration>
EOF

step "Create"
new() { dotnet new "$@" --debug:custom-hive "$work/templates"; }
new install "$work"/feed/XenoAtom.UI.Templates.*.nupkg > /dev/null
cd "$work"
new xenoui -n Acme.Letters
new xenoui --empty -n my-app # a name that is no name in C#
new xenoui --empty -n "Café 2"
grep -q '"com.example.caf-2"' "Café 2/Café 2/Program.cs" || fail "the id of an app has only letters of ASCII, digits and hyphens"
if grep -rIl -e 'Starter\.' -e starter-id -e cnd: -e '#if (' -e 0.0.0-template -e 0.0.0-mstest Acme.Letters my-app "Café 2"; then
  fail "these files have words of the template"
fi

step "Build and test"
(cd my-app && dotnet test -c Release --disable-build-servers)
cd Acme.Letters
dotnet test -c Release --disable-build-servers
# Somebody else is a day ahead, and writes dates in another way.
TZ=Pacific/Kiritimati LC_ALL=de_DE.UTF-8 LANG=de_DE.UTF-8 dotnet test -c Release --no-build
dotnet build Acme.Letters -c Debug --disable-build-servers -v:q -warnaserror

step "Publish"
dotnet publish Acme.Letters -c Release --disable-build-servers -v:q -p:IlcGenerateMapFile=true

# In Debug the endpoint is there, so its name is right. In Release nothing of it is there.
app=Acme.Letters
map=$(find $app/obj/Release -name '*.map.xml' | head -1)
[ -f $app/bin/Debug/net11.0/XenoAtom.UI.Mcp.dll ] || fail "the Debug build has no endpoint"
[ -n "$map" ] && grep -q HabitsView "$map" || fail "no map file tells what is in the native program"
if grep -m 3 -e XenoAtom_UI_Mcp -e McpEndpoint "$map"; then
  fail "the native program has the endpoint"
fi
if find $app/bin/Release | grep Mcp; then
  fail "the Release build has the endpoint"
fi

program=$(find $app/bin/Release -path '*/publish/Acme.Letters' -type f | head -1)
[ -n "$program" ] || fail "there is no native program"
echo "The native program has $(($(wc -c < "$program"))) bytes."
step "The template works"
