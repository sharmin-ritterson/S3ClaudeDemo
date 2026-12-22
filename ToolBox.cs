using System.Text.Json;

namespace S3ClaudeDemo;

// The tools Claude may use: the menu (what Claude sees) and the kitchen (what our code does)
public class ToolBox
{
    private readonly S3Library library;
    private const long MaxBytes = 8 * 1024 * 1024;   // 8 MB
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
        },
        new
        {
            name = "read_document",
            description = "This tool reads one PDF document from the S3 library. It needs the exact document name as input. Use it after list_documents, so the name is exact. Very big documents are refused.",
            input_schema = new
            {
                type = "object",
                properties = new
                {
                    document_name = new { type = "string", description = "The exact document name from list_documents, for example mount-st-helens-1980-eruption-to-2000-fs036-00.pdf" }
                },
                required = new[] { "document_name" }
            }
        }

    };

    // The kitchen: runs the tool that Claude asked for and returns the result as text
    public async Task<object> RunAsync(string? name, JsonElement input)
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
        if (name == "read_document")
        {
            string documentName = input.GetProperty("document_name").GetString() ?? "";
            return await ReadDocumentAsync(documentName);
        }
        return "Unknown tool.";
    }

    private async Task<object> ReadDocumentAsync(string documentName)
    {
        // Guard 1: PDF only
        if (!documentName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("[Guard] Refused: not a PDF document.");
            return "Only PDF documents can be read.";
        }

        // Guard 2: the name must be in the library list (allowlist)
        List<LibraryDocument> documents = await library.ListAsync();
        LibraryDocument? document = documents.FirstOrDefault(d => d.Name == documentName);
        if (document == null)
        {
            Console.WriteLine("[Guard] Refused: not in the library list.");
            return "This document is not in the library. Use list_documents to get the exact names.";

        }
        // Guard 3: size limit
        if (document.Bytes > MaxBytes)
        {
            Console.WriteLine("[Guard] Refused: More than 8 MB size is not allowed as it is too big to read and expensive for me.");
            return "This document is in the library but it is too big, so will cost more; therefore, please try a smaller document.";
        }

        byte[] bytes = await library.ReadAsync(document.Name);
        Console.WriteLine($"[Tool] read_document: {bytes.Length} bytes read from S3.");

        // Give the PDF to Claude as a document block (base64, like in Step 3)
        return new object[]
        {
            new
            {
                type = "document",
                source = new
                {
                    type = "base64",
                    media_type = "application/pdf",
                    data = Convert.ToBase64String(bytes)
                },
                title = documentName
            }
        };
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