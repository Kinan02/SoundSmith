# SoundSmith 0.4.1 · integration handoff

For Unity 6000.3+, namespace and runtime assembly `Kinan.SoundSmith`. This is a standalone package. No networking, middleware, API credentials, review steps or custom scripting symbols are required to play sounds.

## Integrate in five steps

1. Install one copy with Package Manager from the repository root package.json, a tagged Git URL or a .tgz. The traditional .unitypackage installs under Assets/SoundSmith. Do not mix formats. If gameplay uses an asmdef, reference Kinan.SoundSmith.
2. Ensure Unity Audio is enabled and there is one active AudioListener in the client scene. Do not change global settings silently.
3. Window → SoundSmith → SoundSmith Studio → Library → drop an AudioClip. Or create a ScriptableObject of type Sound with a nonempty clips array via the editor AssetDatabase. Store it in the game's Assets, never in the installed package.
4. Serialize a Sound reference on a behaviour, assign the asset, then call the main-thread API below. AudioEmitter also supports Play and Stop from UnityEvents, collisions and triggers.
5. The first call creates the persistent pool. For predictable startup call SoundSmithAudio.Initialize once in your bootstrap. A second Initialize stops all sounds. Project settings are optional at Assets/SoundSmith/Resources/SoundSmith.asset. Edit in Studio or supply SoundSmithSettings directly.

```csharp
using UnityEngine;
using Kinan.SoundSmith;

public sealed class ExampleSound : MonoBehaviour
{
    [SerializeField] Sound pickup, engine, theme;
    VoiceHandle motor;

    public void Collect() => SoundSmithAudio.Play(pickup);
    public void Hit(Vector3 at) => SoundSmithAudio.PlayAt(pickup, at);
    public void BeginDrive() => motor = SoundSmithAudio.PlayFollowing(engine, transform);
    public void StartMusic() => SoundSmithAudio.PlayMusic(theme, fadeDuration: 1.5f);
    public void Volume(float value) => SoundSmithAudio.SetVolume(AudioBus.Music, value);
    void OnDisable() => motor.FadeOut(.2f);
}
```

## Changes in 0.4.1

- Studio finds Sounds in projects that define their own global `Sound` type. When you search from editor code, use the full name as well: `AssetDatabase.FindAssets("t:Kinan.SoundSmith.Sound")`. No runtime changes.

## Changes in 0.4.0

- `Sound.playAs` (PlayAs.ThreeD or TwoD) decides whether PlayAt, PlayFollowing and emitters are positional. `AudioEmitter.playAs` (SameAsSound, ThreeD, TwoD) overrides it. SoundSmithAudio.Play stays 2D. `AudioEmitter.Is3D` gives the result. The 0.3 fields `spatial` and `playOnEnable` still work, are hidden in the Inspector and win when false.
- `AudioEmitter.playWhen` is Enabled, Collision, Trigger or Called. `onlyTag` filters the other object, `stopOnExit` stops on exit. Read `StartsWhen` for the effective value. 3D and 2D physics are both supported and compile only when their modules are enabled. The emitter must sit on the object that receives the physics message.
- `AudioEmitter.voice = EmitterVoice.Own` plays through an AudioSource on the object (`source`, created when empty). From code use `SoundSmithAudio.PlayOwn(sound, audioSource, spatial)`. Own voices are outside Active, Capacity and LiveEffects, count in `OwnVoices`, never wait, are never stolen and ignore maxInstances. Limit 64. One sound per source. Bus volume, PauseBus, StopBus, fades, cuts and Live effects apply. SoundSmith writes to the source while it plays.
- `AudioEmitter.SetPitch`, `SetVolume`, `Pause` and `Handle` control the latest sound, for example engine revs.
- `Sound.endSeconds` ends playback, `startSeconds` begins it, both in source seconds. Zero means the end of the clip. One-shots need no rendering. With `loop` the range repeats and must be saved in Studio, like a loop region. `loopRegion` takes precedence over endSeconds. Existing Sounds keep endSeconds at 0 and play as before.
- `Sound.notes` is free text for the team.
- Emitters that play a loop start it again after `SoundSmithAudio.Initialize`. Loops started from code do not.

## Changes in 0.3.1

- The facade is `SoundSmithAudio`. `Audio` still forwards every 0.3.0 call and raises CS0618. New members exist only on SoundSmithAudio. If the host project defines its own global `Sound` class, use `using SmithSound = Kinan.SoundSmith.Sound;`.
- Loops keep a valid VoiceHandle while they have no voice. A loop waits when it is out of range, when the pool is full or when it was stolen. It resumes on its own at the position it would have reached. Check `handle.IsWaiting` or `SoundSmithAudio.Waiting`. One-shots are still culled, dropped or stolen for good. Up to 256 loops can wait.
- Emitters that share one looping Sound may exceed maxInstances. That many play at once, nearest first. The limit still rejects repeated requests from the same Transform and from Play or PlayAt.
- Linear-rolloff loops with full 3D blend release their voice past farDistance. At equal priority one-shots are stolen before loops, unless loops hold more than half of the gameplay voices. Then the farthest loop yields.
- `PlayMusic(sound, fade, restart: false)` returns the existing handle if that track is already playing. `StopMusic(fade)`, `StopBus(bus, fade)`, `PauseBus(bus, pause)`, `IsBusPaused(bus)` and `IsPlaying(sound)` need no handle. AudioBus.Master means every bus. New one-shots on a paused bus are skipped. New loops and music begin when it resumes. A handle paused by the game stays paused.
- FadeOut on a scheduled, paused or waiting voice ends it immediately. A following voice that is fading finishes at the target's last position if the target is destroyed.
- Only an enabled AudioListener is used for distance. `SetListener(transform)` survives scene loads. `SetListener(null)` returns to the AudioListener.
- Voices continue after an audio device or sample rate change. Clips generated with AudioClip.Create lose their data in Unity. Recreate them in AudioSettings.OnAudioConfigurationChanged and play them again.
- Event seeds are scrambled, so counting up from 1 is fine. Clients on 0.3.0 and 0.3.1 pick different variations. Update all clients together.
- Setup mistakes log one Console warning per object in the editor and development builds. Turn off with SoundSmithSettings.warnings.
- Play calls while the application quits are ignored.

## Unity toolbar in 0.3.0

- Editor only. Click the SoundSmith dropdown next to Play, or right-click for Studio. Studio → Settings → Unity toolbar controls display, label, theme matching, shine, warnings and recent items. Designer drafts keep their existing save/discard/cancel behavior.
- MP3 and WAV drops create one Sound per supported file in `Assets/SoundSmith/Sounds`. External files are copied into `Assets/SoundSmith/Imports`. Preserve these folders during upgrades. Existing project AudioClips are reused.
- Edit Mode previews one take from the saved asset. Play Mode reads the existing pool counters without initializing a pool. The indicator tracks dropped requests. No gameplay API or player assembly changes.
- Unity 6000.3 uses the `SoundSmith/Quick Panel` toolbar overlay. If a custom editor layout hides it, enable Show toolbar button in Studio. The Window menu and Project context menu remain available.

## Sound design in 0.3.0

- For a continuous sweep set `sound.pitchMovement = true`, `sound.pitchPath = PitchPath.BackAndForth`, `sound.pitchFrom = 0.8f`, `sound.pitchTo = 1.2f`, `sound.secondsPerMove = 1f`. Other paths are OneWay (hold at end) and RandomGlide (seeded segments, 256-move cycle). These are absolute playback rates. Pitch ± adds one offset per play. VoiceHandle.SetPitch disables movement for that voice. Runtime uses DSP elapsed time sampled each frame. Late network starts integrate the speed curve.
- Sound.weights parallels clips. Missing weights default to 1, zero skips a clip. Sound.avoidRepeats uses a bounded local history. Network events ignore it for deterministic client selection. Match seeds, weights, recordings and pitch settings. Studio writes downward RMS gains to trim.
- Sound.layers uses SoundLayer objects with clip, delay, pitch, volume and pan. Sound.loop && Sound.loopRegion selects [loopStart, loopEnd) in source seconds. Only the region plays. The first-pass start is relative to that range when inside it, otherwise playback starts at its left edge. Save these edits in Studio so it can generate the prepared WAVs. Renders of 10 seconds or more copy the source recording's import settings, shorter ones use PCM. Do not construct unrendered layered or region Sounds at runtime. Include Assets/SoundSmith/Mixes and Baked with the project. Tone baking leaves pitch movement and variations dynamic.
- Sound.fadeIn uses playback seconds. Sound.fadeOut uses remaining source seconds for non-looping clips. Set fadeInCurve and fadeOutCurve in normalized coordinates. Use descending values for fade out.
- More → Monitor records 128 recent editor decisions. More → Diagnostics offers a manual asset audit, cleanup of unused renders and an isolated Play Mode burst. Never use these as device DSP or memory benchmarks. No runtime assembly dependency on Editor.

## SoundSmith 0.2 changes

Use [the migration guide](Documentation~/Migration.md) when upgrading. AudioEmitter.sound and SoundCatalog.Entry.sound reference the Sound asset. Unity keeps old serialized field names during migration. Assign the actual asset to game components. Studio edits an isolated draft. Save the draft before building or testing game triggers.

Sound.startSeconds is a nonnegative position in source seconds, default 0. Choose a value shorter than every variation. The first pass starts there, further loops repeat the whole audio file unless a region is enabled. Late events add elapsed time scaled by pitch. A late one-shot past the end is ignored. Both PlayMusic and Play honor the same Loop setting.

Sound Library and Sound Designer share a preview and private draft. A waveform click seeks temporarily. Set Start and Set End copy the preview time into the draft. Save commits, Discard resets, Undo restores. Edits to tone select Live. Save & Bake writes the sound before generating WAVs. The editor streams small blocks for preview and may decode a temporary source on disk. A/B locks the variation. Validate 3D, randomness and bus effects in the game.

## Contracts

- SoundSmithAudio.Play(sound) is 2D. PlayAt and PlayFollowing honor spatialBlend, nearDistance and farDistance. The latter ends when its target is destroyed. Stop persistent loops explicitly when disabling pooled objects. Use SoundSmithAudio.SetListener(transform) to measure distance from something other than the enabled AudioListener.
- SoundSmithAudio.PlayDelayed(sound, seconds) and SoundSmithAudio.PlayScheduled(sound, absoluteDspTime) reserve a voice immediately. PlayMusic honors sound.loop, replaces other music and leaves the same track running. Reserve at least two music sources for crossfades.
- A rejected or expired VoiceHandle has IsValid false. Stop(), Pause(true/false), FadeOut(seconds), SetPitch(absolute) and SetVolume(multiplier) ignore stale handles. Do not serialize handles or send them over the network.
- AudioBus values are Master, Gameplay, UI, Music and Ambience. Gains are 0–1. Save player preferences in the host game. Configure optional AudioMixerGroup outputs on SoundSmithSettings.
- SoundSmithAudio.Initialize(settings, new VoiceBudget(24,2,2,4)) sets total, music reserve, UI reserve and live capacity. Live slots are inside total. SoundSmithAudio.Capacity reports the effective clamped pool. No expansion during play. SoundSmithAudio.StopAll preserves the pool. SoundSmithAudio.Shutdown retires it. No voices in UNITY_SERVER.
- Processing.Dry is cheapest. Live uses filters with limited slots. Baked uses the corresponding processed clip, falling back to the original if missing. Bake every variant after editing tone/source/loop. A Original and B Edited are separate audition buttons. File-based streaming and compressed imports are temporarily decoded for Edited preview. Rendering requires mono or stereo. Streaming files are decoded temporarily. Delete Sound trashes only a standalone sound after confirmation. Runtime supports ordinary streaming for Dry music. No runtime editor dependency.
- Voice priority 0 is most important. Check SoundSmithAudio.Active, Waiting, Peak, Stolen, Dropped, Culled, Throttled and LiveEffects. Test realistic overlapping gameplay at the lowest supported quality. Avoid generating sounds in the playback hot path.
- Project settings are shared. Cursor, tooltips, animation and Advanced are personal EditorPrefs. Avoid modifications to user preference stores in tests.

## Optional network events

Enable Multiplayer in Studio before initializing. Create a SoundCatalog and assign the same positive ID to each matching sound on all clients. Use identical variation order and timing. Transmit SoundEvent fields via your own transport. Use a unique nonzero long eventId across the session, a shared uint seed, soundId, spatial flag, position and startTime in synchronized seconds. SoundSmithAudio.PlayEvent(catalog, message, networkNow) schedules future events, offsets late events, wraps loops and ignores the last 512 duplicate IDs. Reuse an ID for prediction and confirmation. Stopping persistent loops, clock synchronization, recipients and validation belong to the game. Catalog is local. No universal cross-client DSP clock.

## Optional rights review

Off by default. Never enable automatically, scan, submit audio or require review to build. Manual local records live in ProjectSettings/SoundSmithReview.asset. Use references rather than confidential license text. AudD requires a separate local toggle, AUDD_API_TOKEN from the editor environment and approval per excerpt. Matches do not establish rights.

## Check before delivery

Use actual imported clip references, one listener and the correct bus. Verify pool saturation, loop cleanup and UI volume. For package tests enable com.kinanalesh.soundsmith under testables in a test project's manifest with Unity Test Framework. Run Edit Mode and Play Mode suites in isolation. See Documentation~/Guide.md for controls, limitations and troubleshooting.
