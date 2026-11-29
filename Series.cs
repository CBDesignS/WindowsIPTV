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
            if (series) LoadSeries();
        };
        seriesBrowser.Controls.AddRange(new Control[] { seriesItems, seasonPicker, seriesStatus, seriesSearch, backToShows });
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
        seriesSearch.Enabled = seriesItems.Enabled = true;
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
        seriesSearch.Visible = true;
        if (seriesTitles == null)
        {
            seriesItems.DataSource = null;
            if (!seriesLoading) seriesStatus.Text = account == null ? "Connect to browse series." : "Browse your service's series.";
            return;
        }
        var query = seriesSearch.Text.Trim();
        var matches = seriesTitles.Where(show => show.name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        seriesItems.DataSource = matches;
        seriesStatus.Text = matches.Count == 0 ? "No series found." : matches.Count + " series. Open a show to view episodes.";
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
        seriesSearch.Enabled = seriesItems.Enabled = false;
        seriesStatus.Text = "Loading episodes...";
        var details = await ReadSeriesData(current.FetchEpisodes(show.series_id, shutdown.Token), current, "Could not load episodes. Open the show to retry.");
        if (IsDisposed || account != current) return;
        episodesLoading = false;
        seriesSearch.Enabled = seriesItems.Enabled = true;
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
        seriesSearch.Visible = false;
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
        ResetSeries();
    }
}

