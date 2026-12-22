# Changelog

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
