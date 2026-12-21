# From first sound to a finished mix

Moving from Kinan AudioKit? Read the [migration guide](Migration.md) first.

## Install once

Use Unity 6000.3 or later. In **Window → Package Management → Package Manager**, open the plus menu and choose **Install package from tarball** for the release .tgz. Alternatively, choose **Install package from disk** and select package.json in a checkout, or **Install package from git URL** with a repository URL and tag. For traditional installation double-click the .unitypackage and import all required files. Keep only one installation. Remove the old package code before switching. Keep your Sounds, Resources and Baked folders.

## Your first five minutes

1. Open **Window → SoundSmith → SoundSmith Studio**. Skip setup to use defaults. The game needs no account or review process.
2. Select **Sound Library** and drag an audio file from the Project window into **Drop audio here**. SoundSmith creates a sound in Assets/SoundSmith/Sounds. A sound holds instructions for playing one or more sound files.
3. In Designer, click **A Original** for the source or **B Edited** for your changes. Both buttons start playback, even outside Play Mode. Type a volume of 0.6, then press Save. Your edits stay in a private draft until you save. Undo with Ctrl/Cmd + Z.
4. Create an empty GameObject and add **Audio Emitter**. Assign the sound, turn Spatial off for a menu sound and enable Play On Enable. Enter Play Mode. A camera with a single enabled Audio Listener should hear the sound.
5. For a button click, disable Play On Enable and attach the emitter's Play method to the button's On Click event. For music, set the sound's bus to Music, enable Loop and disable Spatial.

The **First Sound** example is available in Package Manager → Samples. Import it and follow the sample README to try an original glass chime.

![A music track in Sound Designer](media/Designer.png)

## Sound Library

![Library with per-sound playback, Loop and Delete Sound](media/Library.png)

Search by name. Click **Play** to listen to the edited sound or **Stop** to return to its saved start. Click the sound name for detailed controls. Library and Designer share one active preview and one draft. Changing **Loop** in either place updates that draft. Press **Save** to keep the change in your game.

### Listen from a timestamp

1. Hover over the waveform of a two-minute track. About a quarter of the way across, the label shows **00:32.0**.
2. Click there to play from that time. The arrow keys move one second on a focused waveform. Hold Shift to step by a tenth of a second.
3. For an in-game starting point, open Sound Designer and press **Set Start** at the position you want. A second marker records the choice. Continue listening elsewhere without moving it.
4. Save to use that point on the first pass. The seconds refer to the source recording, even when pitch changes. Make sure the position is inside every variation. Loop repeats from 00:00. **Reset** and Save restore the intro.

### Save or discard

Use the footer or Ctrl/Cmd + S to save the selected sound. **Discard** restores the saved version. One Ctrl/Cmd + Z recovers discarded edits. Choosing another sound asks whether to save, discard or cancel. Presets, profile budgets and mixer defaults use separate controls.

**Bake WAV** asks for **Save & Bake** if you have unsaved edits. Cancel keeps the draft intact. A failed save prevents baking. If the bake itself fails, your saved settings remain and you can retry.

## Themes

Use the top bar or Settings to change the theme on this computer. Use **More** for performance budgets, diagnostics, help and setup. The switch between Basic and Advanced keeps your current values.

| Day | Dark |
| --- | --- |
| ![Day](media/Day.png) | ![Dark](media/Library.png) |
| **Burgundy** | **Lagoon** |
| ![Burgundy](media/Burgundy.png) | ![Lagoon](media/Lagoon.png) |

## Learn the controls

Hover over a label or knob for guidance. Drag a knob vertically, hold Shift for precision, double-click to reset, or use the number field. Use the arrow keys on a focused knob. Right-click a dial to copy its value. F1 opens Help. The Basic button reveals Advanced controls.

| Setting | What to listen for | Try this |
|---|---|---|
| Volume | How loud the recording is | Start around 0.7 so other sounds have room |
| Pitch | Speed and musical pitch change together | 2 plays an octave higher in half the time |
| Pan | Left or right in stereo | 0 is centered |
| Variation ± | A new random offset on each trigger | Pitch ±0.06 for footsteps |
| Fade in | Time until full level | 0.25 seconds for wind |
| Bass, mid, treble | Weight, presence and brightness in dB | Try +2 bass, lower volume if distorted |
| Mid Hz and Q | Which frequencies change and how narrow the band is | 1000 Hz and Q 1 for presence |
| Low cut and high cut | Remove rumble or soften high frequencies | High cut 2000 Hz for muffling |
| Room size and mix | Echo spacing and proportion of processed sound | Size 0.65, mix 0.2 for a small hall |
| Decay and pre-delay | Tail length in seconds and gap before the room in milliseconds | 1.4 s and 15 ms |
| Reflections, density, diffusion | Early echoes, spacing and feedback spread | Increase diffusion to smooth repeats |
| Damping and Damp Hz | How quickly high frequencies soften | Increase damping for a warmer tail |
| 3D blend, near and range | Strength and range of positional attenuation | Blend 1 for a world sound, range 20 |
| Doppler and spread | Pitch as objects move and stereo width | Leave Doppler at 0 for top-down games |
| Priority, max instances, cooldown | Protection, overlap and time between accepted triggers | Priority 40 for important warnings |

Play imported mono or stereo WAV and MP3 files in Edit Mode. **B Edited** plays the chosen variation using its volume, pitch, pan, fade and processing. Changing a parameter keeps the playhead moving. Editing tone or reverb activates Live. **A Original** switches to the untreated recording at the same time. Stop ends playback. Space stops or replays your last choice in Designer.

Both buttons use the same Studio transport in Edit and Play Mode. Gameplay uses the runtime voice pool. Compare the same clip at base pitch and volume with neutral bus levels and no variations. Test randomization, 3D, mixer routing and the live effect budget in a real scene. Device output and resampling can also affect the result.

## Delete a sound

Click **Delete Sound** on a Library row or in Designer. Verify the asset path before confirming. This moves only the sound ScriptableObject to the system trash. The original recordings and baked WAVs remain. Any scenes, emitters or catalogs referencing that sound will need a replacement. Use **Remove** inside Source clips to detach only one variation instead.

## Live or baked

**Dry** skips tone processing. Use **Live** for changing parameters during play. EQ uses three peaking filters and two cuts. The room uses a short early reflection and four feedback lines. **Bake WAV** renders new 16-bit PCM files including the tail. Loops use a preroll and preserve length. Edit clean loops at zero crossings. Rebaking preserves old files so undo and existing references remain safe. Remove obsolete files only after checking references. Baked sounds retain original references for editing, so check build size and import settings.

For imported compressed or streaming audio, the first preview imports a temporary copy and removes it after decoding. SoundSmith keeps one decoded source in a temporary local file and reads small blocks as you listen. Allow free disk space for long tracks. The editor clears the cache when you change sounds or close Studio. The first listen may take longer on large files. Surround audio is folded into stereo for Edited preview. Your game import settings stay unchanged. For WAV baking, use mono/stereo Decompress On Load sources. The offline render limit is 32 million interleaved samples per source. Avoid baking long music in the editor. Output is clamped, so large boosts can distort. Save Preset copies tone parameters, and Load Preset applies a copy. EQ and reverb happen before pitch in a bake and after source playback in Live, so pitch changes can sound different.

## Choose a budget

![Performance view showing requested and effective voice counts](media/Performance.png)

Start on Mobile Low for constrained phones, Mobile Balanced for typical devices and PC Balanced for desktop. Those are starting points. Test the busiest part of your game on real hardware. A voice is one reusable AudioSource, even for an overlapping copy of a sound. The engine can also have other sources, so reserve headroom for them.

Choose a preset for each platform or choose Custom and save the sliders. **Use for both platforms** applies the custom values to both. Unity's current real-voice limit and headroom cap SoundSmith's pool. The editor previews the local limit. The player's limit can differ. The first segment is gameplay, followed by music and UI. Live effects share this pool. A voice can ring out after the source ends.

Open **Monitor** during play. Dropped means capacity blocked a request. Throttled means cooldown or concurrency prevented it. Culled means outside the trigger range. Stolen means an existing request gave up a voice. If repeated hits dominate, reduce their Max instances or add a cooldown before raising the budget. Check DSP CPU and memory using Unity's Audio Profiler. Reinitialize at loading screens only.

## Settings and optional features

![Settings with project features disabled](media/Settings.png)

The custom pointer belongs to the Studio window. Disable it in Settings to restore the normal cursor. Tooltips, animations and Basic/Advanced mode are local to the developer. Project-level settings belong to the team.

**Multiplayer** exposes the catalog workflow. Give each sound a stable positive ID. Your network library sends the event and handles permissions. Each client chooses its own performance profile. See [the integration handoff](../AI_HANDOFF.md) for timing, duplicate suppression and limitations.

**Audio rights checker** is entirely optional. You can ship without opening it. When enabled, Scan Assets builds a local inventory including unused files. Add owner, license, proof reference and credit information. Trigger Record review after checking each source, then export Markdown review and credits. Review external downloads, bundles and store marketing assets separately. Records under ProjectSettings may be shared through source control. Avoid secrets and personal information.

Online recognition is a separate opt-in. Set AUDD_API_TOKEN outside the project before launching Unity. Confirm each upload to [AudD](https://docs.audd.io/) for one excerpt of at most 10 seconds. Your account may be charged. Only send material you may share. No match is not clearance. A match can be licensed. Keep original permissions and check [Apple's guidelines](https://developer.apple.com/app-store/review/guidelines/#intellectual-property) and [Google Play's policy](https://support.google.com/googleplay/android-developer/answer/9888072?hl=en) yourself.

## Troubleshooting

- **Silent game** — Uncheck Disable Unity Audio, confirm one listener, inspect mixer gains and verify a valid clip. Check distance and source budget.
- **Cannot preview** — Wait for the file to finish importing. For streaming sources, select an imported audio file. Choose Live to hear EQ and reverb. The editor transport uses an internal Unity API that may change. Test playback in Play Mode when unavailable.
- **Loop survives a scene change** — Stop its handle or enable Stop On Disable on the emitter.
- **Extra memory** — Reduce Live FX capacity, keep streaming music dry and profile imported clip formats. Voice count alone does not determine audio memory.
- **Duplicate type errors** — Keep one install. Do not combine UPM with a traditional Assets copy.
