# From first sound to a finished mix

Updating from an earlier version or from Kinan AudioKit? Read the [upgrade notes](Migration.md) first.

## Install once

Use Unity 6000.3 or later. In **Window → Package Management → Package Manager**, open the plus menu and choose **Install package from tarball** for the release .tgz. Alternatively, choose **Install package from disk** and select package.json in a checkout, or **Install package from git URL** with a repository URL and tag. For traditional installation double-click the .unitypackage and import all required files. Keep only one installation. Remove the old package code before switching. Keep your Sounds, Imports, Resources, Mixes and Baked folders.

## Your first five minutes

1. Open **Window → SoundSmith → SoundSmith Studio**. Skip setup to use defaults. The game needs no account or review process.
2. Select **Sound Library** and drag an audio file from the Project window into **Drop audio here**. SoundSmith creates a sound in Assets/SoundSmith/Sounds. A sound holds instructions for playing one or more sound files.
3. In Designer, click **A Original** for the source or **B Edited** for your changes. Both buttons start playback, even outside Play Mode. Type a volume of 0.6, then press Save. Your edits stay in a private draft until you save. Undo with Ctrl/Cmd + Z.
4. Create an empty GameObject and add **Audio Emitter**. Assign the sound and leave **When to play** on *When this object appears*. For a menu sound, set **Play as** to 2D. Enter Play Mode. You can also [drag the Sound onto an object](#put-sounds-on-objects). A camera with a single enabled Audio Listener should hear the sound.
5. For a button click, set **When to play** to *Only when called* and attach the emitter's Play method to the button's On Click event. For music, set the sound's bus to Music, enable Loop and set **Play as** to 2D.

![An Audio Emitter in the Inspector](media/Inspector.png)

Every Sound field has a play button and an **Edit** button that opens Studio. Double-clicking a Sound in the Project window opens it too. Select an emitter to see its range in the Scene view. The small circle marks full volume, the large one the edge of the range.

![Range circles around a selected emitter](media/Range.png)

The **First Sound** example is available in Package Manager → Samples. Import it and follow the sample README to try an original glass chime.

![A music track in Sound Designer](media/Designer.png)

## Unity toolbar

![SoundSmith beside the Play controls](media/Toolbar.png)

**Click SoundSmith** beside Unity’s Play controls to open the Quick Panel. Right-click the button to focus Studio directly. Escape or a click outside the panel dismisses it. If the toolbar layout hides the button, open **Window → SoundSmith → SoundSmith Studio → Settings → Unity toolbar** and turn on **Show toolbar button**. You can also use Unity’s toolbar customization menu to reposition the button.

![Recent sounds in Edit Mode](media/QuickPanel.png)

- **Edit Mode** shows up to three recent Sounds for this project. The small triangle plays one edited take from the saved Sound, even if it loops. Press the square to stop. Click a name to open Designer. Closing the panel stops its preview. Use Studio for unsaved edits.
- **Play Mode** shows active voices, capacity, peak, live effects, dropped requests and steals. A colored dot on the toolbar means the current pool has dropped requests. Open Monitor for individual playback decisions. Viewing the panel does not start the audio pool.
- **Settings** lets you hide the name for a compact icon, link or independently choose a palette, turn off recent Sounds and warnings, and adjust shine duration from 250 to 1,500 ms. The default 500 ms sweep runs on hover or keyboard focus. Occasionally also runs it every 14 seconds. Turn off Interface animations to disable all sweeps.

### Drop recordings on SoundSmith

Drag one or more MP3 or WAV files from the Project window or your desktop onto the toolbar button. The border changes color for a supported drop. The Studio prompts you about unsaved edits before importing anything.

| Dropped item | Result |
|---|---|
| An existing project clip | The Sound references the existing AudioClip. |
| An external MP3 or WAV | A copy is imported under `Assets/SoundSmith/Imports`. The external original is untouched. |
| Multiple recordings | One Sound per supported recording. Designer opens the first successful result. Find the rest in Library. |

New Sounds are saved under `Assets/SoundSmith/Sounds`. Name collisions get unique filenames. Check the Studio footer if an item was skipped. Removing a Sound leaves its source clips intact.

## Sound Library

![Library with per-sound playback, Loop and Delete Sound](media/Library.png)

Search by name. Click **Play** to listen to the edited sound or **Stop** to return to its saved start. Click the sound name for detailed controls. Library and Designer share one active preview and one draft. Changing **Loop** in either place updates that draft. Press **Save** to keep the change in your game.

### Listen from a timestamp

1. Hover over the waveform of a two-minute track. About a quarter of the way across, the label shows **00:32.0**.
2. Click there to play from that time. The arrow keys move one second on a focused waveform. Hold Shift to step by a tenth of a second.
3. For an in-game starting point, open Sound Designer and press **Set Start** at the position you want. A second marker records the choice. Continue listening elsewhere without moving it.
4. Save to use that point on the first pass. Add an [end](#play-only-a-part-of-a-recording) to play only a part. The seconds refer to the source recording, even when pitch changes. Make sure the position is inside every variation. By default Loop repeats from 00:00. An active loop region narrows playback to that range. **Reset** and Save restore the intro.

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

## Pitch movement

![Sound Designer with the pitch movement checkbox enabled](media/PitchMovement.png)

1. Select a Sound in the Library. Open **Playback** and check **Pitch movement**.
2. Choose **Back And Forth**, set **From** to 0.8, **To** to 1.2 and **Seconds / move** to 1. Turn on **Loop** for a short clip.
3. Press **B Edited** in Edit Mode. The pitch rises for one second and falls for one second. Drag either dial while listening. Shorten the time to speed up the sweep.
4. Use **A Original** to compare, then **Save** or **Discard**.

[Play a short demo rendered by SoundSmith](media/Pitch-Movement.wav). Hear One Way at 0 seconds, Back and Forth at 3.25 seconds, then Random Glide at 6.5 seconds.

| Mode | What happens | Try it for |
|---|---|---|
| One Way | Moves once, then holds. Swap the endpoints to move down. | A power-up or engine shutdown |
| Back And Forth | Reverses direction at each endpoint | A warning siren |
| Random Glide | Picks a new target in the range each move and travels smoothly to it | Wind or unstable machinery |

Pitch also changes playback speed and duration. **Pitch ±** shifts both endpoints once per play. Leave it at zero to use the exact range. The final speed stays between 0.1× and 3×. Movement starts with each trigger, continues through loops and pauses with the voice. Game playback updates each frame, so very fast sweeps may be less smooth at low frame rates.

## Variations and layers

- Open **Source clips**, add recordings and set relative weights. A weight of 3 plays about three times as often as 1. Zero excludes a take. **Avoid repeats** skips the last recording when an alternative exists. With two recordings this alternates them. Network events use the shared seed instead of local history.
- **Balance loudness** measures the average signal level (RMS) and reduces louder takes to match the quietest audible take. Silence stays unchanged. This is a relative adjustment, not a broadcast loudness measurement. **Reset levels** removes it.
- **Try 5 plays** auditions five independent triggers, including random pitch, pan and volume. Each take plays once even when Loop is enabled. Stop ends the sequence early.
- Open **Layers** and add a recording. Try an impact with a quieter echo delayed by 0.15 seconds. Each layer has delay, pitch, volume and pan. The same layers overlay every variation. A mix over full scale is attenuated to protect peaks.
- **Tone & room** offers Underwater, Cave, Radio, Telephone and Distant explosion. Each starts from neutral settings and switches to Live. Undo restores the previous tone.

## Put sounds on objects

*New in 0.4.*

SoundSmith creates its `SoundSmith` object with all voices by itself, the first time something plays. You only decide which object makes the sound and when. There are four ways to connect them:

- Drag a Sound from the Project window **onto an object** in the Hierarchy or Scene view.
- Press **Attach** on a Sound in the Library. It goes to the object selected in the Hierarchy.
- Open **Where it plays** in Sound Designer and choose **As a child** or **On the object**.
- Use **GameObject → Audio → SoundSmith Emitter**, or add **Audio Emitter** yourself.

A child is best for something like an engine, because you can move it to the hood of the car. Use the object itself for collisions and triggers, since those need its Collider.

![Audio Emitter options with a hint about a missing Collider](media/Emitter.png)

| Setting | Choices |
|---|---|
| **Play as** | *Same as the Sound*, *3D (from this object)* or *2D (everywhere)*. Set the normal choice once in the Sound. Change it here only for exceptions. |
| **When to play** | *When this object appears*, *When something hits it*, *When something enters its trigger* or *Only when called* from a script or button. **Only for tag** limits it to the player, for example. |
| **Voice** | *Shared* uses SoundSmith's pool and suits almost everything. *Own* puts an AudioSource on the object. It is never cut off, does not count toward the voice budget and accepts Unity's audio filters. |

Use **Own** for a few important objects, such as the player's car, not for fifty torches. Up to 64 emitters can use it. It plays one sound at a time and ends with its object, so a fade on destroy needs a shared voice. If you set the AudioSource's rolloff to Custom, SoundSmith keeps your curve.

Set the pitch of an engine from your car script:

```csharp
[SerializeField] AudioEmitter engine;
void Update() => engine.SetPitch(Mathf.Lerp(0.8f, 2f, speed / maxSpeed));
```

### See who plays a sound

![A cut recording and the list of objects that play it](media/Placement.png)

**Where it plays** lists every object, prefab, script field and network catalog that uses the Sound, and when it plays. For emitters it also names the button events that call them. **Show** selects the object and opens its scene if needed. The Library shows the same in one line, so *Nobody plays this yet* points to sounds you forgot. Sounds that a script loads by name cannot be found this way. Use **Notes** for those.

## Play only a part of a recording

*New in 0.4.*

Drag the two handles at the ends of the waveform in Sound Designer, or press **Set Start** and **Set End** at the position you hear. You can also type the times. Only the bright part plays. **Reset** brings back the whole recording.

- Your recording is never changed, and no new file is needed. **A Original** still plays all of it.
- With **Loop** on, the selected part repeats. Save renders it as a WAV so the loop has no gap.
- **Bake WAV** renders only the selected part, followed by its reverb.
- The same times apply to every variation. The end gets a very short fade to avoid a click.

## Loops in your level

Place as many torches, waterfalls and machines as the level needs. SoundSmith decides which of them get a voice.

- A loop that is **out of range** waits without using a voice. It starts when the listener arrives.
- **Max instances** sets how many copies of one looping Sound play at once. The nearest win and the others wait.
- When the pool is full, one-shots replace other one-shots first. Loops give up voices only when they hold more than half of the gameplay share. The farthest goes first.
- A waiting loop **resumes on its own**, at the point it would have reached. Give important loops a lower Priority number so they never have to.

Monitor lists the loops that are waiting. This applies to emitters and to loops you start from a script. Stop a loop to end it for good.

## Music and pause menus from a script

```csharp
SoundSmithAudio.PlayMusic(theme, fadeDuration: 2f);   // Call it in every scene. A track that is already playing continues.
SoundSmithAudio.StopMusic(fadeDuration: 1f);

SoundSmithAudio.PauseBus(AudioBus.Gameplay);          // Open the menu. UI and music go on.
SoundSmithAudio.PauseBus(AudioBus.Gameplay, false);   // Close it. Sounds continue where they stopped.

if (!SoundSmithAudio.IsPlaying(alarm)) SoundSmithAudio.Play(alarm);
SoundSmithAudio.StopBus(AudioBus.Ambience, fadeDuration: 0.5f);
```

While a bus is paused, new one-shots on it are skipped. New loops and music begin when it resumes. Use `AudioBus.Master` for everything.

## Fades and loop regions

Expand **Fades & loop region**. Enter a fade duration and click its curve to edit it. The horizontal axis runs from beginning to end, the vertical axis from silence to full volume. Fade in uses elapsed seconds. Natural fade out uses the last source seconds of a non-looping clip. A scripted fade-out uses the same curve with its own duration.

Enable **Loop** and **Loop region**. Type In and Out times or set them from the waveform playhead. For a musical phrase from 12 to 16 seconds, both first and later passes stay in that range. Set Start inside it to adjust only the first pass. Pick matching edges near zero amplitude to avoid clicks. Every source must contain the selected range.

**Save in Studio** after changing layers or regions. Studio renders a separate WAV for each variation under Assets/SoundSmith/Mixes. Your recordings stay intact. A result of 10 seconds or more loads like the recording it came from, so streamed music stays streamed. Shorter results are uncompressed. These files trade storage for a single voice per play. Keep them with the Sound when moving projects. Use **Rebuild mix** inside Layers after changing a source outside Studio. Saving again keeps older versions. Remove them with [Generated files](#clean-up-generated-files). Rendering supports mono/stereo and up to 32 million interleaved samples per source, with up to 16 million frames in a layered mix.

## Delete a sound

Click **Delete Sound** on a Library row or in Designer. Verify the asset path before confirming. This moves only the sound ScriptableObject to the system trash. The original recordings and baked WAVs remain. Any scenes, emitters or catalogs referencing that sound will need a replacement. Use **Remove** inside Source clips to detach only one variation instead.

## Live or baked

**Dry** skips tone processing. Use **Live** for changing parameters during play. EQ uses three peaking filters and two cuts. The room uses a short early reflection and four feedback lines. **Bake WAV** renders new 16-bit PCM files including the tail. Loops use a preroll and preserve length. Edit clean loops at zero crossings. Rebaking preserves old files so undo and existing references remain safe. Remove obsolete files with [Generated files](#clean-up-generated-files). Baked sounds retain original references for editing, so check build size and import settings.

For imported compressed or streaming audio, the first preview imports a temporary copy and removes it after decoding. SoundSmith keeps one decoded source in a temporary local file and reads small blocks as you listen. Allow free disk space for long tracks. The editor clears the cache when you change sounds or close Studio. The first listen may take longer on large files. Surround audio is folded into stereo for Edited preview. Your game import settings stay unchanged. For WAV baking, use mono or stereo sources. Imported compressed files are decoded through a temporary copy. The offline render limit is 32 million interleaved samples per source. Avoid baking long music in the editor. Output is clamped, so large boosts can distort. Save Preset copies tone parameters, and Load Preset applies a copy. EQ and reverb happen before pitch in a bake and after source playback in Live, so pitch changes can sound different.

## Choose a budget

![Performance view showing requested and effective voice counts](media/Performance.png)

Start on Mobile Low for constrained phones, Mobile Balanced for typical devices and PC Balanced for desktop. Those are starting points. Test the busiest part of your game on real hardware. A voice is one reusable AudioSource, even for an overlapping copy of a sound. The engine can also have other sources, so reserve headroom for them.

Choose a preset for each platform or choose Custom and save the sliders. **Use for both platforms** applies the custom values to both. Unity's current real-voice limit and headroom cap SoundSmith's pool. The editor previews the local limit. The player's limit can differ. The first segment is gameplay, followed by music and UI. Live effects share this pool. A voice can ring out after the source ends.

Open **Monitor** during play. Dropped means capacity blocked a request. Throttled means cooldown or concurrency prevented it. Culled means a one-shot outside its range. Stolen means an existing sound gave up its voice. Waiting loops are out of range or queued and return on their own. If repeated hits dominate, reduce their Max instances or add a cooldown before raising the budget. Check DSP CPU and memory using Unity's Audio Profiler. Reinitialize at loading screens only.

## Diagnose audio

Open **More → Monitor** during playback. Sound Inspector keeps the latest 128 playback decisions and steals in the editor. Freeze the list to inspect voice numbers, cooldowns, instance limits, distance, priority and effect fallback. Clear history to focus on the next action. Review the budget hint before increasing the pool.

![Diagnostics panel in SoundSmith Studio](media/Diagnostics.png)

**More → Diagnostics → Scan library** checks saved assets, prefab emitters and catalog references. Review missing variations, outdated mixes and repeated clips. File comparison detects byte-identical recordings even when renamed. It does not recognize re-encoded copies. The memory estimate assumes all imported samples are decoded as 32-bit floats. Use Unity Profiler to measure actual device usage. Android and PC suggestions are advisory. Review import changes by ear.

In Play Mode, select a saved Sound and press **Run burst**. The test makes 10–2,000 requests in a temporary muted pool using your desktop profile. It reports accepted, stolen, dropped, throttled and invalid requests. Elapsed time measures the request loop only. Try a short effect with a cooldown, then compare the results with the cooldown removed. The test leaves active game voices and history alone.

### Clean up generated files

**More → Diagnostics → Generated files → Find unused files** checks every asset for references to the WAVs in Assets/SoundSmith/Mixes and Baked. **Move to trash** asks first and checks again. It only considers files that Studio named itself, so recordings you put in those folders stay. Save your scenes before you start. After cleaning up, Undo in Studio cannot return to an older mix or bake.

### Read the Console

SoundSmith explains setup mistakes once per object: a missing Sound, a Sound without recordings, a mix that was never rendered, a start time past the end or Multiplayer events while Multiplayer is off. Click the message to find the object. This works in the editor and in development builds. Turn it off with **Settings → Console warnings**.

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
- **Sound has a valid handle but is silent** — A loop can wait for the listener or for a free voice. Check `handle.IsWaiting` or the Waiting loops list in Monitor.
- **Effects are missing in a Web build** — Browsers cannot run Live processing in Unity. Bake those Sounds.
- **'Play' does not exist in the namespace 'MyGame.Audio'** — Use `SoundSmithAudio`, the current name of `Audio`.
- **Cannot convert from 'Sound' to 'Kinan.SoundSmith.Sound'** — Your project has its own Sound class. Add `using SmithSound = Kinan.SoundSmith.Sound;` and declare the field as `SmithSound`.
- **A generated clip stops after plugging in headphones** — Unity empties clips made with AudioClip.Create when the audio device changes. Create it again in `AudioSettings.OnAudioConfigurationChanged`. Imported recordings continue.
- **Extra memory** — Reduce Live FX capacity, keep streaming music dry and profile imported clip formats. Voice count alone does not determine audio memory.
- **Duplicate type errors** — Keep one install. Do not combine UPM with a traditional Assets copy.
