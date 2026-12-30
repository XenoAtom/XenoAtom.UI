#!/usr/bin/env bash
# Writes src/XenoAtom.UI/Theming/Icons.cs from the icons of Timbre and those in svg/.
set -euo pipefail
cd "$(dirname "$0")/../.."
dotnet run eng/icons/generate.cs -- --output src/XenoAtom.UI/Theming/Icons.cs --namespace XenoAtom.UI \
  --mirror chevron-left,chevron-right,left,right,undo,redo,list,log,overview,services,sound,split,terminal \
  artifacts/timbre/components/icon.json eng/icons/svg
