![SoundSmith · Audio tools for Unity](Documentation~/media/banner.svg)

<p align="center">
  <img alt="Unity 6000.3" src="https://img.shields.io/badge/Unity-6000.3-333c4b?style=flat-square">
  <a href="https://github.com/Kinan02/SoundSmith/releases/tag/v0.4.1"><img alt="Release v0.4.1" src="https://img.shields.io/badge/release-v0.4.1-ffba54?style=flat-square"></a>
  <img alt="MIT" src="https://img.shields.io/badge/license-MIT-60dac3?style=flat-square">
  <img alt="UPM and Assets packages" src="https://img.shields.io/badge/install-UPM%20%7C%20Assets-a897fb?style=flat-square">
</p>

<p align="center"><a href="#new-in-v040">What’s new</a> · <a href="#install">Install</a> · <a href="Documentation~/Guide.md">Illustrated guide</a> · <a href="AI_HANDOFF.md">API &amp; AI handoff</a> · <a href="#measurements">Benchmarks</a> · <a href="CHANGELOG.md">Changelog</a></p>

**Drag a WAV or MP3 onto the Unity toolbar, shape it while it plays, and use it in your game with one line of C# or an Audio Emitter.** SoundSmith is an open-source audio manager for small and medium-sized Unity games on mobile and PC.

## New in v0.4.0

**Drag a Sound onto an object and it plays there.** Choose what starts it, whether it is 3D or 2D, and see at a glance which objects play each sound.

![Sound Designer with a cut recording and the list of objects that play it](Documentation~/media/Placement.png)

| | |
|---|---|
| **On your objects** | Drop a Sound on an object in the Hierarchy, or press **Attach** in Studio. Start it when the object appears, on a collision, on a trigger or from a script. |
| **3D or 2D** | Set it once in the Sound. Any emitter can override it. |
| **Shared or own voice** | Most sounds share SoundSmith's voices. Give the player's car its own AudioSource, which is never cut off and accepts Unity's audio filters. |
| **Who plays what** | **Where it plays** reads your scenes, prefabs, scripts and button events. *Nobody plays this yet* points to sounds you forgot. |
| **Cut** | Drag two handles on the waveform to play only a part. No baking, and your recording stays unchanged. |

[Put sounds on objects](Documentation~/Guide.md#put-sounds-on-objects) · [Cut a recording](Documentation~/Guide.md#play-only-a-part-of-a-recording) · [Upgrade notes](Documentation~/Migration.md#from-031-to-040) · [Full changelog](CHANGELOG.md)

Version 0.4.1 fixes an empty Library in projects that have a class or enum of their own named `Sound`.

Since 0.3.1, loops that start out of range or lose their voice come back on their own, and `SoundSmithAudio` offers `StopMusic`, `IsPlaying`, `StopBus` and `PauseBus`.

## Unity toolbar and sound design

![The SoundSmith button beside Unity’s Play controls](Documentation~/media/Toolbar.png)

<table>
<tr>
<td width="44%" align="center"><img src="Documentation~/media/QuickPanel.png" alt="SoundSmith Quick Panel showing three recent sounds and shortcuts to the Library, Mixer and Settings" width="338"></td>
<td>

**Quick Panel**

Click **SoundSmith** beside Play to audition a recent Sound. Right-click to open the full Studio. In Play Mode, the panel shows active voices, live effects, dropped requests and steals.

Drop one or more MP3 or WAV recordings on the button. Designer opens the first Sound. The rest are available in the Library.

[Customize the toolbar](Documentation~/Guide.md#unity-toolbar)

</td>
</tr>
</table>

| In Sound Designer | Try it in your game |
|---|---|
| **Pitch movement** | Make a power-up rise once, a siren sweep back and forth, or a wind loop glide between random pitches. |
| **Weighted variations** | Make one footstep rarer, avoid immediate repeats and match average levels. Press **Try 5 plays** to listen. |
| **Layers and loop regions** | Combine impact and debris, or repeat just the musical phrase you want. Save a WAV per variation so each play uses one voice. |
| **Fade curves and presets** | Shape the start and end of a sound or try Underwater, Cave, Radio, Telephone and Distant explosion. |
| **Playback diagnostics** | See why a sound was skipped, scan for missing or duplicate clips, and run a muted stress test. |

[Hear the three pitch modes](Documentation~/media/Pitch-Movement.wav) · [See the controls](#shape-a-sound-while-it-plays) · [Troubleshoot playback](#diagnose-playback)

## Install

Use Unity 6000.3 or later with Unity Audio enabled. Choose one installation method.

**Package Manager** → **+** → **Install package from git URL**

```text
https://github.com/Kinan02/SoundSmith.git#v0.4.1
```

| Download | In Unity |
|---|---|
| [UPM tarball](https://github.com/Kinan02/SoundSmith/releases/download/v0.4.1/com.kinanalesh.soundsmith-0.4.1.tgz) | Package Manager → + → Install package from tarball |
| [Unity asset package](https://github.com/Kinan02/SoundSmith/releases/download/v0.4.1/SoundSmith-0.4.1.unitypackage) | Double-click the file and import under Assets/SoundSmith |
| [Source archive](https://github.com/Kinan02/SoundSmith/releases/download/v0.4.1/SoundSmith-0.4.1-source.zip) | Extract the ZIP, then choose Install package from disk and select package.json |

[Release notes and checksums](https://github.com/Kinan02/SoundSmith/releases/tag/v0.4.1) · [Upgrading](Documentation~/Migration.md)

Open **Window → SoundSmith → SoundSmith Studio**. Skip setup or choose a starting profile for each platform. The optional First Sound sample includes an original chime. Use Package Manager → Samples to import it in UPM installations.

## Your first sound

1. Drop an MP3 or WAV on the **SoundSmith** toolbar button, or drag an AudioClip into **Sound Library → Drop audio here**.
2. Select **Live**, turn Room Mix up to 0.2 and press **B Edited**. Compare with **A Original** and press **Save**.
3. Attach **Audio Emitter** to a GameObject and assign your sound. Or call it from a script.

```csharp
using Kinan.SoundSmith;
using UnityEngine;

public sealed class PickupSound : MonoBehaviour
{
    [SerializeField] Sound pickup;
    public void Collect() => SoundSmithAudio.PlayAt(pickup, transform.position);
}
```

If you use assembly definitions, add a reference to `Kinan.SoundSmith`. For UI, use `SoundSmithAudio.Play(pickup)`. For music, try `SoundSmithAudio.PlayMusic(theme, fadeDuration: 2f)`. For a pause menu, use `SoundSmithAudio.PauseBus(AudioBus.Gameplay)`.

If your project already has its own `Sound` class, add `using SmithSound = Kinan.SoundSmith.Sound;` and declare fields as `SmithSound`.

## SoundSmith Studio

![SoundSmith Library in Unity with full-length audio previews](Documentation~/media/Library.png)

Hover over a waveform to see the time. Click to listen from that position in Edit Mode. Select the sound name to open **Sound Designer**. Try **Set Start** at 00:32, then **Save** to skip the intro in your game. By default, **Loop** repeats the full track after that first pass. Turn on **Loop region** to repeat a specific section.

**Discard** restores the last saved edits immediately. Ctrl/Cmd + Z undoes the discard. Switching sounds prompts you to save, discard or cancel. **Save & Bake** commits changes before creating processed WAV files.

Choose Day, Dark, Burgundy or Lagoon from the top bar. [Compare the four themes](Documentation~/Guide.md#themes).

![Unity Sound Designer showing changes to pitch, pan and waveform position](Documentation~/media/studio.gif)

Use **Delete Sound** in Library or Designer to move one sound to the trash. Original clips and baked WAVs are kept.

The Designer supports direct numerical entry, Shift-drag for precision, double-click reset, original/processed comparison and reusable tone presets. **Advanced** reveals filters, extra room controls and concurrency limits. Preview is editor-only.

| Dry | Live | Baked |
|---|---|---|
| Play the source directly | Change EQ and reverb in real time | Save the result to a new WAV |
| Music and ready-to-use clips | Selected sounds that need adjustment | Frequent hits and fixed effects |
| No custom processing | Limited by the live slot count | More storage, no live filter slot |

### Shape a sound while it plays

Enable **Pitch movement** and press **B Edited** in Edit Mode. Set **From** to 0.8, **To** to 1.2 and **Seconds / move** to 1. Choose **Back And Forth** for a two-second round trip. Turn on **Loop** if your recording ends before the sweep completes.

![Sound Designer with Pitch movement enabled, From and To dials and timing controls](Documentation~/media/PitchMovement.png)

**Pitch ±** adds a random offset when a sound starts. **Pitch movement** changes the pitch throughout playback. [Explore sound design and loop regions](Documentation~/Guide.md#pitch-movement).

## Diagnose playback

Open **More → Monitor** and check the Sound Inspector for the last 128 playback decisions and steals. A footstep skipped because of cooldown needs a different fix from a sound dropped when the pool is full.

![SoundSmith Diagnostics with a library scan, platform import review and muted stress test](Documentation~/media/Diagnostics.png)

**More → Diagnostics** checks saved assets for missing references and identical recordings, and finds rendered WAVs that nothing uses. It estimates decoded memory and suggests Android or PC import settings. In Play Mode, run up to 2,000 muted requests in an isolated pool. The report measures how the pool handles requests. Use Unity Profiler to measure device audio costs. [Read the diagnostics guide](Documentation~/Guide.md#diagnose-audio).

## Performance profiles

| Profile | Total | Music reserve | UI reserve | Live FX within total |
|---|---:|---:|---:|---:|
| Mobile Low | 12 | 2 | 2 | 1 |
| Mobile Balanced | 24 | 2 | 2 | 4 |
| Mobile High | 32 | 2 | 3 | 6 |
| PC Balanced | 48 | 2 | 4 | 8 |
| PC High | 64 | 2 | 4 | 12 |

Pick platform defaults or use **Custom**. Unity's real-voice limit and your chosen headroom cap the pool. Reconfigure at startup or a loading screen. SoundSmith never changes project audio settings. [See the budget screen](Documentation~/media/Performance.png).

## Measurements

Unity 6000.3.10f1, Windows x64, 100 warmup pairs followed by 10,000 sequential dry Play/Stop pairs with an already loaded clip. Single observed runs unless noted, on different computers, so compare rows with care. Managed allocation is measured on the calling thread only.

| Environment | Processor | Pool | Elapsed | Managed bytes |
|---|---|---:|---:|---:|
| 0.4.0 Windows Mono player, median of 12 | Ryzen 5 5600H | 6 | 55.6 ms | 0 |
| 0.3.1 Play Mode test | Ryzen 5 5600H | 6 | 63.692 ms | 0 |
| 0.3.1 Windows Mono player | Ryzen 5 5600H | 6 | 52.048 ms | 0 |
| 0.3.0 Play Mode test | Ryzen 5 1600 | 6 | 90.024 ms | 0 |
| 0.2.0 Windows Mono player | Ryzen 5 1600 | 32 | 52.2754 ms | 0 |

The game sessions in `GameStressTests` go further. A player with a car engine walks between 48 looping torches while enemies spawn and die, guns fire, music changes, the pause menu opens, the player respawns and the audio device resets. Each 20-second session checks the whole pool every frame, on phone and desktop budgets. Play requests allocated 0 bytes in all of them.

### On an Android phone

Version 0.3.1 on a Xiaomi with a Snapdragon 860 and Android 12, IL2CPP ARM64. Share of one CPU core used by the audio thread, about four seconds per row, so the values are approximate.

| Voices | Live effects | Audio CPU |
|---:|---:|---:|
| 0 | 0 | 1.3% |
| 12 | 1 | 4.3% |
| 24 | 0 | 6.2% |
| 24 | 4 | 8.7% |
| 32 | 6 | 10.6% |
| 32 | 12 | 13.4% |

The game sessions held 60 frames per second. This is one fairly strong phone. Slower phones will need more.

The Play/Stop table measures request handling. It does not measure concurrent DSP or total audio memory. Reproduce the Editor test with `PlaybackTests.WarmingAndPlaybackBenchmark`. Profile real scenes before choosing budgets.

| Target | Verification |
|---|---|
| Unity Editor on Windows | Version 0.4.0: 50 Edit Mode tests and 49 Play Mode tests passed on Unity 6000.3.10f1. Version 0.4.1 changes three editor searches and was checked in one game project, without rerunning the tests |
| Windows x64 | Version 0.4.0: 47 tests passed in a built Mono player, including three game sessions and an audio device reset |
| Android | Version 0.3.1 passed all runtime tests on one phone, including Bluetooth and app switching. The additions in 0.4.0 compile for Android and still need a device run |
| iOS | Profile presets included. Device verification pending |
| WebGL | Untested. Live effects are unavailable there, so those sounds play dry. Bake them instead |
| macOS, Linux, Dedicated Server | Untested. Server builds skip pool initialization |

## Optional modules

Both start **off**. No account is needed to play, edit, build or ship.

- **Multiplayer** adds stable catalog IDs, seeded variations, late playback offsets and duplicate suppression. Bring your own network transport and clock.
- **Audio rights** adds a manual local inventory, evidence records and Markdown exports. AudD recognition needs separate activation, your token and confirmation per excerpt. Matches cannot determine permission or guarantee store approval.

## Limitations and next steps

SoundSmith is pre-1.0. Edit Mode transport uses an internal Unity API. Both preview modes support full-length imported MP3 and WAV recordings. The first listen may pause while a compressed source is decoded. A busy editor can interrupt playback. Mixer routing, randomized variations, voice limits and 3D positioning can change the final mix. Baking still requires readable mono/stereo audio. Test live playback on target hardware. Future validation priorities include more phones, iOS and cross-platform editor checks.

[Contribute](CONTRIBUTING.md) · [First Sound](Samples~/FirstSound/README.md) · [API handoff](AI_HANDOFF.md) · [MIT license](LICENSE.md)

Created by **Kinan Alesh**.
