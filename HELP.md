# Windows IPTV Help

## Add or switch a service

Choose **New service** in the **Service** dropdown. Give the service a name and enter the provider’s base server URL, including the port if supplied, plus your username and password. Click **Connect**. A successful connection saves the profile and hides the setup fields.

Pick a saved service and click **Connect** to load its channels. **Edit service** reopens the setup fields. Click **Connect** to validate and save your edits.

## Browse and play channels

Choose a category or type part of a channel name in **Search channels**. Double-click a channel or select it and press **Enter**. Use **Stop** to end playback, **F11** to toggle fullscreen, or **Esc** to leave fullscreen. **Hide channels** gives the video more room.

To save a channel, select it and click **Add to favourites** below the list. Click **Favourites** to show only saved channels for the connected service. The button stays highlighted while the filter is active. Click it again to return to the regular list. Use **Remove from favourites** to take a selected channel off the list.

Click **Dark mode** to change the theme. The app remembers your choice. **Buy me a coffee** opens the project’s PayPal support link in your default browser.

## Troubleshooting

| What you see | What to check |
| --- | --- |
| The service fails to connect | Check the URL, port and login. Test whether the service is reachable from your current network or VPN. |
| Channels load but none play | Check that 64-bit VLC 3 is installed in its default location. Select the other stream format, **MPEG-TS** or **HLS**, and reopen the channel. |
| Only one channel fails | Try another channel on the same service to see whether the problem affects the whole service. |
| Playback stutters | Try a lower-resolution stream or compare the same channel on another connection. If you use a VPN, try another VPN server. |
| You want to check whether a stream is 4K | Read the decoded resolution beside the channel name. **3840 × 2160** is UHD and **1920 × 1080** is Full HD. |

Saved services and favourites live in `%LOCALAPPDATA%\WindowsIPTV\login.dat`, encrypted for your Windows user account. The theme is in `theme.txt` in the same folder.
