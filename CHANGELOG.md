# Changelog

## 0.4.1 · 2026-12-24 · Projects with their own Sound type

### Fixes

- Library, Where it plays and Diagnostics find every Sound in projects that have a class or enum named Sound. They were empty before.

## 0.4.0 · 2026-12-23 · Sounds on objects

### Sounds on objects

- Choose 3D or 2D in the Sound and override it on any emitter.
- Give an emitter its own AudioSource. It is never cut off and accepts Unity's audio filters.
- Start emitters on collision or trigger, optionally for one tag, and stop them on exit.
- Drag a Sound onto an object in the Hierarchy or Scene view, or press Attach in Studio.
- See who plays each Sound and when, read from scenes, prefabs, scripts and button events. Add notes for the rest.
- Set pitch and volume on an emitter from a script.

### Cut

- Play only the part between a start and an end. Drag the handles on the waveform, use Set Start and Set End or type the times. The recording stays unchanged.

### Fixes

- Emitters start their loops again when the game calls Initialize after they began.
- Stop an unused Live voice from running silently when no AudioListener exists at startup.

### Project

- Add the first measurements from an Android phone, taken with 0.3.1.

## 0.3.1 · 2026-12-22 · Dependable loops

### Playback

- Loops that start out of range now wait and begin when the listener arrives. Before, they stayed silent for good.
- Loops that lose their voice keep a valid handle and resume at the right position. One-shots are replaced first, and the farthest loop yields before nearer ones.
- Emitters that share a looping Sound take turns within Max instances, nearest first.
- Ignore disabled AudioListeners when measuring distance. Follow camera switches. SetListener now survives scene loads.
- Continue music, loops and one-shots after the audio device or sample rate changes.
- Seed randomness differently on every launch. Scramble multiplayer seeds so that counting up from 1 no longer picks the same variation. Update all clients together.
- FadeOut cancels a sound that has not started. An emitter's fade finishes after its object is destroyed. Paused schedules keep their remaining delay.
- Ignore play calls while the application quits, which avoids objects left in the scene.
- Play Live sounds dry on WebGL, where Unity cannot run them.

### Scripting

- Rename Audio to SoundSmithAudio to avoid clashes with namespaces such as MyGame.Audio. The old name forwards every call and shows a warning.
- Add StopMusic, IsPlaying, StopBus, PauseBus, IsBusPaused, Waiting, VoiceHandle.IsWaiting and AudioEmitter.IsPlaying.
- PlayMusic continues a track that is already playing. Pass restart: true to start over.
- Explain setup mistakes in the Console, once per object, in the editor and development builds.

### Editor

- Add play and edit buttons to every Sound field, a Sound inspector and range circles for emitters. Double-click a Sound to open Studio.
- Choose mobile and desktop profiles separately in Welcome. Before, Get started applied the mobile profile to desktop as well.
- Load long loop regions, mixes and bakes like their source recording instead of as uncompressed audio.
- Find rendered WAVs that nothing uses in Diagnostics and move them to the trash.
- Show waiting loops in Monitor and the Quick Panel.

### Project

- Add game sessions that run in the editor and in a built player, and a regression test for each fix.
- Add a Unity test workflow for GitHub Actions and a script that creates a test project.

## 0.3.0 · Unity toolbar, sound design and diagnostics

### Unity toolbar and Quick Panel

- Add a themed SoundSmith button beside Play, a configurable shine and a direct right-click shortcut to Studio.
- Preview recent Sounds in Edit Mode and inspect pool usage and dropped requests in Play Mode.
- Drop MP3 and WAV recordings from the Project window or desktop to create Sound assets. Existing clips are reused and external files are copied with unique names.
- Add personal toolbar preferences. The new code lives in the Editor assembly.

### Sound design and diagnostics

- Add opt-in pitch movement, three paths, live preview and seeded network timing.
- Add weighted takes, repeat avoidance, RMS balancing, five-play auditions and five built-in tone presets.
- Render layers and custom loop regions as single-voice WAVs. Add editable fade curves.
- Add editor playback history, performance hints, isolated stress testing and library diagnostics.
- Preserve the original pitch and loop behavior for existing assets.

## 0.2.0 · SoundSmith

- Breaking upgrade from Kinan AudioKit. Follow [Migration](Documentation~/Migration.md) for the new package, namespace, types and settings location.
- Redesign Studio with four themes, a searchable waveform library and a persistent Save and Discard footer.
- Preview complete MP3 and WAV files, edit parameters during playback and use Set Start for the first pass. PlayMusic now follows the saved Loop checkbox.
- Add confirmation when switching edited sounds and when baking a pending draft. Keep Discard undoable.

- Delete a specific standalone sound in Library or Designer, with confirmation. Source files and baked audio stay in place.
- Play Original and Edited with two always-visible buttons.
- Audition compressed, streaming and multichannel imports in Edit Mode without changing their game import settings.

## 0.1.0 · 2026-12-20

Initial preview for Unity 6000.3. Includes the source pool, sounds, emitter, performance profiles, DSP and WAV baking, SoundSmith Studio, optional sound events, optional license inventory and AudD integration. Includes First Sound, tests and integration guides.

The public API may change before 1.0. See the README for verified platforms and limitations.
