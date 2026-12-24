using System.Collections.Generic;
using System.Linq;

namespace NetDaemonInterface.Buttons;

/// <summary>A button device in Home Assistant. The generated code in ButtonsGenerated.cs creates these.</summary>
public sealed record ButtonDevice(string DeviceId, string Name)
{
    public override string ToString() => Name;
}

/// <summary>A Home Assistant area with buttons. Each area gets a generated subclass in ButtonsGenerated.cs.</summary>
public abstract class ButtonArea(string id, string name)
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    public IReadOnlyList<ButtonDevice> Buttons { get; protected init; } = [];

    public bool Contains(ButtonDevice button) => Buttons.Contains(button);

    public override string ToString() => Name;
}
