#!/usr/bin/env bash
# SPDX-License-Identifier: AGPL-3.0-or-later
# Builds the dll and makes release folders
set -euo pipefail
ROOT="$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd)"
VERSION="$(sed -n 's/.*"version_number": *"\([^"]*\)".*/\1/p' "$ROOT/manifest.json")"
DLL="$ROOT/src/bin/Release/netstandard2.1/HOTServer.dll"
OUT="$ROOT/release"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

dotnet build "$ROOT/src" -c Release
mkdir -p "$OUT"
rm -f "$OUT"/*_v"$VERSION".zip

mkdir -p "$TMP/github/HOTServer"
cp "$DLL" "$ROOT/LICENSE" "$ROOT/COPYRIGHT" "$TMP/github/HOTServer/"
(cd "$TMP/github" && zip -qr "$OUT/HOTServer_v$VERSION.zip" HOTServer)

mkdir -p "$TMP/thunderstore"
cp "$ROOT/manifest.json" "$ROOT/icon.png" "$ROOT/README.md" "$ROOT/CHANGELOG.md" "$ROOT/LICENSE" "$ROOT/COPYRIGHT" "$DLL" "$TMP/thunderstore/"
(cd "$TMP/thunderstore" && zip -qr "$OUT/HOTServer-Thunderstore_v$VERSION.zip" .)

echo "Release $VERSION:"
for z in "$OUT"/*_v"$VERSION".zip; do echo; unzip -l "$z"; done
