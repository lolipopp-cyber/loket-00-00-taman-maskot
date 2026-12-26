# MIDNIGHT BOOTH: THE MASCOT ARCHIVE

A first-person horror game with absurd puzzles, noise stealth and chases. You are the new night clerk of a park that closed long ago. The Director watches you through the intercom, and the mascots still work here. Until version 2 the game was called LOKET 00:00 - Taman Maskot.

**[Download for Windows](https://github.com/lolipopp-cyber/loket-00-00-taman-maskot/releases/latest)**

Warning: flashing lights and loud sounds. You can reduce the flashes in Settings with **Light flashes**.

![Main menu](docs/screenshots/menu.jpg)

![The atrium](docs/screenshots/map_lobby.jpg)

![The Crawler](docs/screenshots/map_crawler.jpg)

![Captured](docs/screenshots/captured.jpg)

## Modes

- **Story: five chapters.** The Ticket Atrium, The Toy & Mascot Foundry, The Deep Sub-Levels & Abyssal Labs, The Overseer's Control Sector and The Prototype Core. One connected map with access cards, power levers, valves, terminals and three chases.
- **Campaign: 1,095 shifts.** Three years of night shifts in generated mazes. They become harder until the last night. Every seventh shift hides one of 157 secret files, which you can read again in **The Archive**.
- **Speedrun: 16 shifts.** A short run through all layers of the campaign.

Progress is stored in `midnight-booth.json` in the folder `%USERPROFILE%\AppData\LocalLow\Midnight Booth`. The story continues at the last finished task.

## The monsters

| Mascot | Place | Beware |
| --- | --- | --- |
| Bubu the Ticket Keeper | Chapters 1 and 2 | He hears you run |
| The Mimic | Chapters 1 and 2 | It stands among the staff statues and moves when you look away |
| The Crawler | Chapter 3 | It hunts on four hands and smells you in a locker |
| The Warden | Chapter 4 | He patrols with a lamp |
| The Prototype | Chapter 5 | He wakes up when the core shuts down |

## Controls

| Key | Action |
| --- | --- |
| WASD, mouse | Move, look |
| Shift | Run (loud) |
| Ctrl or C | Crouch (silent) |
| Space | Jump, skip a tape |
| E | Use, hold for levers, hide in a locker |
| F | Torch |
| Esc | Pause, close a terminal |

## Opening the project (Windows)

1. Install Unity `6000.0.85f2`. `claude-code/install-windows.ps1` can do it.
2. In Unity Hub, choose **Add project from disk** and pick this folder. The first import compresses the 4K textures and takes a while.
3. Open `Assets/Scenes/Main.unity` and press **Play**.

**Midnight Booth > Rebuild the Scenes** creates both scenes, the materials and the URP settings again.

## Build and tests

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe" -batchmode -projectPath . -executeMethod WindowsBuild.Run -logFile build.log
```

- Logic tests: **Window > General > Test Runner > EditMode**.
- The whole story, walked by the real character controller: `-executeMethod ArtStudio.CheckMap`.
- One full speedrun in the built game: start the program with `-batchmode -nographics -autotest -logFile autotest.log`. Exit code 0 means passed.
- The whole story in the built game, in real time: `-autotest-story -shots FOLDER -logFile story.log`.

## Structure

| Place | Content |
| --- | --- |
| `Assets/Scripts/StoryPlan.cs`, `TamanMission.cs`, `MissionItem.cs` | The five chapters as data, and the mission that runs them |
| `Assets/Scripts/MapHunter.cs`, `MascotAnimator.cs` | The story monsters on the NavMesh and their five clips |
| `Assets/Scripts/VoiceDirector.cs`, `Assets/Data/voice.json` | Voices and subtitles |
| `Assets/Scripts/SaveSystem.cs` | Progress as JSON |
| `Assets/Scripts/Maze.cs`, `Level.cs`, `ShiftData.cs` | Mazes from a seed and the difficulty of the 1,095 shifts |
| `Assets/Scripts/JumpscareController.cs`, `Assets/Shaders/RadialBlur.shader` | The capture |
| `Assets/Scripts/HudUI.cs`, `UiKit.cs`, `MenuStage.cs` | Every screen and the menu stage |
| `Assets/Editor` | Scene setup, import rules, checks, pictures and builds |
| `tools/blender` | The map and all mascots, sculpted by script in headless Blender |
| `tools/voice_lines.py`, `make_voice.py` | The dialogue and the voice effects |
| `tools/make_vhs.py` | The six VHS tapes from the pictures of `ArtStudio.FilmTapes` |
| `tools/fetch_textures.py` | Downloads the 4K textures |

## Third party assets

- Textures in `Assets/Textures/PBR_4K`: Poly Haven, CC0. See `CREDITS.md` in that folder.
- Voices: synthesized with [Piper](https://github.com/OHF-Voice/piper1-gpl) and the voices john, norman, bryce and kristin, which were trained on public domain recordings.
- Sound recordings: OpenGameArt, CC0. See `tools/audio_src/CREDITS.md`.
- Fonts Bebas Neue and Special Elite: licences in `Assets/Resources/UI`.
- Button icons: Material Design Icons (Apache 2.0).
