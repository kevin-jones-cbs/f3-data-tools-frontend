using System.Net.Http.Json;
using System.Text.Json;
using F3Core;

namespace F3Wasm.Helpers;

public sealed class FaceMatch
{
    public double[] Box { get; set; } = [];
    public string Crop { get; set; } = "";
    public string Numbers { get; set; } = "";
    public string? Name { get; set; }
    public List<string> Guesses { get; set; } = [];

    // Who the Q says this is. Null until settled.
    public Pax? Pax { get; set; }
    public bool NotPax { get; set; }
    public bool Settled => Pax != null || NotPax;
}

public sealed record FaceMatches(double Width, double Height, List<FaceMatch> Faces);

/// <summary>PNGs in base64, or null when there is none.</summary>
public sealed record SavedLogos(string? Region, string? Site);

/// <summary>Message is always safe to show.</summary>
public sealed class FacesException(string message, bool badPasscode = false) : Exception(message)
{
    public bool BadPasscode { get; } = badPasscode;
}

/// <summary>Talks to the Python face service (backend repo, faces/).</summary>
public sealed class FacesClient(HttpClient http)
{
    private const string Unavailable = "Face matching isn't available right now. Try again, or enter the names instead.";

    // Kids' faces are never saved. The face service enforces this too.
    public static bool IsKid(string name) => name.Contains("(2.0)") || name.Contains("(<18)");

    public Task CheckAsync(string region, string passcode) =>
        CallAsync<JsonElement>(new { action = "check", region, passcode });

    public Task<FaceMatches> MatchAsync(string region, string passcode, string image) =>
        CallAsync<FaceMatches>(new { action = "match", region, passcode, image });

    public Task SaveAsync(string region, string passcode, IEnumerable<FaceMatch> faces) =>
        CallAsync<JsonElement>(new
        {
            action = "save", region, passcode,
            faces = faces.Where(f => f.Pax != null && !IsKid(f.Pax.Name)).Select(f => new { name = f.Pax!.Name, numbers = f.Numbers })
        });

    public Task OptOutAsync(string region, string name) =>
        CallAsync<JsonElement>(new { action = "optOut", region, name });

    public Task OptInAsync(string region, string passcode, string name) =>
        CallAsync<JsonElement>(new { action = "optIn", region, passcode, name });

    public Task<SavedLogos> LogosAsync(string region, string passcode, string site) =>
        CallAsync<SavedLogos>(new { action = "logos", region, passcode, site }, "We couldn't load the logos.");

    // An empty site means the whole region. No image removes the logo.
    public Task SaveLogoAsync(string region, string passcode, string site, string? image) =>
        CallAsync<JsonElement>(new { action = "saveLogo", region, passcode, site, image }, "We couldn't save that logo. Please try again.");

    private async Task<T> CallAsync<T>(object body, string unavailable = Unavailable)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("", body);
            if (response.IsSuccessStatusCode)
                return (await response.Content.ReadFromJsonAsync<T>())!;
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                throw new FacesException("That passcode is not right.", badPasscode: true);
            throw new FacesException(response.StatusCode == System.Net.HttpStatusCode.NotFound
                ? "Photo attendance is not set up for this region yet." : unavailable);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            throw new FacesException(unavailable);
        }
    }
}
