# WashingVR roadmap

## First playable builds

- Run Pulse on Quest and Windows OpenXR. Check reach, timing, tracking, frame rate, lighting comfort and the steady-light setting in the cabinet.
- Verify signed APK installation and updates, the Windows download and the packaged license files. Capture gameplay from the tested builds.

## AstroDX song library

The goal is to bring an existing local library into WashingVR without converting each chart by hand.

- Drag an AstroDX songs folder onto the importer. Find level folders within collections, including a single level dropped on its own.
- Accept `.adx` files and `.zip` archives with the same [AstroDX level structure](https://wiki.astrodx.com/en/install/ios). Handle both single songs and collections. Provide a file or folder picker where drag and drop is unavailable.
- Pair each `maidata.txt` with its audio, including MP3 and Ogg tracks. Preserve titles, difficulties, tempo changes and song offsets. Let players choose a song and difficulty before starting.
- Preview duplicates and incompatible difficulties. Explain missing audio, malformed charts and unsupported notes per song. Skip failed items without losing valid imports or silently turning slides, holds or touches into taps.
- Keep the original files intact and the library local. Limit archive expansion, reject paths outside the import directory and test with original or licensed fixtures.

Today the player reads [one chart and WAV pair](Docs/Playing.md#local-music). Folder and archive import are planned.
