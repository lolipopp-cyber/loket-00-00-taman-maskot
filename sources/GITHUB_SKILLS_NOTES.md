# Catatan Skills & Repo GitHub untuk Claude Code

**Catatan Penting:** Paket ini berisi template lokal (`SKILL.md`, `CLAUDE.md`, `install-ubuntu.sh`, `install-unity-ubuntu.sh`). Claude Code tidak memiliki kemampuan bawaan otomatis tanpa menghubungkan **MCP servers** atau **CLI tools** tambahan.

Kategori repo / MCP yang perlu kamu cari & verifikasi langsung di GitHub sebelum dipasang di Ubuntu (ThyoPanel):
1. **Computer Use / Shell Control ("Tangan"):** MCP Filesystem & Shell/Terminal servers resmi.
2. **Audio Processing ("Telinga"):** Whisper (speech-to-text lokal) + `ffmpeg` CLI untuk edit/filter SFX horror.
3. **Vision & Image Editing ("Mata"):** Python Pillow / ImageMagick CLI atau MCP Image tools.
4. **3D / Unity Integration:** Unity MCP bridge (untuk mengontrol hierarchy/scene Unity dari Claude Code) + Blender CLI Python scripting untuk generate/optimasi karakter 3D monster & objek.
5. **Unity Auto-Install:** Gunakan `claude-code/install-unity-ubuntu.sh` (cek arsitektur `x86_64`, sisa disk, pasang `unity-hub`, lalu install Editor via `--headless` jika `CHANGESET` tersedia).
