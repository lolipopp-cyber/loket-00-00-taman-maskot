#!/usr/bin/env bash
set -euo pipefail

echo "=== Setup Lingkungan Claude Code & Game Dev (Ubuntu / ThyoPanel) ==="
mkdir -p workspace/assets/{models,textures,audio,scripts}
mkdir -p workspace/unity-src

if command -v apt-get >/dev/null 2>&1; then
  echo "Memeriksa paket dasar (git, python3, ffmpeg, jq, curl, ca-certificates)..."
  sudo apt-get update -y || true
  sudo apt-get install -y git python3 python3-pip ffmpeg jq curl ca-certificates gnupg || true
fi

echo "Versi tools:"
git --version || true
python3 --version || true
ffmpeg -version | head -n 1 || true
jq --version || true

echo "Selesai! Struktur folder siap di ./workspace"
echo "Untuk menginstal Unity Hub & Unity Editor secara otomatis, jalankan:"
echo "  bash claude-code/install-unity-ubuntu.sh --check"
