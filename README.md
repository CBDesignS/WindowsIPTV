# Windows IPTV

A small Windows 10/11 x64 desktop player for live TV from an Xtream Codes account. No channels are included.

## Run

Install 64-bit VLC 3 in its default location under Program Files. Extract the app and launch WindowsIPTV.exe. Enter your provider's base server URL (including its port if required), username and password, then click Connect. Search or filter by category, then double-click a channel. Choose MPEG-TS or HLS before playing. Press F11 to toggle fullscreen or Esc to leave it.

The playback label shows the decoded video resolution once VLC reports it. Hardware decoding is handled by VLC and depends on the stream and GPU.

Use the **Dark mode** switch above the channel categories to change the theme. The app remembers this preference locally.

Use **Hide channels** in the playback controls to give the video more room. Click **Show channels** to bring the sidebar back.

## Credentials and network

Type a server URL into the dropdown, enter its login and click **Connect** to add a service. The dropdown lists saved services by server and username, so two accounts on the same server can be selected separately. Selecting a service fills in its login. Click **Connect** to switch channels to that service. The most recently connected service is filled in on launch.

Windows encrypts saved logins for your Windows user account in `%LOCALAPPDATA%\WindowsIPTV\login.dat`. An existing single saved login is imported automatically. To remove all saved logins, close the player and delete `login.dat`.

There is no account service, telemetry, update checker or app log. The application sends catalogue requests to your configured provider. VLC follows the media URLs and any redirects or segment links supplied by the provider. Use HTTPS if your provider offers it. HTTP sends credentials without transport encryption.

## Build

Run `powershell -ExecutionPolicy Bypass -File .\build.ps1` in this directory on 64-bit Windows. This uses the Windows .NET Framework C# compiler and writes the executable to `dist`. VLC is loaded from the standard installation folder at runtime.

MIT licence for the app source. VLC is installed separately.

