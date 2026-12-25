# Third-party components

The portable build contains the application, its runtime configuration and a start guide. It does not bundle VLC, plugins, .NET, Flash, Android software, media or fonts.

- Windows and .NET Framework supply WinForms, graphics and runtime services. Obtain them from Microsoft under their applicable terms.
- The application calls LibVLC from a separately installed [VideoLAN VLC](https://www.videolan.org/vlc/) distribution. Refer to the installed distribution for component notices. Review the exact libraries, plugin licenses, notices and corresponding source obligations before any bundling.
- The beta draws its icons at runtime and generates sample overlays locally. No Flash runtime is distributed.
- FFmpeg was used separately to create synthetic validation clips. Neither the tool nor the clips ship in the package.

The [MIT License](LICENSE) applies to original project material. External components retain their own terms. The [VLC source repository](https://github.com/videolan/vlc) contains both GPL and LGPL licensing information. This package does not redistribute those components.
