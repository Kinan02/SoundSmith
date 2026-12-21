# Upgrade from Kinan AudioKit to SoundSmith

SoundSmith 0.2.0 is a breaking upgrade. Install one version at a time. Back up your project, including .meta files, Packages and ProjectSettings. Save existing changes in the old editor first.

## Replace the code

- **Package Manager** users should replace the old dependency in Packages/manifest.json with `"com.kinanalesh.soundsmith": "https://github.com/Kinan02/SoundSmith.git#v0.2.0"` or install the release tarball after removing the old package. Update testables if present.
- **Assets package** users should keep all user-created files. Move your Sounds, Cues, Resources, Baked and custom content out of the old installed code folder using Unity's Project window. Copy your backup outside Assets. Remove the old shipped code, editor, sample code and assembly definitions before importing SoundSmith. Duplicate scripts with the same asset IDs can break references.
- Let Unity compile once you have updated scripts and asmdefs. Keep the original .meta files for your sound assets, scenes, prefabs, clips and settings. The package keeps the shipped script IDs. Reinstall samples if you imported them separately.

## Update references

| Previous | Current |
| --- | --- |
| Kinan.AudioKit | Kinan.SoundSmith |
| AudioCue | Sound |
| AudioKitSettings | SoundSmithSettings |
| AudioEmitter.cue | AudioEmitter.sound |
| SoundCatalog.Entry.cue | SoundCatalog.Entry.sound |
| Audio.RefreshCue | Audio.RefreshSound |
| Kinan.AudioKit.Editor.AudioStudio | Kinan.SoundSmith.Editor.SoundSmithStudio |

For example, change `using Kinan.AudioKit;` to `using Kinan.SoundSmith;` and `public AudioCue pickup;` to `public Sound pickup;`. Keep `Audio.Play(pickup);`. Update named arguments from `cue:` to `sound:`. Change runtime and editor assembly references in asmdef files. No old API shim is installed.

## Recover existing project data

1. Move the old settings asset to `Assets/SoundSmith/Resources/SoundSmith.asset` in the Project window before changing settings in Studio. Keep one copy. New sounds use `Assets/SoundSmith/Sounds` and bakes use `Assets/SoundSmith/Baked`. Existing sound and WAV locations can stay in place.
2. If you have local rights records, close Unity and back up `ProjectSettings/KinanAudioKitReview.asset`. Rename it to `ProjectSettings/SoundSmithReview.asset` while Unity is closed. If both files exist, keep both backups and reconcile the records first. Online recognition requires a fresh opt-in. Tooltips, cursor, motion and advanced preferences are copied when no new preference exists.
3. Open an existing scene and prefab. Check assigned clips, emitters and catalog IDs. Verify your platform budget, mixer and multiplayer option. Avoid saving a scene with missing scripts.
4. Old Sounds start at zero. **PlayMusic now honors Loop**. Enable and save Loop for existing songs that should repeat. Each new playback starts at the saved timestamp. Later loops return to zero.
5. Check Edit Mode and Play Mode with the same variation. Build a test player before shipping. Update all clients together if changing catalog contents or saved start times.

To roll back, close Unity and restore the whole project backup, including the package manifest, lock file, scripts, project settings, assets and metadata. Reopen with the previous Unity editor and verify the same scene.
