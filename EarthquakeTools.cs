using System.Globalization;
using System.Text.Json;
using System.Net.Sockets;
namespace S3ClaudeDemo;

// One earthquake, cleaned up for the page
public class Earthquake
{
    public double Magnitude { get; set; }
    public string Place { get; set; } = "";
    public string Time { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Url { get; set; } = "";
    public double DepthKm { get; set; }
    public double DepthMiles { get; set; }
}

public static class EarthquakeTools
{
    // Use only IPv4: the IPv6 connection to USGS often fails from my network
    private static readonly HttpClient client = new HttpClient(new SocketsHttpHandler
    {
        ConnectCallback = async (context, token) =>
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(context.DnsEndPoint, token);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    })
    { Timeout = TimeSpan.FromSeconds(15) };

    // How many times we call USGS before we give up
    private const int MaxTries = 4;

    // Location in -> list of earthquakes near it (last 30 days, within 100 km)
    public static async Task<List<Earthquake>> FindNearAsync(double latitude, double longitude)
    {
        string startDate = DateTime.UtcNow.AddDays(-30).ToString("yyyy-MM-dd");

        // InvariantCulture: always write numbers with a dot, like 47.6
        string url = "https://earthquake.usgs.gov/fdsnws/event/1/query"
            + "?format=geojson"
            + "&latitude=" + latitude.ToString(CultureInfo.InvariantCulture)
            + "&longitude=" + longitude.ToString(CultureInfo.InvariantCulture)
            + "&maxradiuskm=100"
            + "&starttime=" + startDate
            + "&minmagnitude=1.5"
            + "&eventtype=earthquake"
            + "&orderby=time"
            + "&limit=20";

        string json = await GetWithRetryAsync(url);

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement features = doc.RootElement.GetProperty("features");

        List<Earthquake> list = new List<Earthquake>();

        foreach (JsonElement feature in features.EnumerateArray())
        {
            JsonElement properties = feature.GetProperty("properties");
            JsonElement coordinates = feature.GetProperty("geometry").GetProperty("coordinates");

            // Unix time (milliseconds) -> a date in Pacific time
            long milliseconds = properties.GetProperty("time").GetInt64();
            DateTimeOffset utcTime = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
            DateTimeOffset pacificTime = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(utcTime, "America/Los_Angeles");

            Earthquake quake = new Earthquake
            {
                Magnitude = Math.Round(properties.GetProperty("mag").GetDouble(), 1),
                Place = properties.GetProperty("place").GetString() ?? "",
                Time = pacificTime.ToString("ddd, MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture) + " Pacific",
                Latitude = coordinates[1].GetDouble(),     // USGS order: [longitude, latitude, depth]
                Longitude = coordinates[0].GetDouble(),
                DepthKm = coordinates[2].GetDouble(),
                DepthMiles = Math.Round(coordinates[2].GetDouble() * 0.621371, 1),
                Url = properties.GetProperty("url").GetString() ?? ""
            };

            list.Add(quake);
        }

        return list;
    }

    // Calls USGS. If the connection fails, waits a moment and tries again (up to MaxTries).
    // This loop cannot run forever: on the last try the catch does not apply,
    // so the exception leaves this method and the endpoint answers 502.
    private static async Task<string> GetWithRetryAsync(string url)
    {
        int attempt = 1;

        while (true)
        {
            try
            {
                return await client.GetStringAsync(url);   // it worked: leave with the JSON text
            }
            catch (HttpRequestException ex) when (attempt < MaxTries && IsTemporary(ex))
            {
                // Wait a little longer each time: 300 ms, 600 ms, 900 ms
                await Task.Delay(300 * attempt);
                attempt++;
            }
        }
    }

    // Temporary = worth trying again.
    // No status code: the connection failed before USGS could answer.
    // 500 and above: USGS itself had a problem.
    // 400 to 499 means OUR request is wrong, so trying again would not help.
    private static bool IsTemporary(HttpRequestException ex)
    {
        return ex.StatusCode == null || (int)ex.StatusCode >= 500;
    }
}
