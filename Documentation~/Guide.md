# From first sound to a finished mix

## Install once

Use Unity 6000.3 or later. In **Window → Package Management → Package Manager**, open the plus menu and choose **Install package from tarball** for the release .tgz. Alternatively, choose **Install package from disk** and select package.json in a checkout, or **Install package from git URL** with a repository URL and tag. For traditional installation double-click the .unitypackage and import all required files. Keep only one installation. Remove the old package code before switching. Keep your Cues, Resources and Baked folders.

## Your first five minutes

1. Open **Window → Kinan AudioKit → Audio Studio**. Skip setup to use defaults. The game needs no account or review process.
2. Select **Library** and drag an audio file from the Project window into **Drop audio here**. AudioKit creates a cue in Assets/KinanAudioKit/Cues. A cue holds instructions for playing one or more sound files.
3. Press **Play** in Designer. Use **B Processed** to switch to **A Original**. Type a volume of 0.6, then press Save. The controls edit the cue directly. Undo with Ctrl/Cmd + Z.
4. Create an empty GameObject and add **Audio Emitter**. Assign the cue, turn Spatial off for a menu sound and enable Play On Enable. Enter Play Mode. A camera with a single enabled Audio Listener should hear the sound.
5. For a button click, disable Play On Enable and attach the emitter's Play method to the button's On Click event. For music, set the cue's bus to Music, enable Loop and disable Spatial.

The **First Sound** example is available in Package Manager → Samples. Import it and follow the sample README to try an original glass chime.

![The Designer shows a chime waveform above the four playback controls](media/Designer.png)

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

Edit Mode B auditions the selected variation's first 20 seconds, with volume, pan, pitch and tone. It restarts after a short editing pause. A plays the source. Room attenuation, gameplay variation, scheduling and mixer routing need Play Mode. In Play Mode B goes through the game pool. Volume, base pitch, pan and live tone update on active voices. Replay for new routing, processing mode, variants and spatial settings.

## Live or baked

**Dry** skips tone processing. Use **Live** for changing parameters during play. EQ uses three peaking filters and two cuts. The room uses a short early reflection and four feedback lines. **Bake WAV** renders new 16-bit PCM files including the tail. Loops use a preroll and preserve length. Edit clean loops at zero crossings. Rebaking preserves old files so undo and existing references remain safe. Remove obsolete files only after checking references. Baked cues retain original references for editing, so check build size and import settings.

Use mono/stereo Decompress On Load sources for preview processing and baking. The offline render limit is 32 million interleaved samples per source. Avoid baking long music in the editor. Output is clamped, so large boosts can distort. Save Preset copies tone parameters, and Load Preset applies a copy. EQ and reverb happen before pitch in a bake and after source playback in Live, so pitch changes can sound different.

## Choose a budget

![Performance view showing requested and effective voice counts](media/Performance.png)

Start on Mobile Low for constrained phones, Mobile Balanced for typical devices and PC Balanced for desktop. Those are starting points. Test the busiest part of your game on real hardware. A voice is one reusable AudioSource, even for an overlapping copy of a sound. The engine can also have other sources, so reserve headroom for them.

Choose a preset for each platform or choose Custom and save the sliders. **Use for both platforms** applies the custom values to both. Unity's current real-voice limit and headroom cap AudioKit's pool. The editor previews the local limit. The player's limit can differ. The orange segment is gameplay, mint is music and lavender is UI. Live effects share this pool. A voice can ring out after the source ends.

Open **Monitor** during play. Dropped means capacity blocked a request. Throttled means cooldown or concurrency prevented it. Culled means outside the trigger range. Stolen means an existing request gave up a voice. If repeated hits dominate, reduce their Max instances or add a cooldown before raising the budget. Check DSP CPU and memory using Unity's Audio Profiler. Reinitialize at loading screens only.

## Settings and optional features

![Settings with project features disabled](media/Settings.png)

The custom pointer belongs to the Studio window. Disable it in Settings to restore the normal cursor. Tooltips, animations and Basic/Advanced mode are local to the developer. Project-level settings belong to the team.

**Multiplayer** exposes the catalog workflow. Give each sound a stable positive ID. Your network library sends the event and handles permissions. Each client chooses its own performance profile. See [the integration handoff](../AI_HANDOFF.md) for timing, duplicate suppression and limitations.

**Audio rights checker** is entirely optional. You can ship without opening it. When enabled, Scan Assets builds a local inventory including unused files. Add owner, license, proof reference and credit information. Trigger Record review after checking each source, then export Markdown review and credits. Review external downloads, bundles and store marketing assets separately. Records under ProjectSettings may be shared through source control. Avoid secrets and personal information.

Online recognition is a separate opt-in. Set AUDD_API_TOKEN outside the project before launching Unity. Confirm each upload to [AudD](https://docs.audd.io/) for one excerpt of at most 10 seconds. Your account may be charged. Only send material you may share. No match is not clearance. A match can be licensed. Keep original permissions and check [Apple's guidelines](https://developer.apple.com/app-store/review/guidelines/#intellectual-property) and [Google Play's policy](https://support.google.com/googleplay/android-developer/answer/9888072?hl=en) yourself.

## Troubleshooting

- **Silent game** — Uncheck Disable Unity Audio, confirm one listener, inspect mixer gains and verify a valid clip. Check distance and source budget.
- **Cannot preview** — Wait for loading or use Decompress On Load. The editor transport uses an internal Unity API that may change. Test playback in Play Mode when unavailable.
- **Loop survives a scene change** — Stop its handle or enable Stop On Disable on the emitter.
- **Extra memory** — Reduce Live FX capacity, keep streaming music dry and profile imported clip formats. Voice count alone does not determine audio memory.
- **Duplicate type errors** — Keep one install. Do not combine UPM with a traditional Assets copy.
