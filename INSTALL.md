# Install Windows IPTV

## Before you start

- Windows 10 or 11 x64.
- [VLC 3 for Windows](https://www.videolan.org/vlc/download-windows.html), 64-bit, installed in its default location under Program Files.
- Your provider’s Xtream Codes server URL, username and password.

## Install or update

1. Close Windows IPTV if it is running.
2. [Download WindowsIPTV-Setup-0.1.4.exe](https://github.com/CBDesignS/WindowsIPTV/raw/main/downloads/WindowsIPTV-Setup-0.1.4.exe) and run it. The installer is unsigned.
3. Select **Create a desktop shortcut** if you want one, then click **Install**.
4. Open **Windows IPTV** from the Start menu or the desktop shortcut.

Setup installs to `%LOCALAPPDATA%\Programs\WindowsIPTV` for your Windows user account. An update keeps your saved services, favourites and theme.

### Verify the download

In PowerShell, run this from the folder containing the installer.

```powershell
Get-FileHash .\WindowsIPTV-Setup-0.1.4.exe -Algorithm SHA256
```

The SHA-256 should be `802D80D7D1DF53832A2BDBDA5FE603A91A3B175912289105BEE760E718C5F136`.

## Uninstall

Close the player. Open **Settings**, then **Apps**, find **Windows IPTV**, and choose **Uninstall**. The uninstaller asks whether to remove saved services, favourites and the theme. Choose **No** at that prompt if you want to keep them for a later reinstall.

[Help with connecting and playback](HELP.md)
