# Windows IPTV

A small Windows 10/11 x64 desktop player for live TV from an Xtream Codes account. No channels are included.

## Run

Run `WindowsIPTV-Setup.exe` to install for your Windows account. Setup installs under `%LOCALAPPDATA%\Programs\WindowsIPTV`, adds a Start menu shortcut and offers an optional desktop shortcut. To update, close the player and run the newer setup. Saved services and the theme carry over.

To uninstall, open **Settings → Apps**, select **Windows IPTV**, and choose **Uninstall**. You can keep your saved services and theme or remove them during uninstall.

Install 64-bit VLC 3 in its default location under Program Files. Extract the app and launch WindowsIPTV.exe. Enter your provider's base server URL (including its port if required), username and password, then click Connect. Search or filter by category, then double-click a channel. Choose MPEG-TS or HLS before playing. Press F11 to toggle fullscreen or Esc to leave it.

The playback label shows the decoded video resolution once VLC reports it. Hardware decoding is handled by VLC and depends on the stream and GPU.

Use the **Dark mode** switch above the channel categories to change the theme. The app remembers this preference locally.

Use **Hide channels** in the playback controls to give the video more room. Click **Show channels** to bring the sidebar back.

Select a channel and click **Add to favourites**. Click **Favourites** to browse or search only the saved channels. The button stays highlighted while the filter is active. Click it again to return to the regular list. Favourites are saved separately for each service.

## Credentials and network

Choose **New service…** from the **Service** dropdown, give it a name, enter its server URL and login, then click **Connect**. The app saves it after a successful connection and hides the setup fields. Pick a saved service and click **Connect** to load its channels. Use **Edit service** to change its details, then click **Connect** to validate and save the changes. Existing unnamed services show their server and username until you name them.

Windows encrypts saved logins for your Windows user account in `%LOCALAPPDATA%\WindowsIPTV\login.dat`. An existing single saved login is imported automatically. To remove all saved logins, close the player and delete `login.dat`.

There is no account service, telemetry, update checker or app log. The application sends catalogue requests to your configured provider. VLC follows the media URLs and any redirects or segment links supplied by the provider. Use HTTPS if your provider offers it. HTTP sends credentials without transport encryption.

## Build

Run `powershell -ExecutionPolicy Bypass -File .\build-installer.ps1` to build the player and the standalone setup executable in `dist`.

Run `powershell -ExecutionPolicy Bypass -File .\build.ps1` in this directory on 64-bit Windows. This uses the Windows .NET Framework C# compiler and writes the executable to `dist`. VLC is loaded from the standard installation folder at runtime.

MIT licence for the app source. VLC is installed separately.

