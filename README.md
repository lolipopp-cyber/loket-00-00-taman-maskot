# LOKET 00:00 — Taman Maskot

Game horror first-person dengan teka-teki absurd, noise stealth, dan kejar-kejaran. Semua musuh adalah maskot. Desain lengkap ada di [story/LOKET_00_00_TAMAN_MASKOT_GDD.md](story/LOKET_00_00_TAMAN_MASKOT_GDD.md).

[![Trailer](docs/video/trailer.gif)](docs/video/trailer.mp4)

**[Tonton trailer dengan suara (55 detik)](docs/video/trailer.mp4)** · **[Unduh game](https://github.com/lolipopp-cyber/loket-00-00-taman-maskot/releases/latest)**

Peringatan: cahaya berkedip dan suara keras. Trailer direkam di Unity Editor dari map, monster, dan HUD asli game, dengan gerakan kamera yang diatur.

![Menu utama](docs/screenshots/menu.jpg)

![Lobi](docs/screenshots/map_lobby.jpg)

![Kejaran](docs/screenshots/map_chase.jpg)

## Kontrol

| Tombol | Aksi |
| --- | --- |
| WASD, mouse | Gerak, melihat |
| Shift | Lari (berisik) |
| Ctrl atau C | Jongkok (senyap) |
| Spasi | Lompat, lewati video |
| E | Interaksi, tahan untuk tuas, sembunyi di loker |
| F | Senter |
| Esc | Jeda, tutup terminal |

## Membuka proyek di Unity (Windows)

1. Pasang Unity `6000.0.85f2`. `claude-code/install-windows.ps1` bisa memasangnya.
2. Di Unity Hub, pilih **Add project from disk** lalu pilih folder repo ini.
3. Buka `Assets/Scenes/Main.unity` dan tekan **Play**.

`SceneBootstrap.cs` adalah `MonoBehaviour` yang sudah terpasang di objek `Game` pada scene `Main`. Ia berjalan otomatis saat Play. Menu **Loket > Buat Ulang Scene** membuat ulang scene, material, dan pengaturan URP.

## Build Windows

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe" -batchmode -nographics -quit -projectPath . -buildWindows64Player "Build/Loket0000TamanMaskot.exe" -logFile build.log
```

## Build Android

Butuh modul Android Build Support, SDK/NDK, dan OpenJDK. Dari editor, pilih **Loket > Build Android APK**. Dari terminal:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe" -batchmode -nographics -projectPath . -buildTarget Android -executeMethod AndroidBuild.Run -logFile android.log
```

## Tes

- Tes logika: **Window > General > Test Runner > EditMode**.
- Tes satu permainan penuh: `Build\Loket0000TamanMaskot.exe -batchmode -nographics -autotest -logFile autotest.log`. Kode keluar 0 berarti lulus.

## Struktur

| Lokasi | Isi |
| --- | --- |
| `Assets/Scripts/SceneBootstrap.cs` | Nomor shift, noise meter, status kejaran |
| `Assets/Scripts/GameInput.cs`, `TouchControls.cs` | Input PC dan kontrol sentuh Android |
| `Assets/Scripts/NoiseSystem.cs` | Kebisingan dari gerakan pemain |
| `Assets/Scripts/Monster.cs`, `MonsterFactory.cs` | AI pengejar dan bentuk lima maskot |
| `Assets/Scripts/TamanMission.cs`, `MapHunter.cs`, `TapePlayer.cs` | Mode CERITA: misi, Bubu dan Penyamar dengan NavMesh, video VHS |
| `Assets/Editor/MapSetup.cs`, `MapCheck.cs` | Membuat scene `TamanMaskot` (material, NavMesh, occlusion culling) dan mengecek rutenya |
| `tools/blender/build_map.py`, `build_mascots.py` | Model map empat zona dan semua maskot |
| `tools/make_vhs.py` | Dua video VHS dari gambar `ArtStudio.FilmTapes` |
| `Assets/Scripts/Puzzle.cs`, `Interactables.cs` | Teka-teki dan pemicunya |
| `Assets/Scripts/SaveShift.cs` | Save file |
| `Assets/Scripts/Maze.cs`, `Level.cs` | Denah prosedural dari seed |
| `Assets/Data/layers.json` | Data tujuh lapisan dan teka-teki lore |
| `Assets/Scripts/HudUI.cs`, `UiKit.cs`, `MenuStage.cs` | Semua layar dan panggung menu |
| `Assets/Audio`, `Assets/Textures` | Musik buatan sendiri (`tools/make_music.py`), suara dari rekaman CC0 (`tools/mix_sfx.py`), dan tekstur |
| `Assets/Icon` | Ikon aplikasi, dirender lewat **Loket > Render Ikon** |

## Lisensi aset pihak ketiga

- Font Bebas Neue dan Special Elite: lisensi ada di `Assets/Resources/UI`.
- Tekstur `Assets/Textures/PBR_2K`: Poly Haven, CC0. Daftarnya ada di `CREDITS.md` di folder itu.
- Rekaman suara: OpenGameArt, CC0. Daftarnya ada di `tools/audio_src/CREDITS.md`.
- Ikon tombol: Material Design Icons (Apache 2.0).
