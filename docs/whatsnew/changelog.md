# Acai Changelog

This changelog records Acai releases in reverse chronological order.

## Version 1.0.0

- Acai is now available as the v1.0.0 stable release.
- Native compilation produces PE executables on Windows and ELF executables on Linux.
- Added the standalone updater helper and automatic channel inference from `metadata/VERSION`.
- Added `acai bugreport` for preparing GitHub issue reports.
- Added `#` and `/* ... */` comments.

## Version 0.2.0-beta.1 (beta)

- Introduced a secure updater and fresh-install workflow for channel-based installs (`stable` / `beta`).
- Added staged patch application and binary assembly to safely update running executables.
- Update checks use GitHub's Releases REST API to select the latest stable or beta release and its platform asset.
- Platform-aware installers/extractors: Windows `.exe`, Linux `.tar.gz` are supported for fresh installs.
- Improvements: `metadata/VERSION` is now used as the single source of truth for local versioning; docs updated with upgrade instructions.

### Notes (beta)

- This is a beta release. Installer flows may require elevation on some platforms; test in a safe environment first.
- If you publish patch deltas (bsdiff), ensure a compatible patch tool/package is available for the updater to apply them.

## Navigation

- [Acai 1.0.0](1.0.0.md)
- [What's New](main.md)
- [Contents](../contents.md)

## Notes

The changelog is kept short and focused on the latest feature set.
