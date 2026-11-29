using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class Channel
{
    public string name { get; set; }
    public int stream_id { get; set; }
    public string category_id { get; set; }
}

internal sealed class Category
{
    public string category_id { get; set; }
    public string category_name { get; set; }
}

internal sealed class Xtream : IDisposable
{
    private readonly Uri server;
    private readonly string user;
    private readonly string password;
    private readonly HttpClient http = new HttpClient(new HttpClientHandler {
        AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    }) { Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = 32 * 1024 * 1024 };

    public Xtream(string address, string username, string secret)
    {
        Uri url;
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out url) ||
            (url.Scheme != "http" && url.Scheme != "https") || url.UserInfo.Length != 0 ||
            url.Query.Length != 0 || url.Fragment.Length != 0 || username.Length == 0 || secret.Length == 0)
            throw new ArgumentException("Enter a server URL, username and password.");
        server = new Uri(url.AbsoluteUri.TrimEnd('/') + "/");
        user = Uri.EscapeDataString(username);
        password = Uri.EscapeDataString(secret);
    }

    public Uri Stream(int id, bool hls)
    {
        return new Uri(server, "live/" + user + "/" + password + "/" +
            id.ToString(System.Globalization.CultureInfo.InvariantCulture) + (hls ? ".m3u8" : ".ts"));
    }

    public async Task<List<T>> Fetch<T>(string action, CancellationToken cancellation)
    {
        return await FetchResult<List<T>>(action, cancellation) ?? new List<T>();
    }

    public Task<SeriesDetails> FetchEpisodes(int seriesId, CancellationToken cancellation)
    {
        return FetchResult<SeriesDetails>("get_series_info&series_id=" + seriesId.ToString(CultureInfo.InvariantCulture), cancellation);
    }

    public Task<GuideResponse> FetchGuide(int streamId, CancellationToken cancellation)
    {
        return FetchResult<GuideResponse>("get_short_epg&limit=12&stream_id=" +
            streamId.ToString(CultureInfo.InvariantCulture), cancellation);
    }

    public Uri EpisodeStream(Episode episode)
    {
        long id;
        var extension = episode.container_extension ?? "";
        if (!Int64.TryParse(episode.id, NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0 ||
            !System.Text.RegularExpressions.Regex.IsMatch(extension, @"\A[a-zA-Z0-9]{1,10}\z"))
            throw new InvalidOperationException("This episode has an invalid stream ID or format.");
        return new Uri(server, "series/" + user + "/" + password + "/" + id.ToString(CultureInfo.InvariantCulture) + "." + extension);
    }

    private async Task<T> FetchResult<T>(string action, CancellationToken cancellation)
    {
        var endpoint = new Uri(server, "player_api.php?username=" + user + "&password=" + password + "&action=" + action);
        using (var result = await http.GetAsync(endpoint, cancellation))
        {
            if (!result.IsSuccessStatusCode)
                throw new InvalidOperationException("Provider returned HTTP " + (int)result.StatusCode + ".");
            var json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
            return json.Deserialize<T>(await result.Content.ReadAsStringAsync());
        }
    }

    public void Dispose() { http.Dispose(); }
}

