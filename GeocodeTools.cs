using System.Text.Json;

namespace S3ClaudeDemo;

// What my app gives back: only the 3 things the page needs
public class GeocodeResult
{
    public string MatchedAddress { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string State { get; set; } = "";
}

public static class GeocodeTools
{
    // One HttpClient for the whole app, with a 15 second limit
    private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

    // Address in -> location out. Returns null when the Census finds no match.
    public static async Task<GeocodeResult?> FindAsync(string address)
    {
        // EscapeDataString makes the address safe for a URL (space -> %20, comma -> %2C)
        string url = "https://geocoding.geo.census.gov/geocoder/locations/onelineaddress"
            + "?address=" + Uri.EscapeDataString(address)
            + "&benchmark=Public_AR_Current"
            + "&format=json";

        string json = await client.GetStringAsync(url);

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement matches = doc.RootElement.GetProperty("result").GetProperty("addressMatches");

        if (matches.GetArrayLength() == 0)
            return null;

        JsonElement first = matches[0];
        JsonElement coordinates = first.GetProperty("coordinates");
        JsonElement addressComponents = first.GetProperty("addressComponents");
        return new GeocodeResult
        {
            MatchedAddress = first.GetProperty("matchedAddress").GetString() ?? "",
            Latitude = coordinates.GetProperty("y").GetDouble(),    // y = north-south
            Longitude = coordinates.GetProperty("x").GetDouble(),    // x = west-east
            State = addressComponents.GetProperty("state").GetString()   ?? ""
        };
    }
}