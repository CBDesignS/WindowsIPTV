using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal sealed partial class PlayerWindow : Form
{
    private const string NewService = "New service…";
    private readonly ComboBox service = new ComboBox { Width = 245, DropDownWidth = 410, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button editService = new Button { Text = "Edit service", AutoSize = true };
    private readonly TextBox serviceName = new TextBox { Width = 150 };
    private readonly TextBox server = new TextBox { Width = 230 };
    private readonly TextBox username = new TextBox { Width = 125 };
    private readonly TextBox password = new TextBox { Width = 125, UseSystemPasswordChar = true };
    private readonly Button connect = new Button { Text = "Connect", AutoSize = true };
    private readonly ComboBox format = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 105 };
    private readonly ComboBox category = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
    private readonly TextBox search = new TextBox { Dock = DockStyle.Top };
    private readonly ListBox channelList = new ListBox { Dock = DockStyle.Fill, DisplayMember = "name", IntegralHeight = false };
    private readonly Panel video = new Panel { BackColor = Color.Black, Dock = DockStyle.Fill };
    private readonly Label status = new Label { AutoSize = true, Padding = new Padding(0, 7, 0, 0) };
    private readonly Panel login = new Panel { Dock = DockStyle.Top };
    private readonly FlowLayoutPanel loginFields = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(6) };
    private readonly FlowLayoutPanel controls = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(6), WrapContents = false };
    private readonly Panel sidebar = new Panel { Dock = DockStyle.Left, Width = 275, Padding = new Padding(8) };
    private readonly TrackBar volume = new TrackBar { Minimum = 0, Maximum = 100, Value = 75, Width = 105, TickStyle = TickStyle.None };
    private readonly CheckBox darkMode = new CheckBox {
        Text = "Dark mode", Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
        Dock = DockStyle.Top, Height = 32
    };
    private readonly Button toggleChannels = new Button { Text = "Hide channels", AutoSize = true };
    private readonly CheckBox favouritesOnly = new CheckBox {
        Text = "Favourites", Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
        Dock = DockStyle.Top, Height = 30
    };
    private readonly Button toggleFavourite = new Button { Text = "Add to favourites", Dock = DockStyle.Bottom, Height = 32, Enabled = false };
    private static readonly string ThemeFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsIPTV", "theme.txt");
    private static readonly string LoginFile = Path.Combine(Path.GetDirectoryName(ThemeFile), "login.dat");
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 350 };
    private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
    private readonly List<SavedLogin> profiles;
    private List<Channel> channels = new List<Channel>();
    private Xtream account;
    private SavedLogin activeProfile;
    private Vlc vlc;
    private Channel playing;
    private bool fullscreen;
    private bool channelsHidden;
    private FormWindowState previousState;

    [STAThread]
    private static void Main(string[] args)
    {
        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)0; // Use the Windows TLS defaults.
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new PlayerWindow(args.Length == 1 && args[0] == "--smoke"));
    }

    private PlayerWindow(bool smoke)
    {
        Text = "Windows IPTV";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(1100, 655);
        MinimumSize = new Size(865, 410);
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        AcceptButton = connect;
        format.Items.AddRange(new object[] { "MPEG-TS", "HLS" });
        format.SelectedIndex = 0;
        var serviceBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6), WrapContents = false };
        serviceBar.Controls.AddRange(new Control[] {
            Caption("Service"), service, connect, editService,
            ActionButton("Buy me a coffee", delegate { OpenSupportLink(); })
        });
        loginFields.Controls.AddRange(new Control[] {
            Caption("Name"), serviceName, Caption("Server URL"), server, Caption("Username"), username, Caption("Password"), password
        });
        login.Controls.AddRange(new Control[] { loginFields, serviceBar });
        service.AccessibleName = "IPTV service";
        serviceName.AccessibleName = "Service name";
        server.AccessibleName = "Server URL";
        username.AccessibleName = "Username";
        password.AccessibleName = "Password";
        profiles = smoke ? new List<SavedLogin>() : SavedLogin.Load(LoginFile);
        service.DrawItem += DrawComboItem;
        service.SelectionChangeCommitted += delegate { SelectService(); };
        editService.Click += delegate { SetLoginFields(true); serviceName.Focus(); };
        RefreshProfiles(profiles.FirstOrDefault());
        search.AccessibleName = "Search channels";
        category.AccessibleName = "Category";
        format.AccessibleName = "Stream format";
        volume.AccessibleName = "Volume";
        var searchLabel = Caption("Search channels");
        searchLabel.Dock = DockStyle.Top;
        searchLabel.Padding = new Padding(0, 6, 0, 3);
        liveBrowser.Controls.AddRange(new Control[] { channelList, toggleFavourite, search, searchLabel, category, favouritesOnly });
        ConfigureSeriesBrowser();
        sidebar.Controls.AddRange(new Control[] { liveBrowser, seriesBrowser, browseMode, darkMode });
        controls.Controls.AddRange(new Control[] {
            toggleChannels,
            ActionButton("Stop", delegate { Stop(); }),
            ActionButton("Fullscreen", delegate { ToggleFullscreen(); }),
            backTen, forwardTen, format, Caption("Volume"), volume, status
        });
        ConfigureGuide();
        Controls.AddRange(new Control[] { video, guidePanel, controls, sidebar, login });
        category.DrawItem += DrawComboItem;
        format.DrawItem += DrawComboItem;
        darkMode.Checked = ReadDarkMode();
        ApplyTheme();
        darkMode.CheckedChanged += delegate {
            ApplyTheme();
            if (!smoke) SaveTheme();
        };
        status.Text = "Connect to load live channels";
        connect.Click += Connect;
        toggleChannels.Click += delegate { ToggleChannels(); };
        search.TextChanged += delegate { Filter(); };
        category.SelectedIndexChanged += delegate { Filter(); };
        favouritesOnly.CheckedChanged += delegate {
            category.Enabled = !favouritesOnly.Checked;
            UpdateToggleStyle(favouritesOnly);
            Filter();
        };
        channelList.SelectedIndexChanged += delegate { UpdateFavouriteButton(); ScheduleGuide(); };
        toggleFavourite.Click += delegate { ToggleFavourite(); };
        channelList.DoubleClick += delegate { PlaySelected(); };
        channelList.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { PlaySelected(); e.SuppressKeyPress = true; }
        };
        volume.ValueChanged += delegate { if (vlc != null) vlc.Volume(volume.Value); };
        timer.Tick += delegate { UpdatePlayback(); };
        timer.Start();
        if (smoke) Shown += delegate {
            try
            {
                vlc = new Vlc(video.Handle);
                TestSeriesBrowser();
                TestGuide();
                profiles.Add(new SavedLogin { Server = "https://example.invalid", Username = "first", Password = "fixture1" });
                profiles.Add(new SavedLogin { Name = "Second service", Server = "https://example.invalid", Username = "second", Password = "fixture2" });
                RefreshProfiles(profiles[1]);
                if (service.Items.Count != 3 || service.Text != "Second service" || loginFields.Visible ||
                    server.Text != profiles[1].Server || username.Text != "second" || password.Text != "fixture2")
                    throw new InvalidOperationException();
                editService.PerformClick();
                if (!loginFields.Visible || serviceName.Text != "Second service")
                    throw new InvalidOperationException();
                service.SelectedIndex = 0;
                SelectService();
                if (!loginFields.Visible || server.Text.Length != 0 || password.Text.Length != 0)
                    throw new InvalidOperationException();
                activeProfile = profiles[1];
                activeProfile.FavouriteChannelIds = new List<int> { 2 };
                channels = new List<Channel> {
                    new Channel { stream_id = 1, name = "News" },
                    new Channel { stream_id = 2, name = "Sport" }
                };
                favouritesOnly.Checked = true;
                if (channelList.Items.Count != 1 || ((Channel)channelList.Items[0]).stream_id != 2)
                    throw new InvalidOperationException();
                if (favouritesOnly.FlatAppearance.CheckedBackColor != SystemColors.Highlight ||
                    favouritesOnly.ForeColor != SystemColors.HighlightText)
                    throw new InvalidOperationException();
                activeProfile = profiles[0];
                Filter();
                if (channelList.Items.Count != 0) throw new InvalidOperationException();
                favouritesOnly.Checked = false;
                if (channelList.Items.Count != 2 || favouritesOnly.ForeColor == SystemColors.HighlightText)
                    throw new InvalidOperationException();
                darkMode.Checked = true;
                if (search.BackColor.GetBrightness() > 0.4f || category.DrawMode != DrawMode.OwnerDrawFixed)
                    throw new InvalidOperationException();
                if (darkMode.ForeColor != SystemColors.HighlightText || channelList.Bottom > toggleFavourite.Top)
                    throw new InvalidOperationException();
                darkMode.Checked = false;
                if (search.BackColor != SystemColors.Window || category.DrawMode != DrawMode.Normal ||
                    darkMode.FlatStyle != FlatStyle.Standard)
                    throw new InvalidOperationException();
                int videoWidth = video.Width;
                toggleChannels.PerformClick();
                if (sidebar.Visible || video.Width <= videoWidth || toggleChannels.Text != "Show channels")
                    throw new InvalidOperationException();
                ToggleFullscreen();
                ToggleFullscreen();
                if (sidebar.Visible || !toggleChannels.Visible)
                    throw new InvalidOperationException();
                toggleChannels.PerformClick();
                if (!sidebar.Visible || video.Width != videoWidth || toggleChannels.Text != "Hide channels")
                    throw new InvalidOperationException();
            }
            catch { Environment.ExitCode = 1; }
            BeginInvoke(new Action(Close));
        };
    }

    private void RefreshProfiles(SavedLogin selected)
    {
        service.Items.Clear();
        service.Items.Add(NewService);
        service.Items.AddRange(profiles.ToArray());
        service.SelectedIndex = selected == null ? 0 : profiles.IndexOf(selected) + 1;
        SelectService();
    }

    private void SelectService()
    {
        var profile = service.SelectedItem as SavedLogin;
        serviceName.Text = profile == null ? "" : profile.Name;
        server.Text = profile == null ? "" : profile.Server;
        username.Text = profile == null ? "" : profile.Username;
        password.Text = profile == null ? "" : profile.Password;
        SetLoginFields(profile == null);
    }

    private void SetLoginFields(bool visible)
    {
        loginFields.Visible = visible;
        editService.Visible = !visible;
        login.Height = visible ? 120 : 44;
    }

    private static bool ReadDarkMode()
    {
        try { return File.ReadAllText(ThemeFile) == "dark"; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private void SaveTheme()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile));
            File.WriteAllText(ThemeFile, darkMode.Checked ? "dark" : "light");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void ApplyTheme()
    {
        var dark = darkMode.Checked;
        ApplyColors(this, dark);
        UpdateToggleStyle(favouritesOnly);
        UpdateToggleStyle(seriesFavouritesOnly);
        UpdateToggleStyle(darkMode);
        category.DrawMode = format.DrawMode = service.DrawMode = browseMode.DrawMode = seasonPicker.DrawMode =
            dark ? DrawMode.OwnerDrawFixed : DrawMode.Normal;
        ApplyTitleBar();
    }

    private void UpdateToggleStyle(CheckBox toggle)
    {
        var dark = darkMode.Checked;
        var selected = toggle.Checked;
        toggle.FlatStyle = dark || selected ? FlatStyle.Flat : FlatStyle.Standard;
        toggle.UseVisualStyleBackColor = !dark && !selected;
        toggle.BackColor = dark ? Color.FromArgb(56, 61, 70) : SystemColors.Control;
        toggle.ForeColor = selected ? SystemColors.HighlightText
            : dark ? Color.FromArgb(235, 238, 244) : SystemColors.ControlText;
        toggle.FlatAppearance.BorderColor = selected ? SystemColors.Highlight
            : dark ? Color.FromArgb(119, 126, 139) : SystemColors.ControlDark;
        toggle.FlatAppearance.CheckedBackColor = SystemColors.Highlight;
        toggle.FlatAppearance.MouseOverBackColor = selected ? SystemColors.Highlight : Color.Empty;
        toggle.FlatAppearance.MouseDownBackColor = selected ? SystemColors.Highlight : Color.Empty;
    }

    private void ApplyColors(Control control, bool dark)
    {
        if (control == video) return;
        var field = control is TextBox || control is ComboBox || control is ListBox;
        control.BackColor = dark
            ? (field ? Color.FromArgb(48, 52, 60) : Color.FromArgb(32, 35, 41))
            : (field ? SystemColors.Window : SystemColors.Control);
        control.ForeColor = dark ? Color.FromArgb(235, 238, 244) : SystemColors.ControlText;
        var button = control as Button;
        if (button != null)
        {
            button.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
            button.UseVisualStyleBackColor = !dark;
            if (dark)
            {
                button.BackColor = Color.FromArgb(56, 61, 70);
                button.FlatAppearance.BorderColor = Color.FromArgb(119, 126, 139);
            }
        }
        foreach (Control child in control.Controls) ApplyColors(child, dark);
    }

    private static void DrawComboItem(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var combo = (ComboBox)sender;
        var selected = (e.State & DrawItemState.Selected) != 0;
        using (var background = new SolidBrush(selected ? SystemColors.Highlight : combo.BackColor))
            e.Graphics.FillRectangle(background, e.Bounds);
        TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), combo.Font, e.Bounds,
            selected ? SystemColors.HighlightText : combo.ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        e.DrawFocusRectangle();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBar();
    }

    private void ApplyTitleBar()
    {
        if (!IsHandleCreated) return;
        int value = darkMode.Checked ? 1 : 0;
        if (DwmSetWindowAttribute(Handle, 20, ref value, sizeof(int)) != 0)
            DwmSetWindowAttribute(Handle, 19, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private static Label Caption(string text) { return new Label { Text = text, AutoSize = true, Padding = new Padding(0, 5, 0, 0) }; }

    private void OpenSupportLink()
    {
        const string url = "https://paypal.me/CBdesignS70";
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, "Could not open your browser. You can visit " + url, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static Button ActionButton(string text, EventHandler handler)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += handler;
        return button;
    }

    private async void Connect(object sender, EventArgs e)
    {
        if (!connect.Enabled) return;
        connect.Enabled = false;
        service.Enabled = editService.Enabled = loginFields.Enabled = false;
        UpdateFavouriteButton();
        status.Text = "Loading channels…";
        Xtream pending = null;
        try
        {
            pending = new Xtream(server.Text, username.Text, password.Text);
            var groups = await pending.Fetch<Category>("get_live_categories", shutdown.Token);
            var loaded = await pending.Fetch<Channel>("get_live_streams", shutdown.Token);
            if (IsDisposed || shutdown.IsCancellationRequested) return;
            Stop();
            if (account != null) account.Dispose();
            account = pending;
            pending = null;
            guideCache.Clear();
            ResetSeries();
            channels = loaded.Where(x => x != null && x.stream_id > 0 && !String.IsNullOrEmpty(x.name)).ToList();
            groups.Insert(0, new Category { category_name = "All channels" });
            category.DisplayMember = "category_name";
            category.DataSource = groups.Where(x => x != null).ToList();
            Filter();
            var saved = new SavedLogin { Name = serviceName.Text.Trim(), Server = server.Text.Trim(), Username = username.Text, Password = password.Text };
            var selected = service.SelectedItem as SavedLogin;
            var previous = profiles.FirstOrDefault(profile => profile.Matches(saved));
            saved.FavouriteChannelIds = previous == null || previous.FavouriteChannelIds == null
                ? new List<int>() : previous.FavouriteChannelIds;
            saved.FavouriteSeriesIds = previous == null ? null : previous.FavouriteSeriesIds;
            activeProfile = saved;
            profiles.RemoveAll(profile => profile == selected || profile.Matches(saved));
            profiles.Insert(0, saved);
            RefreshProfiles(saved);
            Filter();
            status.Text = channels.Count + (SavedLogin.TrySave(LoginFile, profiles) ? " live channels" : " live channels. Logins could not be saved.");
            AcceptButton = null;
        }
        catch (ArgumentException) { if (!IsDisposed) status.Text = "Check the server URL and login fields."; }
        catch (InvalidOperationException error)
        {
            if (!IsDisposed) status.Text = error.Message.StartsWith("Provider returned HTTP ", StringComparison.Ordinal)
                ? error.Message : "The provider returned an unexpected response.";
        }
        catch (OperationCanceledException) { if (!IsDisposed) status.Text = "Connection timed out."; }
        catch (System.Net.Http.HttpRequestException) { if (!IsDisposed) status.Text = "Could not reach the provider."; }
        finally
        {
            if (pending != null) pending.Dispose();
            if (!IsDisposed)
            {
                service.Enabled = editService.Enabled = loginFields.Enabled = connect.Enabled = true;
                UpdateFavouriteButton();
                ScheduleGuide();
                if (browseMode.SelectedIndex == 1) LoadSeries();
            }
        }
    }

    private void Filter()
    {
        var group = category.SelectedItem as Category;
        var term = search.Text.Trim();
        var selected = channelList.SelectedItem as Channel;
        channelList.DataSource = channels.Where(x => (favouritesOnly.Checked
            ? IsFavourite(x)
            : group == null || group.category_id == null || x.category_id == group.category_id) &&
            x.name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        if (selected != null && channelList.Items.Contains(selected)) channelList.SelectedItem = selected;
        UpdateFavouriteButton();
        ScheduleGuide();
    }

    private bool IsFavourite(Channel channel)
    {
        return activeProfile != null && activeProfile.FavouriteChannelIds != null &&
            activeProfile.FavouriteChannelIds.Contains(channel.stream_id);
    }

    private void UpdateFavouriteButton()
    {
        var channel = channelList.SelectedItem as Channel;
        toggleFavourite.Enabled = connect.Enabled && activeProfile != null && channel != null;
        toggleFavourite.Text = channel != null && IsFavourite(channel) ? "Remove from favourites" : "Add to favourites";
    }

    private void ToggleFavourite()
    {
        var channel = channelList.SelectedItem as Channel;
        if (!toggleFavourite.Enabled || channel == null) return;
        var before = activeProfile.FavouriteChannelIds;
        var updated = new List<int>(before);
        if (!updated.Remove(channel.stream_id)) updated.Add(channel.stream_id);
        activeProfile.FavouriteChannelIds = updated;
        if (!SavedLogin.TrySave(LoginFile, profiles))
        {
            activeProfile.FavouriteChannelIds = before;
            MessageBox.Show(this, "Windows IPTV could not save the favourites list.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Filter();
    }

    private void PlaySelected()
    {
        var channel = channelList.SelectedItem as Channel;
        if (account == null || channel == null || !connect.Enabled) return;
        PlayMedia(channel, delegate { return account.Stream(channel.stream_id, format.SelectedIndex == 1); }, false);
    }

    private void PlayMedia(Channel channel, Func<Uri> stream, bool episode)
    {
        try
        {
            var url = stream();
            guidePanel.Visible = false;
            video.Visible = true;
            if (vlc == null) vlc = new Vlc(video.Handle);
            vlc.Play(url);
            playing = channel;
            playingEpisode = episode;
            backTen.Visible = forwardTen.Visible = episode;
            ScheduleGuide();
            vlc.Volume(volume.Value);
            status.Text = "Opening " + channel.name;
        }
        catch (InvalidOperationException error) { playing = null; status.Text = error.Message; }
        catch (BadImageFormatException) { playing = null; status.Text = "VLC must be 64-bit."; }
        catch (EntryPointNotFoundException) { playing = null; status.Text = "This build requires VLC 3."; }
        catch (DllNotFoundException) { playing = null; status.Text = "VLC's playback library could not load."; }
        finally { if (playing == null) ScheduleGuide(); }
    }

    private void UpdatePlayback()
    {
        if (playing == null)
        {
            backTen.Visible = forwardTen.Visible = false;
            return;
        }
        switch (vlc.State)
        {
            case 3:
                var resolution = vlc.Resolution;
                status.Text = playing.name + (resolution.Length == 0 ? "" : "  ·  " + resolution);
                break;
            case 6: status.Text = "Stream ended."; playing = null; break;
            case 7: status.Text = playingEpisode ? "Episode playback failed." : "Playback failed. Try the other stream format."; playing = null; break;
        }
        if (playing == null)
        {
            backTen.Visible = forwardTen.Visible = false;
            ScheduleGuide();
        }
    }

    private void Stop()
    {
        playing = null;
        backTen.Visible = forwardTen.Visible = false;
        if (vlc != null) vlc.Stop();
        status.Text = "Playback stopped";
        ScheduleGuide();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys key)
    {
        if (key == Keys.F11 || (key == Keys.Escape && fullscreen))
        {
            ToggleFullscreen();
            return true;
        }
        return base.ProcessCmdKey(ref message, key);
    }

    private void ToggleChannels()
    {
        channelsHidden = !channelsHidden;
        sidebar.Visible = !channelsHidden;
        toggleChannels.Text = channelsHidden ? "Show channels" : "Hide channels";
    }

    private void ToggleFullscreen()
    {
        SuspendLayout();
        if (!fullscreen) previousState = WindowState;
        WindowState = FormWindowState.Normal;
        fullscreen = !fullscreen;
        ScheduleGuide();
        login.Visible = controls.Visible = !fullscreen;
        sidebar.Visible = !fullscreen && !channelsHidden;
        FormBorderStyle = fullscreen ? FormBorderStyle.None : FormBorderStyle.Sizable;
        WindowState = fullscreen ? FormWindowState.Maximized : previousState;
        ResumeLayout(true);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Dispose();
        guideTimer.Dispose();
        if (guideRequest != null) guideRequest.Cancel();
        shutdown.Cancel();
        if (vlc != null) vlc.Dispose();
        if (account != null) account.Dispose();
        shutdown.Dispose();
        base.OnFormClosed(e);
    }
}

