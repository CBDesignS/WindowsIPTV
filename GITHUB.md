# GitHub and development

## Build locally

Use 64-bit Windows. From the repository folder, run either command in PowerShell.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

The first builds `dist\WindowsIPTV.exe`. The second also creates `dist\WindowsIPTV-Setup.exe`. The scripts use the Windows .NET Framework C# compiler. Playback needs a separate 64-bit VLC 3 installation.

Run `dist\WindowsIPTV.exe --smoke` to exercise the UI and VLC startup without connecting to a live provider. For an installer change, also check install, upgrade and uninstall on a Windows test account.

## Report a problem or propose a change

Open an [issue](https://github.com/CBDesignS/WindowsIPTV/issues) with the app version, Windows version, VLC version and steps to reproduce. Remove IPTV URLs, usernames, passwords and saved login files from screenshots or attachments. For code changes, open a pull request against `main` and describe how you tested it.

## Update the download

Build and test the installer, then copy it to `downloads/WindowsIPTV-Setup-<version>.exe`. Update the version and download links in [README.md](README.md) and [INSTALL.md](INSTALL.md), and replace the install guide’s SHA-256 with the hash of the exact file you publish. Update the installer’s displayed version in `installer/Setup.cs` before building.
