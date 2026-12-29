using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using System.Text.Json;
using Xunit;

namespace NetDaemonTest.Apps;

public class RadioAppTest : TestBase
{
    private const string Woonkamer = "media_player.woonkamer";
    private const string Keuken = "media_player.keuken";

    private readonly Subject<string> _stationChanges = new();
    private readonly List<(string Url, string Type)> _played = [];
    private string _station = "Joe Non-Stop";

    /// <summary>Strict mock: any other call, such as a volume change, fails the test.</summary>
    private RadioApp Start()
    {
        ResetAllMocks();
        SettingsProviderMock.Setup(x => x.Changes(Settings.Radio.Station)).Returns(_stationChanges);
        SettingsProviderMock.Setup(x => x.Get(Settings.Radio.Station)).Returns(() => _station);
        HaMock.Setup(x => x.CallService("media_player", "play_media", It.IsAny<ServiceTarget>(), It.IsAny<object>()))
            .Callback<string, string, ServiceTarget?, object?>((_, _, target, data) =>
            {
                Assert.Equal("media_player.speakers", target!.EntityIds!.Single());
                var media = JsonSerializer.SerializeToElement(data).GetProperty("media");
                _played.Add((media.GetProperty("media_content_id").GetString()!, media.GetProperty("media_content_type").GetString()!));
            });
        return Context.GetApp<RadioApp>();
    }

    private void Set(string player, string state) => HaMock.Object.TriggerStateChange(player, state);

    private void Send(string eventType) => HaMock.TriggerEvent(new Event { EventType = eventType });

    [Fact]
    public void RadioButton_PlaysTheChosenStation()
    {
        Start();
        Assert.Empty(_played);

        Send("radio_play");
        _station = "Qmusic Non-Stop";
        Send("radio_play");

        Assert.Equal([("https://stream.joe.nl/nonstop/mp3", "audio/mpeg"), ("https://stream.qmusic.nl/nonstop/aachigh", "audio/aac")], _played);
    }

    [Fact]
    public void OtherEvent_NothingPlays()
    {
        Start();

        Send("timer.finished");

        Assert.Empty(_played);
    }

    [Theory]
    [InlineData("playing", "idle")]
    [InlineData("idle", "playing")]
    [InlineData("buffering", "off")]
    public void OtherStation_WhileASpeakerPlays_StartsAtOnce(string woonkamer, string keuken)
    {
        Start();
        Set(Woonkamer, woonkamer);
        Set(Keuken, keuken);

        _stationChanges.OnNext("SLAM! Non-Stop");

        Assert.Equal("https://stream.slam.nl/web10_mp3", Assert.Single(_played).Url);
    }

    [Theory]
    [InlineData("idle")]
    [InlineData("off")]
    [InlineData("paused")]
    [InlineData("unavailable")]
    public void OtherStation_WhileSilent_OnlyKept(string state)
    {
        Start();
        Set(Woonkamer, state);
        Set(Keuken, state);

        _stationChanges.OnNext("SLAM! Non-Stop");

        Assert.Empty(_played);
    }

    [Fact]
    public void UnknownStation_PlaysTheDefault()
    {
        _station = "Gone";
        Start();

        Send("radio_play");

        Assert.Equal(RadioStations.Default.Url, Assert.Single(_played).Url);
    }

    [Fact]
    public void Dispose_NoLongerReacts()
    {
        var app = Start();
        Set(Woonkamer, "playing");

        app.Dispose();
        Send("radio_play");
        _stationChanges.OnNext("SLAM! Non-Stop");

        Assert.Empty(_played);
    }

    [Fact]
    public void Stations_UniqueAndInTheDropdown()
    {
        Assert.Equal(RadioStations.All.Count, RadioStations.All.Select(x => x.Name).Distinct().Count());
        Assert.Equal(RadioStations.All.Count, RadioStations.All.Select(x => x.Url).Distinct().Count());
        Assert.Equal(RadioStations.All.Select(x => x.Name), Settings.Radio.Station.Options);
        Assert.Contains(Settings.Radio.Station.Default, Settings.Radio.Station.Options);
        Assert.Equal("input_select.radio_station", Settings.Radio.Station.EntityId);
        Assert.All(RadioStations.All, x => Assert.Equal(x, RadioStations.Find(x.Name)));
    }
}
