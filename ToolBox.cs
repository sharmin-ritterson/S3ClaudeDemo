using System.Text.Json;

namespace S3ClaudeDemo;

// The tools Claude may use: the menu (what Claude sees) and the kitchen (what our code does)
public class ToolBox
{
    private readonly S3Library library;

    public ToolBox(S3Library library)
    {
        this.library = library;
    }
    // The menu: sent to Claude with every request
    public object[] Definitions { get; } = new object[]
    {
        new
        {
            name = "get_earthquakes",
            description = "This tool finds real earthquakes from USGS near a street address in Washington State. It needs a full address with a house number. It finds earthquakes from the last 30 days, within 100 km of the address, with magnitude 1.5 or more, and gives back the magnitude, place, time and depth of each one. It works for Washington addresses only.",
            input_schema = new
            {
                type = "object",
                properties = new
                {
                    address = new { type = "string", description = "A full street address in Washington State with a house number, for example 600 4th Ave, Seattle, WA 98104" }
                },
                required = new[] { "address" }
            }
        },
         new
        {
            name = "list_documents",
            description = "This tool lists the USGS documents in the S3 library: PDF reports about earthquakes, volcanoes and landslides. It needs no input. For each document it gives back the exact name and the size in bytes. Use it to find the exact name of a document before reading it.",
            input_schema = new
            {
                type = "object",
                properties = new { }
            }
        }

    };

    // The kitchen: runs the tool that Claude asked for and returns the result as text
    public async Task<string> RunAsync(string? name, JsonElement input)
    {
        if (name == "get_earthquakes")
        {
            string address = input.GetProperty("address").GetString() ?? "";
            return await GetEarthquakesAsync(address);
        }
        if (name == "list_documents")
        {
            List<LibraryDocument> documents = await library.ListAsync();
            return JsonSerializer.Serialize(new { count = documents.Count, documents = documents });
        }
        return "Unknown tool.";
    }

    private static async Task<string> GetEarthquakesAsync(string address)
    {
        // 1. Address -> location (US Census Geocoder)
        GeocodeResult? place = await GeocodeTools.FindAsync(address);
        if (place == null)
        {
            Console.WriteLine("[Tool] The Census Geocoder found no match for this address.");
            return "Address not found. A full street address with a house number is needed.";
        }

        // 2. Washington-only guard
        if (place.State != "WA")
        {
            Console.WriteLine("[Guard] Address is outside Washington: " + place.State);
            return "This demo covers Washington State only.";
        }

        // 3. Location -> earthquakes (USGS)
        List<Earthquake> quakes = await EarthquakeTools.FindNearAsync(place.Latitude, place.Longitude);
        return JsonSerializer.Serialize(new { matchedAddress = place.MatchedAddress, count = quakes.Count, earthquakes = quakes });
    }
}