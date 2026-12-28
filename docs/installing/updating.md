# Updating Acai

Acai 1.0.0 includes a standalone updater that exits Acai, downloads the selected package, and replaces the installed files after elevation/permission approval.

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

## If no update is available

The updater exits normally and Acai reports:

```text
Acai is already on the newest version (...)
```

## Download locations

The updater keeps temporary update files under:

- Windows: `%LOCALAPPDATA%\Acai\update`
- Linux: `~/.local/share/Acai/update`

Temporary files are removed after a successful update.

## Platform packages

Release assets use these names:

- Windows: `Acai-windows-x64.exe`
- Linux: `Acai-linux-x64.tar.gz`

Some Windows/Linux updates require the same administrator or user approval step used by normal software installers.

## Troubleshooting

- Check that `metadata/VERSION` exists in the installed Acai directory.
- Confirm the selected channel has a valid latest-version entry in the release matrix.
- Keep the bundled `Acai.Updater` executable and its runtime files with Acai.

## Navigation

- [Home](../main.md)
- [Acai 1.0.0](../whatsnew/1.0.0.md)
- [Contents](../contents.md)
