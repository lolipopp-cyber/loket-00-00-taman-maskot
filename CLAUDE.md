# CLAUDE.md — Project Rules for LOKET 00:00: Taman Maskot

## Environment
- Host OS: Windows (PowerShell). Jangan jalankan bash, sudo, atau apt.
- Target Engine: Unity (C#, URP/HDRP)
- Core Goal: Membangun game horror realistis 100% monster maskot dengan sistem teka-teki, noise stealth, dan chase sequence.

## Aturan Kerja Claude Code
1. Selalu gunakan skrip modular (pisahkan logika Noise, Chase AI, Puzzle Trigger, dan Save Shift).
2. Sebelum mengimpor aset 3D (FBX/GLB) atau audio (WAV/OGG) ke Unity, jalankan audit ukuran file dan format.
3. Jangan hardcode 365 scene terpisah; gunakan **Procedural Seed + Episodic Data (ScriptableObject / JSON)** agar hemat storage.
4. Untuk audio horror (dengung, TOA pecah, langkah kaki), gunakan `ffmpeg` untuk normalisasi volume dan konversi ke WAV 44.1kHz mono/stereo.
5. Jika Unity belum terpasang, jalankan `claude-code/install-windows.ps1` (`-Check` untuk mengecek saja). Editor dicari di `C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe`.
