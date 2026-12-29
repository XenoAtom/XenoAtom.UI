#!/usr/bin/env bash
# Writes the font that is inside of XenoAtom.UI: a part of Recursive. See readme.md.
# Needs curl, shasum and hb-subset of HarfBuzz.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
output="$here/../../src/XenoAtom.UI/Text/Recursive.ttf"
downloads="$(mktemp -d)"
trap 'rm -rf "$downloads"' EXIT

curl -sS --fail -L -o "$downloads/Recursive.ttf" \
  'https://raw.githubusercontent.com/google/fonts/ba5b6e57f9ba58c967fbe54dafb5eaa12fcc77c9/ofl/recursive/Recursive%5BCASL%2CCRSV%2CMONO%2Cslnt%2Cwght%5D.ttf'
echo "653221ca467f4732fe6856ac493f6c409e9f56a7674abe36b2364acc89796f7c  $downloads/Recursive.ttf" | shasum -a 256 -c - > /dev/null

# Latin with the accents of European languages, quotes, dashes, currencies, arrows, some signs of mathematics and of keyboards.
# The axes for the voice (MONO) and the weight stay. The others are fixed at upright letters without a hand.
hb-subset "$downloads/Recursive.ttf" -o "$output" \
  --unicodes='20-7E,A0-17F,18F,192,218-21B,259,300-304,306-308,30A-30C,326-328,2C6-2C7,2D8-2DD,1E9E,2009-2014,2018-201E,2020-2022,2026,202F-2030,2039-203A,2044,20AC,20BD,2116,2122,2190-2195,21E7,2212,2215,221A,221E,2248,2260,2264-2265,2303,2318,2325,232B,23CE,25CF,2713,FFFD' \
  --name-IDs='*' --layout-features='ccmp,kern,mark,mkmk,locl,tnum,zero,case,frac,liga' --notdef-outline --optimize \
  --variations=CASL=0,CRSV=0,slnt=0,wght=300:800
echo "$(basename "$output") $(wc -c < "$output")"
