#!/bin/bash
# Oasis Play on Linux (SteamOS, Bazzite, Mint, CachyOS...), in one line from a terminal:
#
#     curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
#
# It downloads the newest Linux build (OasisPlay-Linux-x.y.tar.gz) from GitHub into ~/.cache and opens the setup window.
# Nothing is installed until you press Install in that window.
set -e
[ "$(uname -m)" = x86_64 ] || { echo "Oasis Play needs a 64-bit PC (x86_64)."; exit 1; }
dir="${XDG_CACHE_HOME:-$HOME/.cache}/oasis-play-setup"
rm -rf "$dir"; mkdir -p "$dir"
get() { if command -v curl >/dev/null 2>&1; then curl -fsSL -A OasisPlay-installer -o "$2" "$1"; else wget -q -U OasisPlay-installer -O "$2" "$1"; fi; }
echo
echo "  Oasis Play"
echo "  Downloading the newest version..."
url="${OASIS_LINUX_URL:-}"   # (a test build: OASIS_LINUX_URL=<its address>)
if [ -z "$url" ]; then
  get https://api.github.com/repos/SogiKingu/oasis-play/releases/latest "$dir/release.json"
  url=$(grep -o '"browser_download_url": *"[^"]*OasisPlay-Linux-[^"]*\.tar\.gz"' "$dir/release.json" | head -1 | sed 's/.*"\(http[^"]*\)"$/\1/')
fi
[ -n "$url" ] || { echo "  The newest Oasis Play release has no Linux download yet."; exit 1; }
get "$url" "$dir/oasis-play.tar.gz"
tar -xzf "$dir/oasis-play.tar.gz" -C "$dir"; rm -f "$dir/oasis-play.tar.gz"
chmod +x "$dir/oasis-play"
echo "  Opening the setup window."
cd "$dir" && nohup ./oasis-play setup >/dev/null 2>&1 &
