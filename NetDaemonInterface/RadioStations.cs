using System.Collections.Generic;
using System.Linq;

namespace NetDaemonInterface;

/// <summary>A radio station: the name in the dropdown, the address of the stream and its type for the speaker.</summary>
public sealed record RadioStation(string Name, string Url, string ContentType = "audio/mpeg");

/// <summary>
/// The stations of the dropdown Radio station, in that order: Dutch stations, without presenters.
/// After a change here, run `dotnet run --project Generate`.
/// </summary>
public static class RadioStations
{
    private const string Talpa = "https://playerservices.streamtheworld.com/api/livestream-redirect/";

    /// <summary>The first choice of the Radio button.</summary>
    public static readonly RadioStation Default = new("Sky Radio Non-Stop", Talpa + "SRGSTR24.mp3");

    public static readonly IReadOnlyList<RadioStation> All =
    [
        Default,
        new("Qmusic Non-Stop", "https://stream.qmusic.nl/nonstop/aachigh", "audio/aac"),
        new("538 Non-Stop", Talpa + "TLPSTR09.mp3"),
        new("Joe Non-Stop", "https://stream.joe.nl/nonstop/mp3"),
        new("Radio 10 Non-Stop", Talpa + "TLPSTR15.mp3"),
        new("SLAM! Non-Stop", "https://stream.slam.nl/web10_mp3"),
        new("Sky Radio Christmas", Talpa + "SRGSTR08.mp3"),
    ];

    /// <summary>The station with this name, or the default when it is not (or no longer) in the list.</summary>
    public static RadioStation Find(string? name) => All.FirstOrDefault(x => x.Name == name) ?? Default;
}
