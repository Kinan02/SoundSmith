![Kinan AudioKit · Audio tools for Unity](Documentation~/media/banner.svg)

<p align="center">
  <img alt="Unity 6000.3" src="https://img.shields.io/badge/Unity-6000.3-333c4b?style=flat-square">
  <img alt="Version 0.1.0 preview" src="https://img.shields.io/badge/preview-0.1.0-ffba54?style=flat-square">
  <img alt="MIT" src="https://img.shields.io/badge/license-MIT-60dac3?style=flat-square">
  <img alt="UPM and Assets packages" src="https://img.shields.io/badge/install-UPM%20%7C%20Assets-a897fb?style=flat-square">
</p>

<p align="center"><a href="#install">Install</a> · <a href="Documentation~/Guide.md">Illustrated guide</a> · <a href="AI_HANDOFF.md">API &amp; AI handoff</a> · <a href="#measurements">Benchmarks</a> · <a href="CHANGELOG.md">Changelog</a></p>

**Play a sound with one line of C# or a single inspector component.** Kinan AudioKit pairs a reusable voice pool with a dockable Unity editor. Dial in a room effect, turn it into a WAV for a busy scene, and see exactly how many sources the game will create.

![Design cues, bake effects to WAV and limit voices](Documentation~/media/features.svg)

## Install

Choose **one** installation method. Use Unity 6000.3 and enable Unity Audio.

| Source | In Unity |
|---|---|
| Release `.tgz` | Package Manager → + → Install package from tarball |
| GitHub | Package Manager → + → Install package from Git URL. Paste this repository's HTTPS clone URL with a published tag, e.g. append `#v0.1.0` after that tag exists. |
| Local checkout | Package Manager → + → Install package from disk → select `package.json` |
| Release `.unitypackage` | Double-click the file and import under Assets/KinanAudioKit |

Open **Window → Kinan AudioKit → Audio Studio**. Skip setup or choose a starting profile. The optional First Sound sample includes an original chime. Use Package Manager → Samples to import it in UPM installations.

## Your first sound

1. Drag an AudioClip into **Library → Drop audio here**.
2. Select **Live**, turn Room Mix up to 0.2 and press **Play**.
3. Attach **Audio Emitter** to a GameObject and assign your cue. Or call it from a script.

```csharp
using Kinan.AudioKit;
using UnityEngine;

public sealed class PickupSound : MonoBehaviour
{
    [SerializeField] AudioCue pickup;
    public void Collect() => Audio.PlayAt(pickup, transform.position);
}
```

If you use assembly definitions, add a reference to `Kinan.AudioKit`. For UI, use `Audio.Play(pickup)`. For music, try `Audio.PlayMusic(theme, fadeDuration: 2f)`.

## Audio Studio

![Actual Unity window frames showing playback adjustments on the included Glass Pulse cue](Documentation~/media/studio.gif)

The Designer supports direct numerical entry, Shift-drag for precision, double-click reset, original/processed comparison and reusable tone presets. **Advanced** reveals filters, extra room controls and concurrency limits. Preview is editor-only.

| Dry | Live | Baked |
|---|---|---|
| Play the source directly | Change EQ and reverb in real time | Save the result to a new WAV |
| Music and ready-to-use clips | Selected sounds that need adjustment | Frequent hits and fixed effects |
| No custom processing | Limited by the live slot count | More storage, no live filter slot |

## Performance profiles

| Profile | Total | Music reserve | UI reserve | Live FX within total |
|---|---:|---:|---:|---:|
| Mobile Low | 12 | 2 | 2 | 1 |
| Mobile Balanced | 24 | 2 | 2 | 4 |
| Mobile High | 32 | 2 | 3 | 6 |
| PC Balanced | 48 | 2 | 4 | 8 |
| PC High | 64 | 2 | 4 | 12 |

Pick platform defaults or use **Custom**. Unity's real-voice limit and your chosen headroom cap the pool. Reconfigure at startup or a loading screen. AudioKit never changes project audio settings. [See the budget screen](Documentation~/media/Performance.png).

## Measurements

Unity 6000.3.10f1, Windows x64, AMD Ryzen 5 1600, 100 warmup pairs followed by 10,000 sequential dry Play/Stop pairs with an already loaded clip. Single observed runs, with managed allocation measured on the calling thread only.

| Environment | Pool | Elapsed | Managed bytes |
|---|---:|---:|---:|
| Play Mode test | 6 | 74.263 ms | 0 |
| Windows Mono player | 32 | 49.9024 ms | 0 |

This measures request handling. It does not measure concurrent DSP, total audio memory or phone performance. Reproduce the Editor test with `PlaybackTests.WarmingAndPlaybackBenchmark`. Profile real scenes before choosing budgets.

| Target | Verification |
|---|---|
| Unity Editor on Windows | Edit Mode and Play Mode suites, window rendering, preview transport and WAV baking |
| Windows x64 | Mono player built and ran with audio output and a measured reverb tail |
| Android and iOS | Profile presets included. Device verification pending |
| macOS, Linux, Dedicated Server | Untested. Server builds skip pool initialization |

## Optional modules

Both start **off**. No account is needed to play, edit, build or ship.

- **Multiplayer** adds stable catalog IDs, seeded variations, late playback offsets and duplicate suppression. Bring your own network transport and clock.
- **Audio rights** adds a manual local inventory, evidence records and Markdown exports. AudD recognition needs separate activation, your token and confirmation per excerpt. Matches cannot determine permission or guarantee store approval.

## Limitations and next steps

The current release is a preview. Edit Mode transport uses an internal Unity API. The processed preview covers up to 20 seconds and editing needs readable mono/stereo PCM. Test live playback on target hardware. Future validation priorities include physical mobile profiling and cross-platform editor checks.

[Contribute](CONTRIBUTING.md) · [First Sound](Samples~/FirstSound/README.md) · [API handoff](AI_HANDOFF.md) · [MIT license](LICENSE.md)

Created by **Kinan Alesh**.
