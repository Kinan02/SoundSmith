# Kinan AudioKit 0.1.0 · integration handoff

For Unity 6000.3+, namespace and runtime assembly `Kinan.AudioKit`. This is a standalone package. No networking, middleware, API credentials, review steps or custom scripting symbols are required to play sounds.

## Integrate in five steps

1. Install one copy with Package Manager from the repository root package.json, a tagged Git URL or a .tgz. The traditional .unitypackage installs under Assets/KinanAudioKit. Do not mix formats. If gameplay uses an asmdef, reference Kinan.AudioKit.
2. Ensure Unity Audio is enabled and there is one active AudioListener in the client scene. Do not change global settings silently.
3. Window → Kinan AudioKit → Audio Studio → Library → drop an AudioClip. Or create a ScriptableObject of type AudioCue with a nonempty clips array via the editor AssetDatabase. Store it in the game's Assets, never in the installed package.
4. Serialize an AudioCue reference on a behaviour, assign the asset, then call the main-thread API below. AudioEmitter also supports Play and Stop from UnityEvents.
5. The first call creates the persistent pool. For predictable startup call Audio.Initialize once in your bootstrap. A second Initialize stops all sounds. Project settings are optional at Assets/KinanAudioKit/Resources/KinanAudioKit.asset. Edit in Studio or supply AudioKitSettings directly.

```csharp
using UnityEngine;
using Kinan.AudioKit;

public sealed class ExampleSound : MonoBehaviour
{
    [SerializeField] AudioCue pickup, engine, theme;
    VoiceHandle motor;

    public void Collect() => Audio.Play(pickup);
    public void Hit(Vector3 at) => Audio.PlayAt(pickup, at);
    public void BeginDrive() => motor = Audio.PlayFollowing(engine, transform);
    public void StartMusic() => Audio.PlayMusic(theme, fadeDuration: 1.5f);
    public void Volume(float value) => Audio.SetVolume(AudioBus.Music, value);
    void OnDisable() => motor.FadeOut(.2f);
}
```

## Contracts

- Audio.Play(cue) is 2D. PlayAt and PlayFollowing honor spatialBlend, nearDistance and farDistance. The latter ends when its target is destroyed. Stop persistent loops explicitly when disabling pooled objects. Set Audio.SetListener(cameraTransform) to override distance culling after scene load.
- Audio.PlayDelayed(cue, seconds) and Audio.PlayScheduled(cue, absoluteDspTime) reserve a voice immediately. PlayMusic loops and replaces existing music. Reserve at least two music sources for crossfades.
- A rejected or expired VoiceHandle has IsValid false. Stop(), Pause(true/false), FadeOut(seconds), SetPitch(absolute) and SetVolume(multiplier) ignore stale handles. Do not serialize handles or send them over the network.
- AudioBus values are Master, Gameplay, UI, Music and Ambience. Gains are 0–1. Save player preferences in the host game. Configure optional AudioMixerGroup outputs on AudioKitSettings.
- Audio.Initialize(settings, new VoiceBudget(24,2,2,4)) sets total, music reserve, UI reserve and live capacity. Live slots are inside total. Audio.Capacity reports the effective clamped pool. No expansion during play. Audio.StopAll preserves the pool. Audio.Shutdown retires it. No voices in UNITY_SERVER.
- Processing.Dry is cheapest. Live uses filters with limited slots. Baked uses the corresponding processed clip, falling back to the original if missing. Bake every variant after editing tone/source/loop. Use mono or stereo Decompress On Load sources for editing. Runtime supports ordinary streaming for Dry music. No runtime editor dependency.
- Voice priority 0 is most important. Check Audio.Active, Peak, Stolen, Dropped, Culled, Throttled and LiveEffects. Test realistic overlapping gameplay at the lowest supported quality. Avoid generating cues in the playback hot path.
- Project settings are shared. Cursor, tooltips, animation and Advanced are personal EditorPrefs. Avoid modifications to user preference stores in tests.

## Optional network events

Enable Multiplayer in Studio before initializing. Create a SoundCatalog and assign the same positive ID to each matching cue on all clients. Use identical variation order and timing. Transmit SoundEvent fields via your own transport. Use a unique nonzero long eventId across the session, a shared uint seed, soundId, spatial flag, position and startTime in synchronized seconds. Audio.PlayEvent(catalog, message, networkNow) schedules future events, offsets late events, wraps loops and ignores the last 512 duplicate IDs. Reuse an ID for prediction and confirmation. Stopping persistent loops, clock synchronization, recipients and validation belong to the game. Catalog is local. No universal cross-client DSP clock.

## Optional rights review

Off by default. Never enable automatically, scan, submit audio or require review to build. Manual local records live in ProjectSettings/KinanAudioKitReview.asset. Use references rather than confidential license text. AudD requires a separate local toggle, AUDD_API_TOKEN from the editor environment and approval per excerpt. Matches do not establish rights.

## Check before delivery

Use actual imported clip references, one listener and the correct bus. Verify pool saturation, loop cleanup and UI volume. For package tests enable com.kinanalesh.audiokit under testables in a test project's manifest with Unity Test Framework. Run Edit Mode and Play Mode suites in isolation. See Documentation~/Guide.md for controls, limitations and troubleshooting.
