#!/bin/sh
# Neural Colosseum installer for macOS: downloads the latest release into ~/Applications and opens it.
set -eu

REPO="albercv/NeuralColosseum"
APP="Coliseo Neuronal.app"
DEST="$HOME/Applications"
URL="https://github.com/$REPO/releases/latest/download/NeuralColosseum-macos.zip"

if [ "$(uname -s)" != "Darwin" ]; then
  echo "Neural Colosseum runs on macOS for now." >&2
  exit 1
fi

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

echo "Downloading $URL"
curl -fL --progress-bar "$URL" -o "$TMP/app.zip"
ditto -x -k "$TMP/app.zip" "$TMP/app"
mkdir -p "$DEST"
rm -rf "$DEST/$APP"
mv "$TMP/app/$APP" "$DEST/$APP"
echo "Installed: $DEST/$APP"

if command -v ollama >/dev/null 2>&1; then
  echo "To watch AI fighters, pull a decision model:  ollama pull tev1:4b-nvfp4"
else
  echo "Bots and a human seat work now. To watch AI fighters, install Ollama (https://ollama.com) and run:  ollama pull tev1:4b-nvfp4"
fi

open "$DEST/$APP"
