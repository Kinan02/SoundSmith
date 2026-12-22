# Contributing

Open an issue with Unity version, platform, active profile, reproduction steps and expected behavior. Strip keys, private files and recordings you cannot redistribute.

Run `python Tools~/testproject.py /path/to/new-project` to create an empty Unity project that installs this folder and lists its tests. Open it and run the Edit Mode and Play Mode suites from Window → General → Test Runner. Play Mode tests take ownership of the audio pool. They write quiet recordings to Assets/SoundSmithTestAudio and remove them afterwards.

`GameStressTests` plays three 20-second game sessions. Run them after any change to VoicePool, in the editor and in a built player. Add a test to `ReliabilityTests` for every playback bug.

The Unity tests workflow on GitHub needs the repository secrets UNITY_LICENSE, UNITY_EMAIL and UNITY_PASSWORD. See the [GameCI activation guide](https://game.ci/docs/github/activation). Without them it is skipped.

Keep runtime dependencies minimal. Avoid allocations when processing sounds. Audio-thread code cannot call the Unity API. Changes to optional modules must leave disabled projects quiet and functional. Update AI_HANDOFF.md, Guide.md and CHANGELOG.md with public behavior changes. Include before/after screenshots for UI changes.

## Release

Run `python Tools~/release.py /absolute/path/to/new-output-directory` with Python 3.10+ and Unity CLI on PATH. Use a fresh directory outside the package. The script stages an isolated Unity project, exports the Assets version and creates a UPM tarball. For an explicit editor, set SOUNDSMITH_EDITOR to the path to Unity.exe.

Install both artifacts in empty projects, check the First Sound guide, run the tests and confirm matching metadata. Use an annotated tag matching package.json and attach the two artifacts to its GitHub release. Update verification notes when new platforms have been tested.
