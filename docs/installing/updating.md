# Updating Acai

Acai includes a standalone updater that checks GitHub Releases, downloads the selected platform package, and installs it after the required approval.

## Update automatically

Run:

```powershell
acai update
```

The updater reads `metadata/VERSION` and normally stays on the current channel:

- A beta version such as `1.0.0-beta.2` uses the beta channel.
- A stable version uses the stable channel.

To override the inferred channel:

```powershell
acai update --channel stable
acai update --channel beta
```

An explicitly selected channel follows that channel's latest release even if switching from stable to beta means installing a lower version number. For example, selecting beta downloads the newest published beta release.

## If no update is available

The updater exits normally and Acai reports:

```text
Acai is already on the newest version (...)
```

## Download locations

Downloaded release packages are saved and retained under:

- Windows: `%LOCALAPPDATA%\Acai\downloads`
- Linux: `~/.local/share/Acai/downloads`

The updater's temporary handoff files are kept separately under the `update` directory.

## Platform packages

Release assets use these names:

- Windows: `acai-windows-x64.exe`
- Linux: `acai-linux-x64.tar.gz`

Some Windows/Linux updates require the same administrator or user approval step used by normal software installers.

## Troubleshooting

- Check that `metadata/VERSION` exists in the installed Acai directory.
- Confirm that the selected GitHub release includes the platform package shown above.
- Keep `acai.updater` and its bundled .NET runtime files with Acai.

## Navigation

- [Home](../main.md)
- [Acai 1.0.0](../whatsnew/1.0.0.md)
- [Contents](../contents.md)
