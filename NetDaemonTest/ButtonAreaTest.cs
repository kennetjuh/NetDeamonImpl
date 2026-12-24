using System.Linq;
using NetDaemonInterface.Buttons;
using Xunit;

namespace NetDaemonTest;

public class ButtonAreaTest
{
    [Fact]
    public void Contains_OnlyButtonsOfThatArea()
    {
        Assert.True(ButtonAreas.House.Contains(ButtonAreas.House.Voordeur));
        Assert.False(ButtonAreas.House.Contains(ButtonAreas.Keuken.Keuken1));
    }

    [Fact]
    public void All_HasEveryButtonOnce()
    {
        var ids = ButtonAreas.All.SelectMany(a => a.Buttons).Select(b => b.DeviceId).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Contains(ButtonAreas.Woonkamer.Bank.DeviceId, ids);
    }

    [Fact]
    public void ToString_ShowsName()
    {
        Assert.Equal("House", ButtonAreas.House.ToString());
        Assert.Equal("Button House Inkom", ButtonAreas.House.Inkom.ToString());
    }
}
