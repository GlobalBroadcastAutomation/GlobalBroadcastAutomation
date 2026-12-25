# Release notes

## v1.0.1-beta · Local candidate

- Removed mandatory activation and hardware licensing.
- Omitted network control, tunneling, the legacy installer and mobile package.
- Separated beta settings and startup registration. Added a script for building the x64 executable and replaced embedded icons with drawn controls.
- Kept folder playout, ad controls, overlays, separate output, monitoring and recovery code.

Extract into a new folder and configure from scratch. Do not import older configuration. This unsigned build requires separately installed VLC. Review [test results](docs/VALIDATION.md) before evaluation.
