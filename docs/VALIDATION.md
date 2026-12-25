# Beta validation

The candidate was compiled on Windows x64 and extracted from the ZIP into a fresh folder. VLC 3.0.24 was installed separately. Ordinary startup opened the output and editor without activation. A TCP listener check during startup found none for the application. Both the editor and watchdog exited after the editor was closed.

## Reproduce the media test

In a disposable extracted folder, place two short synthetic MP4 clips in Signals. Create SmokeData/playout_config.json with the following contents.

```json
{
  "MediaFolderPath": "Signals",
  "MediaEnabled": true,
  "MediaAutoPlay": true,
  "FullscreenHdmi": false
}
```

Run the executable with --autotest from that folder. For the screenshot test, the logo, ticker and graphics folders were set to TestAssets. The test intentionally tries a malformed overlay. An error for that file is expected. Check the local log for a positive playback position, transition to the second clip, return to the first and completion. The tested fixture used two three-second silent 640 × 360 MPEG-4 clips at 25 fps. The process exited successfully.

This checks player state and playlist transitions. No external display capture or audio measurement was made. Scheduled ad accuracy, recovery after a crash, historical snapshots, low-spec performance, weak or missing dependencies, Windows 7 and endurance remain unverified. Keep all test output private.
