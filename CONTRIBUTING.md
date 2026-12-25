# Contributing

Until licensing is settled, please limit contributions to feedback and test reports.

Reproduce the issue with generated media in a fresh folder. Record the Windows build, VLC version, video resolution, codec, expected transition and observed result. Describe the output window separately from the editor. Review [security guidance](SECURITY.md) before sharing anything.

For code changes after licensing, branch from main, keep the change focused and run build.ps1. Rehearse two clips, pause and resume, advance to the next clip and close the editor. Explain any effect on startup, settings, playback or older hardware. Include test results and gaps in the pull request. Never commit generated output, configuration, real footage or raw diagnostics.
