# Contributing

Open an issue with Unity version, platform, active profile, reproduction steps and expected behavior. Strip keys, private files and recordings you cannot redistribute.

Install this folder in an empty Unity 6000.3 project as a local UPM dependency. Use Unity Test Framework and add com.kinanalesh.soundsmith to the project's testables list. Run the package Edit Mode and Play Mode suites in isolation. Play Mode tests take ownership of the audio pool.

Keep runtime dependencies minimal. Avoid allocations when processing sounds. Audio-thread code cannot call the Unity API. Changes to optional modules must leave disabled projects quiet and functional. Update AI_HANDOFF.md, Guide.md and CHANGELOG.md with public behavior changes. Include before/after screenshots for UI changes.

## Release

Run `python Tools~/release.py /absolute/path/to/new-output-directory` with Python 3.10+ and Unity CLI on PATH. Use a fresh directory outside the package. The script stages an isolated Unity project, exports the Assets version and creates a UPM tarball. For an explicit editor, set SOUNDSMITH_EDITOR to the path to Unity.exe.

Install both artifacts in empty projects, check the First Sound guide, run the tests and confirm matching metadata. Use an annotated tag matching package.json and attach the two artifacts to its GitHub release. Update verification notes when new platforms have been tested.
