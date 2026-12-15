#!/bin/sh
set -eu
dest="${1:-$HOME/Library/Application Support/FrameNote}"
src="$(cd "$(dirname "$0")" && pwd)"
app="$dest/FrameNoteSpeech.app"
mkdir -p "$app/Contents/MacOS"
cp "$src/Info.plist" "$app/Contents/Info.plist"
xcrun swiftc "$src/main.swift" -framework Speech -o "$app/Contents/MacOS/FrameNoteSpeech"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
