#!/bin/sh
set -eu
dest="${1:-$HOME/Library/Application Support/FrameNote}"
mkdir -p "$dest"
src="$(cd "$(dirname "$0")" && pwd)"
xcrun swiftc "$src/main.swift" -framework Speech -Xlinker -sectcreate -Xlinker __TEXT \
    -Xlinker __info_plist -Xlinker "$src/Info.plist" -o "$dest/FrameNoteSpeech"
codesign --force --sign - --identifier com.forcoss.framenote.speech "$dest/FrameNoteSpeech"
