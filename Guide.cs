using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class GuideResponse
{
    public List<GuideEntry> epg_listings { get; set; }

    public IEnumerable<GuideSlot> Upcoming(DateTimeOffset now)
    {
        return (epg_listings ?? new List<GuideEntry>()).Where(entry => entry != null)
            .Select(entry => new GuideSlot {
                Start = GuideEntry.ReadTime(entry.start_timestamp, entry.start),
                End = GuideEntry.ReadTime(entry.stop_timestamp, entry.end),
                Title = GuideEntry.ReadTitle(entry.title)
            })
            .Where(slot => slot.End > now && slot.Start < now.AddHours(2) && slot.End > slot.Start &&
                slot.Start != DateTimeOffset.MinValue)
            .OrderBy(slot => slot.Start);
    }
}

internal sealed class GuideEntry
{
    public string title { get; set; }
    public string start_timestamp { get; set; }
    public string stop_timestamp { get; set; }
    public string start { get; set; }
    public string end { get; set; }

    public static DateTimeOffset ReadTime(string timestamp, string fallback)
    {
        long seconds;
        if (Int64.TryParse(timestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds) &&
            seconds > 0 && seconds <= 253402300799L)
            return new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds);
        DateTimeOffset time;
        return DateTimeOffset.TryParse(fallback, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out time)
            ? time : DateTimeOffset.MinValue;
    }

    public static string ReadTitle(string title)
    {
        if (String.IsNullOrWhiteSpace(title)) return "Untitled programme";
        try
        {
            var decoded = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(title));
            if (!String.IsNullOrWhiteSpace(decoded) && !decoded.Any(Char.IsControl)) return decoded;
        }
        catch (FormatException) { }
        catch (DecoderFallbackException) { }
        return title;
    }
}

internal sealed class GuideSlot
{
    public DateTimeOffset Start;
    public DateTimeOffset End;
    public string Title;

    public string Display(DateTimeOffset now)
    {
        return (Start <= now ? "Now  |  " : "") +
            Start.ToLocalTime().ToString("HH:mm") + " - " + End.ToLocalTime().ToString("HH:mm") + "  " + Title;
    }
}

internal sealed partial class PlayerWindow
{
    private readonly Panel guidePanel = new Panel { Dock = DockStyle.Fill, Visible = false };
    private readonly Label guideTitle = new Label { Dock = DockStyle.Top, Height = 44, Padding = new Padding(14, 12, 0, 0) };
    private readonly TextBox episodeSynopsis = new TextBox {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
        AccessibleName = "Episode synopsis", Visible = false
    };
    private readonly ListBox guideEntries = new ListBox {
        Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = "Programme listings"
    };
    private readonly System.Windows.Forms.Timer guideTimer = new System.Windows.Forms.Timer();
    private readonly Dictionary<int, Tuple<DateTimeOffset, GuideResponse>> guideCache =
        new Dictionary<int, Tuple<DateTimeOffset, GuideResponse>>();
    private CancellationTokenSource guideRequest;

    private void ConfigureGuide()
    {
        guidePanel.Controls.AddRange(new Control[] { guideEntries, episodeSynopsis, guideTitle });
        guideTimer.Tick += delegate { guideTimer.Stop(); LoadGuide(); };
    }

    private void ScheduleGuide()
    {
        guideTimer.Stop();
        if (guideRequest != null) guideRequest.Cancel();
        var channel = channelList.SelectedItem as Channel;
        var episode = browseMode.SelectedIndex == 1 ? seriesItems.SelectedItem as Episode : null;
        var showSynopsis = playing == null && !fullscreen && episode != null;
        var showListings = playing == null && !fullscreen && browseMode.SelectedIndex == 0 &&
            account != null && channel != null && connect.Enabled;
        episodeSynopsis.Visible = showSynopsis;
        guideEntries.Visible = showListings;
        guidePanel.Visible = showSynopsis || showListings;
        video.Visible = !showSynopsis && !showListings;
        if (showSynopsis)
        {
            guideTitle.Text = episode.ToString();
            var synopsis = episode.Synopsis();
            episodeSynopsis.Text = String.IsNullOrWhiteSpace(synopsis) ? "No synopsis available." : synopsis.Trim();
            return;
        }
        if (!showListings) return;
        guideTitle.Text = channel.name + "  |  Now & Next";
        guideEntries.Items.Clear();
        guideEntries.Items.Add("Loading programme listings...");
        guideTimer.Interval = 300;
        guideTimer.Start();
    }

    private async void LoadGuide()
    {
        var channel = channelList.SelectedItem as Channel;
        var current = account;
        if (!guidePanel.Visible || channel == null || current == null || !connect.Enabled) return;

        var now = DateTimeOffset.UtcNow;
        Tuple<DateTimeOffset, GuideResponse> cached;
        if (guideCache.TryGetValue(channel.stream_id, out cached) && cached.Item1 > now)
        {
            ShowGuide(cached.Item2, now);
            return;
        }

        var request = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        guideRequest = request;
        GuideResponse response = null;
        try { response = await current.FetchGuide(channel.stream_id, request.Token); }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) { }
        catch (InvalidOperationException) { }
        catch (ArgumentException) { }
        finally
        {
            if (guideRequest == request) guideRequest = null;
        }

        bool cancelled = request.IsCancellationRequested;
        request.Dispose();
        if (cancelled || IsDisposed || account != current || !guidePanel.Visible ||
            channelList.SelectedItem != channel || !connect.Enabled) return;
        now = DateTimeOffset.UtcNow;
        if (response != null)
        {
            if (guideCache.Count >= 100) guideCache.Clear();
            guideCache[channel.stream_id] = Tuple.Create(now.AddMinutes(5), response);
        }
        ShowGuide(response, now);
    }

    private void ShowGuide(GuideResponse response, DateTimeOffset now)
    {
        guideEntries.Items.Clear();
        var entries = response == null ? new string[0] :
            response.Upcoming(now).Select(slot => slot.Display(now)).ToArray();
        guideEntries.Items.AddRange(entries);
        if (entries.Length == 0) guideEntries.Items.Add("No programme listings available.");
        guideTimer.Interval = response == null ? 60000 : 30000;
        guideTimer.Start();
    }

    private void TestGuide()
    {
        var response = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<GuideResponse>(
            @"{""epg_listings"":[{""title"":""TmV3cw=="",""start_timestamp"":1700000000,""stop_timestamp"":""1700003600""},{""title"":""Later show"",""start_timestamp"":""1700010000"",""stop_timestamp"":""1700013600""}]}");
        var now = GuideEntry.ReadTime("1700000100", null);
        var slots = response.Upcoming(now).ToList();
        if (slots.Count != 1 || slots[0].Title != "News" || !slots[0].Display(now).StartsWith("Now"))
            throw new InvalidOperationException("Guide fixture failed.");
        var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
        var episode = serializer.Deserialize<Episode>(@"{""info"":{""plot"":""Sample synopsis""}}");
        if (episode.Synopsis() != "Sample synopsis" ||
            serializer.Deserialize<Episode>(@"{""info"":[]}").Synopsis() != null)
            throw new InvalidOperationException("Synopsis fixture failed.");
    }
}

