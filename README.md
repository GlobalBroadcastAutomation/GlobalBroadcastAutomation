# GlobalBroadcastAutomation

**v1.0.1-beta** · Windows x64 · Portable · No activation required

GlobalBroadcastAutomation turns a folder of videos into a continuous channel. Operators can manage the running order, schedule ad breaks and place graphics from one Windows control panel while a second window carries the output.

Small cable operators often need to keep a channel running on an existing PC while keeping recurring costs low. Our goal is a free, maintainable playout tool that can be evaluated off air and improved by the people who run it.

![Control window playing the second of two generated clips with overlay and ad controls](docs/control-window.png)

*Captured from the beta using synthetic media. The display selectors appear blank in this window capture.*

## Why this project matters

This project began with a practical problem: recurring commercial broadcast software costs can be difficult for small cable TV operators to afford, particularly in developing countries.

Our mission is to make broadcast automation free, accessible and maintainable while helping operators make better use of existing hardware.

Developed independently before its public release, GlobalBroadcastAutomation is now open source under the MIT License.

Additional development resources, including AI-assisted coding and security review, would help accelerate improvements in playback reliability, advertisement scheduling, older hardware compatibility, automated testing and installation.

The project is currently an early beta, and we welcome community contributions and feedback from broadcast operators.

## Before you start

Use this unsigned beta for off-air evaluation. Keep a fallback player ready. The package contains the Windows application, its runtime configuration and a start guide. Install VLC separately.

| Requirement | Evaluation setup |
| --- | --- |
| Operating system | 64-bit Windows, tested on build 26300 |
| Playback | 64-bit VLC 3 in its standard location, tested with 3.0.24 |
| Runtime | .NET Framework 4.8 or newer recommended |
| Storage | A writable application folder and trusted local media |

No minimum CPU, RAM or GPU has been established. Windows 7 and older PCs are development targets.

## Try it off air

1. Install [64-bit VLC 3](https://www.videolan.org/vlc/) with its plugins.
2. Extract `GlobalBroadcastAutomation-v1.0.1-beta-win-x64.zip` to a fresh writable folder. Run **GlobalBroadcastAutomation.exe** as a standard user. No account, key, installer or firewall change is required.
3. Select the output display and canvas size. Start with the speakers turned down and the broadcast feed disconnected.
4. Use the folder button in **Media Playout** to choose a trusted local folder of short MP4 clips. Check the transition to the next clip. Use pause, previous, next, volume and shuffle as needed.
5. Check each overlay before going on air. Generated sample graphics may appear on first run. Disable unused rows. Test the ad folder and break interval on a rehearsal playlist.
6. Close the **layout editor** to exit. Closing the output alone can leave the editor running.

## What works and what needs testing

| Area | Evidence in this beta |
| --- | --- |
| Folder playout | Two synthetic MP4 clips advanced and looped in a local smoke test. Folder watching, natural sorting and shuffle are implemented. |
| Commercials | Interval scheduling, manual breaks, return to programme and CSV proof-of-play are implemented. Timing and recovery need rehearsal. |
| Graphics | Logo, ticker and graphics slots use a limited SWF renderer. Now Playing and Up Next controls are included. Complex Flash content may fail. |
| Output | A separate output window opened. Physical HDMI, multiple displays and audio sync need testing. |
| Monitoring and recovery | The panel shows CPU and process memory. Saved position, ad checkpoints and a watchdog are implemented. Crash recovery and long runs are unverified. |
| Remote access | This build omits the web listener, tunnel and Android package. Use local controls. |

The smoke test covered one PC. Rehearse your actual codecs, bitrates and display setup before relying on the beta.

## Build from source

From the repository root in Windows PowerShell, run

```powershell
.\build.ps1
```

The script uses the installed x64 .NET Framework C# compiler and the project source list. Outputs go to `bin/Release`. The project targets .NET Framework 4.7.2 and uses WinForms, System.Drawing and native LibVLC. Install VLC separately for playback. No NuGet restore is needed.

For an isolated smoke test, run `.\bin\Release\GlobalBroadcastAutomation.exe --autotest`. This uses a separate SmokeData folder, tests a malformed overlay, captures the control window and exits. [Validation notes](docs/VALIDATION.md) describe the playlist fixture.

## Local data and removal

Settings and recovery files live under `%LOCALAPPDATA%\GlobalBroadcastAutomationBeta`. The application creates logs, ad records and test assets beside the executable or in local application data. These can reveal filenames and paths. Keep them private. Turn off Auto-Launch before removing the extracted folder. Back up settings if you want to retain them.

## Contribute

Start with [the roadmap](ROADMAP.md), [contributing guide](CONTRIBUTING.md), [security guidance](SECURITY.md) and [release notes](CHANGELOG.md). A short test report with synthetic clips is useful even without code changes.

## License and history

The original project code and assets are available under the [MIT License](LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.md). Earlier snapshots were sanitized for privacy and may be incomplete. Build the beta tip only. Historical references to installers and mobile packages describe earlier development.
