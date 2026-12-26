#!/usr/bin/env bash
set -euo pipefail

# Installer otomatis Unity Hub + Unity Editor untuk Ubuntu (dirancang agar bisa dipanggil Claude Code)
# Catatan: Unity Editor Linux resmi umumnya menargetkan x86_64; cek arsitektur & disk sebelum download besar.

UNITY_VERSION="${UNITY_VERSION:-6000.0.32f1}"
CHANGESET="${CHANGESET:-}"
DRY_RUN=0
CHECK_ONLY=0
INSTALL_MODULES="android,linux-il2cpp"

usage() {
  cat <<'EOF'
Pemakaian:
  install-unity-ubuntu.sh [--check] [--dry-run] [--version <ver>] [--changeset <hash>] [--modules <list>]

Contoh:
  bash claude-code/install-unity-ubuntu.sh --check
  bash claude-code/install-unity-ubuntu.sh --dry-run
  UNITY_CHANGESET=abc123 bash claude-code/install-unity-ubuntu.sh
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --check) CHECK_ONLY=1; shift ;;
    --dry-run) DRY_RUN=1; shift ;;
    --version) UNITY_VERSION="$2"; shift 2 ;;
    --changeset) CHANGESET="$2"; shift 2 ;;
    --modules) INSTALL_MODULES="$2"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Argumen tidak dikenal: $1"; usage; exit 1 ;;
  esac
done

ARCH="$(uname -m)"
FREE_KB="$(df -Pk . | awk 'NR==2 {print $4}')"
FREE_GB="$((FREE_KB / 1024 / 1024))"

echo "=== Cek Lingkungan Unity (Ubuntu) ==="
echo "Arsitektur CPU : ${ARCH}"
echo "Sisa disk (.)  : ~${FREE_GB} GB"
echo "Target Version : ${UNITY_VERSION}"
echo "Changeset      : ${CHANGESET:-<belum diisi>}"
echo "Modules        : ${INSTALL_MODULES}"

if [[ "${ARCH}" != "x86_64" ]]; then
  echo "[PERINGATAN] Arsitektur bukan x86_64. Installer apt resmi Unity Hub Linux bisa gagal."
fi

if [[ "${FREE_GB}" -lt 25 ]]; then
  echo "[PERINGATAN] Sisa disk < 25 GB. Instalasi Unity Editor + aset horror realistis berisiko penuh."
fi

if [[ "${CHECK_ONLY}" -eq 1 ]]; then
  command -v unity-hub && echo "unity-hub: terpasang" || echo "unity-hub: belum terpasang"
  exit 0
fi

if [[ "${DRY_RUN}" -eq 1 ]]; then
  echo "[DRY-RUN] Langkah yang akan dijalankan Claude Code:"
  echo "  1. Tambah repo APT resmi Unity Hub & install unity-hub"
  echo "  2. Login / lisensi Unity Hub (jika diperlukan)"
  echo "  3. unity-hub --headless install --version ${UNITY_VERSION} --changeset ${CHANGESET:-<REQUIRED>} --module ${INSTALL_MODULES}"
  exit 0
fi

if ! command -v curl >/dev/null 2>&1 || ! command -v gpg >/dev/null 2>&1; then
  sudo apt-get update -y
  sudo apt-get install -y curl gpg ca-certificates apt-transport-https
fi

if ! command -v unity-hub >/dev/null 2>&1; then
  echo "Menambahkan repository APT Unity Hub..."
  sudo sh -c 'echo "deb https://hub.unity3d.com/linux/repos/deb stable main" > /etc/apt/sources.list.d/unityhub.list'
  wget -qO - https://hub.unity3d.com/linux/repos/deb/keys/public | sudo gpg --dearmor -o /usr/share/keyrings/Unity_Technologies_Apploader.gpg
  sudo sh -c 'echo "deb [signed-by=/usr/share/keyrings/Unity_Technologies_Apploader.gpg] https://hub.unity3d.com/linux/repos/deb stable main" > /etc/apt/sources.list.d/unityhub.list'
  sudo apt-get update -y
  sudo apt-get install -y unity-hub
else
  echo "unity-hub sudah terpasang."
fi

if [[ -z "${CHANGESET}" ]]; then
  echo "[INFO] Unity Hub sudah siap."
  echo "Untuk menginstal Unity Editor ${UNITY_VERSION} secara headless, jalankan dengan changeset resmi:"
  echo "  unity-hub --headless install --version ${UNITY_VERSION} --changeset <CHANGESET_HASH> --module ${INSTALL_MODULES}"
  echo "Atau cek daftar versi/changeset di Unity Hub GUI / rilis resmi Unity."
  exit 0
fi

echo "Menginstal Unity Editor ${UNITY_VERSION} (changeset ${CHANGESET})..."
unity-hub --headless install --version "${UNITY_VERSION}" --changeset "${CHANGESET}" --module "${INSTALL_MODULES}"
echo "Instalasi Unity selesai."
