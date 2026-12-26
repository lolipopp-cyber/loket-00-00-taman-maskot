# SKILL.md — Game Dev Pipeline (Audio, Vision, Computer Control, 3D Assets, Unity Auto-Install)

## 1. Computer & Terminal Control ("Tangan")
- Gunakan tool bash/shell secara terstruktur untuk mengelola direktori proyek, menjalankan `git`, `python3`, `ffmpeg`, dan skrip build.
- Pastikan setiap skrip instalasi bersifat idempoten (aman dijalankan ulang).

## 2. Audio Processing ("Telinga")
- Konversi & edit SFX horror dengan `ffmpeg`:
  - Potong silence, tambah reverb/low-pass filter untuk efek suara TOA rusak (`Bubu-TOA`).
  - Export ke `Assets/Audio/SFX/` dalam format `.wav` atau `.ogg`.

## 3. Image & Texture Inspection/Editing ("Mata")
- Gunakan Python (`Pillow`) atau `ImageMagick` untuk resize tekstur PBR, membuat normal/roughness map sederhana, atau memverifikasi dimensi tekstur (power-of-two: 512, 1024, 2048).

## 4. 3D Monster & Object Pipeline (Unity)
- Format utama: `.glb` / `.fbx` dengan skala 1 unit = 1 meter.
- Pivot berada di bagian bawah tengah (ground contact) untuk monster & prop.
- Gunakan MCP / generator eksternal (seperti Blender CLI / Python script atau API 3D generator) untuk menghasilkan mesh dasar lalu optimalkan polygon & UV sebelum masuk Unity.

## 5. Instalasi Unity Otomatis oleh Claude Code
- Jalankan `bash claude-code/install-unity-ubuntu.sh --check` terlebih dahulu untuk mengecek ruang disk, arsitektur CPU (`x86_64` vs `arm64`), dan status instalasi.
- Untuk instalasi otomatis: `bash claude-code/install-unity-ubuntu.sh` (opsional: `--changeset <HASH>` atau `--version <VERSION>`).
- Catatan VM/RDP: Unity Editor 3D butuh ruang disk besar (sering belasan–puluhan GB) dan GPU/VRAM memadai untuk HDRP/URP realistis. Jika VM ThyoPanel terbatas, gunakan `--dry-run` atau *build* di mesin lokal/CI.
