using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class SeriesTitle
{
    public int series_id { get; set; }
    public string name { get; set; }
    public override string ToString() { return name; }
}

internal sealed class Episode
{
    public string id { get; set; }
    public int episode_num { get; set; }
    public string title { get; set; }
    public string container_extension { get; set; }
    public object info { get; set; }
    public string plot { get; set; }

    public string Synopsis()
    {
        var fields = info as IDictionary<string, object>;
        object value;
        var nestedPlot = fields != null && fields.TryGetValue("plot", out value) ? value as string : null;
        return String.IsNullOrWhiteSpace(nestedPlot) ? plot : nestedPlot;
    }
    public override string ToString()
    {
        return "E" + episode_num + (String.IsNullOrWhiteSpace(title) ? "" : "  " + title);
    }
}

internal sealed class SeriesDetails
{
    public object episodes { get; set; }

    public SortedDictionary<int, List<Episode>> Seasons()
    {
        var seasons = new SortedDictionary<int, List<Episode>>();
        var groups = episodes as IDictionary<string, object>;
        if (groups != null)
        {
            foreach (var group in groups)
            {
                int number;
                if (Int32.TryParse(group.Key, out number)) AddSeason(seasons, number, group.Value);
            }
        }
        else
        {
            var array = episodes as System.Collections.IList;
            if (array != null)
                for (int number = 0; number < array.Count; number++) AddSeason(seasons, number, array[number]);
        }
        return seasons;
    }

    private static void AddSeason(SortedDictionary<int, List<Episode>> seasons, int number, object items)
    {
        if (!(items is System.Collections.IList)) return;
        var serializer = new JavaScriptSerializer();
        var list = serializer.ConvertToType<List<Episode>>(items)
            .Where(episode => episode != null && !String.IsNullOrWhiteSpace(episode.id))
            .OrderBy(episode => episode.episode_num).ToList();
        if (list.Count > 0) seasons[number] = list;
    }
}

internal sealed partial class PlayerWindow
{
    private readonly Panel liveBrowser = new Panel { Dock = DockStyle.Fill };
    private readonly Panel seriesBrowser = new Panel { Dock = DockStyle.Fill, Visible = false };
    private readonly ComboBox browseMode = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Browse Live TV or Series" };
    private readonly TextBox seriesSearch = new TextBox { Dock = DockStyle.Top, AccessibleName = "Search series" };
    private readonly CheckBox seriesFavouritesOnly = new CheckBox {
        Text = "Favourites", Appearance = Appearance.Button, TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
        Dock = DockStyle.Top, Height = 30
    };
    private readonly Button toggleSeriesFavourite = new Button {
        Text = "Add to favourites", Dock = DockStyle.Bottom, Height = 32, Enabled = false
    };
    private readonly ListBox seriesItems = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Series and episodes" };
    private readonly ComboBox seasonPicker = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Season", Visible = false };
    private readonly Button backToShows = new Button { Text = "Back to series", Dock = DockStyle.Top, Height = 30, Visible = false };
    private readonly Label seriesStatus = new Label { Dock = DockStyle.Top, Height = 38 };
    private readonly Button backTen = new Button { Text = "-10 sec", AutoSize = true, Visible = false };
    private readonly Button forwardTen = new Button { Text = "+10 sec", AutoSize = true, Visible = false };
    private List<SeriesTitle> seriesTitles;
    private SortedDictionary<int, List<Episode>> seasons;
    private bool seriesLoading;
    private bool episodesLoading;
    private bool playingEpisode;

    private sealed class SeasonChoice
    {
        public int Number;
        public override string ToString() { return "Season " + Number; }
    }

    private void ConfigureSeriesBrowser()
    {
        browseMode.Items.AddRange(new object[] { "Live TV", "Series" });
        browseMode.SelectedIndex = 0;
        browseMode.DrawItem += DrawComboItem;
        seasonPicker.DrawItem += DrawComboItem;
        browseMode.SelectedIndexChanged += delegate {
            var series = browseMode.SelectedIndex == 1;
            liveBrowser.Visible = !series;
            seriesBrowser.Visible = series;
            ScheduleGuide();
            if (series) LoadSeries();
        };
        seriesBrowser.Controls.AddRange(new Control[] { seriesItems, toggleSeriesFavourite, seasonPicker, seriesStatus, seriesSearch, seriesFavouritesOnly, backToShows });
        seriesFavouritesOnly.CheckedChanged += delegate {
            UpdateToggleStyle(seriesFavouritesOnly);
            ShowSeriesTitles();
        };
        seriesItems.SelectedIndexChanged += delegate { UpdateSeriesFavourite(); };
        seriesItems.SelectedIndexChanged += delegate { ScheduleGuide(); };
        toggleSeriesFavourite.Click += delegate { ToggleSeriesFavourite(); };
        seriesSearch.TextChanged += delegate { ShowSeriesTitles(); };
        seasonPicker.SelectedIndexChanged += delegate { ShowEpisodes(); };
        backToShows.Click += delegate { ShowSeriesTitles(); };
        seriesItems.DoubleClick += delegate { OpenSeriesItem(); };
        seriesItems.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { OpenSeriesItem(); e.SuppressKeyPress = true; }
        };
        backTen.Click += delegate { if (playing != null && playingEpisode) vlc.SeekRelative(-10000); };
        forwardTen.Click += delegate { if (playing != null && playingEpisode) vlc.SeekRelative(10000); };
    }

    private void ResetSeries()
    {
        seriesTitles = null;
        seriesLoading = episodesLoading = false;
        seriesSearch.Enabled = seriesItems.Enabled = seriesFavouritesOnly.Enabled = true;
        ShowSeriesTitles();
    }

    private async void LoadSeries()
    {
        if (account == null) { seriesStatus.Text = "Connect to browse series."; return; }
        if (!connect.Enabled || seriesTitles != null || seriesLoading) return;
        var current = account;
        seriesLoading = true;
        seriesStatus.Text = "Loading series...";
        var titles = await ReadSeriesData(current.Fetch<SeriesTitle>("get_series", shutdown.Token), current, "Could not load series. Reopen Series to retry.");
        if (IsDisposed || account != current) return;
        seriesLoading = false;
        if (titles == null) return;
        seriesTitles = titles.Where(show => show != null && show.series_id > 0 && !String.IsNullOrWhiteSpace(show.name)).ToList();
        ShowSeriesTitles();
    }

    private async Task<T> ReadSeriesData<T>(Task<T> request, Xtream current, string error) where T : class
    {
        try
        {
            var result = await request;
            if (result != null) return result;
        }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
        catch (ArgumentException) { }
        if (!IsDisposed && account == current) seriesStatus.Text = error;
        return null;
    }

    private void ShowSeriesTitles()
    {
        seasons = null;
        seasonPicker.Visible = backToShows.Visible = false;
        seriesSearch.Visible = seriesFavouritesOnly.Visible = toggleSeriesFavourite.Visible = true;
        if (seriesTitles == null)
        {
            seriesItems.DataSource = null;
            UpdateSeriesFavourite();
            if (!seriesLoading) seriesStatus.Text = account == null ? "Connect to browse series." : "Browse your service's series.";
            return;
        }
        var query = seriesSearch.Text.Trim();
        var selected = seriesItems.SelectedItem as SeriesTitle;
        var matches = seriesTitles.Where(show => (!seriesFavouritesOnly.Checked || IsSeriesFavourite(show)) &&
            show.name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        seriesItems.DataSource = matches;
        if (selected != null && matches.Contains(selected)) seriesItems.SelectedItem = selected;
        UpdateSeriesFavourite();
        seriesStatus.Text = matches.Count == 0
            ? (seriesFavouritesOnly.Checked ? "No matching favourites." : "No series found.")
            : matches.Count + " series. Open a show to view episodes.";
    }

    private bool IsSeriesFavourite(SeriesTitle show)
    {
        var ids = activeProfile == null ? null : activeProfile.FavouriteSeriesIds;
        return ids != null && ids.Contains(show.series_id);
    }

    private void UpdateSeriesFavourite()
    {
        var show = seriesItems.SelectedItem as SeriesTitle;
        toggleSeriesFavourite.Enabled = show != null && activeProfile != null && connect.Enabled && !episodesLoading;
        toggleSeriesFavourite.Text = show != null && IsSeriesFavourite(show)
            ? "Remove from favourites" : "Add to favourites";
    }

    private void ToggleSeriesFavourite()
    {
        var show = seriesItems.SelectedItem as SeriesTitle;
        if (show == null || activeProfile == null || !connect.Enabled || episodesLoading) return;
        var before = activeProfile.FavouriteSeriesIds;
        var updated = before == null ? new List<int>() : new List<int>(before);
        if (!updated.Remove(show.series_id)) updated.Add(show.series_id);
        activeProfile.FavouriteSeriesIds = updated;
        if (!SavedLogin.TrySave(LoginFile, profiles))
        {
            activeProfile.FavouriteSeriesIds = before;
            MessageBox.Show(this, "Windows IPTV could not save the series favourites.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        ShowSeriesTitles();
    }

    private async void OpenSeriesItem()
    {
        if (account == null || !connect.Enabled || episodesLoading) return;
        var episode = seriesItems.SelectedItem as Episode;
        if (episode != null)
        {
            PlayMedia(new Channel { name = episode.ToString() }, delegate { return account.EpisodeStream(episode); }, true);
            return;
        }
        var show = seriesItems.SelectedItem as SeriesTitle;
        if (show == null) return;
        var current = account;
        episodesLoading = true;
        seriesFavouritesOnly.Enabled = false;
        UpdateSeriesFavourite();
        seriesSearch.Enabled = seriesItems.Enabled = false;
        seriesStatus.Text = "Loading episodes...";
        var details = await ReadSeriesData(current.FetchEpisodes(show.series_id, shutdown.Token), current, "Could not load episodes. Open the show to retry.");
        if (IsDisposed || account != current) return;
        episodesLoading = false;
        seriesFavouritesOnly.Enabled = true;
        seriesSearch.Enabled = seriesItems.Enabled = true;
        UpdateSeriesFavourite();
        if (details == null) return;
        try
        {
            seasons = details.Seasons();
        }
        catch (ArgumentException) { seriesStatus.Text = "The provider returned invalid episode data."; return; }
        catch (InvalidOperationException) { seriesStatus.Text = "The provider returned invalid episode data."; return; }
        if (seasons.Count == 0) { seriesStatus.Text = "This show has no episodes."; return; }
        ShowSeasons(show.name);
    }

    private void ShowSeasons(string title)
    {
        seriesSearch.Visible = seriesFavouritesOnly.Visible = toggleSeriesFavourite.Visible = false;
        seasonPicker.Visible = backToShows.Visible = true;
        seasonPicker.DataSource = seasons.Keys.Select(number => new SeasonChoice { Number = number }).ToList();
        ShowEpisodes();
        seriesStatus.Text = title;
    }

    private void ShowEpisodes()
    {
        var season = seasonPicker.SelectedItem as SeasonChoice;
        if (seasons != null && season != null && seasons.ContainsKey(season.Number))
            seriesItems.DataSource = seasons[season.Number];
    }

    private void TestSeriesBrowser()
    {
        var payload = @"{""episodes"":{""2"":[{""id"":42,""episode_num"":3,""title"":""Example"",""container_extension"":""mkv""}]}}";
        seasons = new JavaScriptSerializer().Deserialize<SeriesDetails>(payload).Seasons();
        ShowSeasons("Test show");
        var episode = (Episode)seriesItems.Items[0];
        using (var fixture = new Xtream("https://example.invalid/api", "sample", "sample"))
            if (fixture.EpisodeStream(episode).AbsolutePath != "/api/series/sample/sample/42.mkv")
                throw new InvalidOperationException("Series fixture failed.");
        seriesTitles = new List<SeriesTitle> {
            new SeriesTitle { series_id = 2, name = "Saved show" },
            new SeriesTitle { series_id = 3, name = "Another show" }
        };
        activeProfile = new SavedLogin { FavouriteSeriesIds = new List<int> { 2 } };
        seriesFavouritesOnly.Checked = true;
        if (seriesItems.Items.Count != 1 || ((SeriesTitle)seriesItems.Items[0]).series_id != 2 ||
            toggleSeriesFavourite.Text != "Remove from favourites")
            throw new InvalidOperationException("Series favourites fixture failed.");
        activeProfile = new SavedLogin { FavouriteChannelIds = new List<int> { 2 } };
        ShowSeriesTitles();
        if (seriesItems.Items.Count != 0)
            throw new InvalidOperationException("Series favourites should be separate from Live TV.");
        activeProfile = null;
        seriesFavouritesOnly.Checked = false;
        ResetSeries();
    }
}

