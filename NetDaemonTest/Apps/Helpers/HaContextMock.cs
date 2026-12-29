using Moq;
using NetDaemon.HassModel.Entities;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using System.Text.Json;
using System.Threading.Tasks;

namespace NetDaemonTest.Apps.Helpers;

public class HaContextMockImpl : IHaContext
{
    public Dictionary<string, EntityState> _entityStates { get; } = new();
    public Subject<StateChange> StateAllChangeSubject { get; } = new();
    public Subject<Event> EventsSubject { get; } = new();

    public IObservable<StateChange> StateAllChanges() => StateAllChangeSubject;

    public EntityState? GetState(string entityId) => _entityStates.TryGetValue(entityId, out var result) ? result : null;

    public IReadOnlyList<Entity> GetAllEntities() => _entityStates.Keys.Select(s => new Entity(this, s)).ToList();

    public virtual void CallService(string domain, string service, ServiceTarget? target = null, object? data = null)
    {
        if (target?.EntityIds is null) return;

        if (service == "turn_on")
        {
            foreach (var entityId in target.EntityIds)
            {
                TriggerStateChange(entityId, "on");
            }
        }
        if (service == "turn_off")
        {
            foreach (var entityId in target.EntityIds)
            {
                TriggerStateChange(entityId, "off");
            }
        }
    }

    public Task<JsonElement?> CallServiceWithResponseAsync(string domain, string service, ServiceTarget? target = null, object? data = null)
    {
        throw new NotSupportedException();
    }

    public Area? GetAreaFromEntityId(string entityId) => null;
    /// <summary>Registrations a test sets, for example with a device and platform. Other entities get a bare registration.</summary>
    public Dictionary<string, EntityRegistration> Registrations { get; } = new();

    public EntityRegistration? GetEntityRegistration(string entityId) =>
        Registrations.TryGetValue(entityId, out var registration) ? registration : new() { Id = entityId };

    public virtual void SendEvent(string eventType, object? data = null)
    { }

    public IObservable<Event> Events => EventsSubject;


    public void TriggerStateChange(string entityId, string newStatevalue, object? attributes = null)
    {
        var newState = new EntityState { State = newStatevalue };
        if (attributes != null)
        {
            newState = newState with { AttributesJson = attributes.AsJsonElement() };
        }

        TriggerStateChange(entityId, newState);
    }

    public void TriggerStateChange(string entityId, EntityState newState)
    {
        var oldState = _entityStates.TryGetValue(entityId, out var current) ? current : null;
        _entityStates[entityId] = newState;
        StateAllChangeSubject.OnNext(new StateChange(new Entity(this, entityId), oldState, newState));
    }
}

public class HaContextMock : Mock<HaContextMockImpl>
{
    public HaContextMock(MockBehavior behaviour)
        : base(behaviour)
    {
        this.CallBase = true;
    }

    public void TriggerStateChange(Entity entity, string newStatevalue, object? attributes = null)
    {
        var newState = new EntityState { State = newStatevalue };
        if (attributes != null)
        {
            newState = newState with { AttributesJson = attributes.AsJsonElement() };
        }

        TriggerStateChange(entity.EntityId, newState);
    }

    public void TriggerStateChange(string entityId, EntityState newState)
    {
        Object.TriggerStateChange(entityId, newState);
    }

    public void VerifyServiceCalled(Entity entity, string domain, string service, object? data = null) =>
        VerifyServiceCalled(entity, domain, service, data, Times.Once());


    public void VerifyServiceCalled(Entity entity, string domain, string service, object? data, Times times)
    {
        Verify(m => m.CallService(domain, service,
            It.Is<ServiceTarget?>(s => s!.EntityIds!.SingleOrDefault() == entity.EntityId),
            data), times);
    }

    public void TriggerEvent(Event @event)
    {
        Object.EventsSubject.OnNext(@event);
    }
}

public static class TestExtensions
{
    public static JsonElement AsJsonElement(this object value)
    {
        var jsonString = JsonSerializer.Serialize(value);
        return JsonSerializer.Deserialize<JsonElement>(jsonString);
    }
}



public static class TestDevices
{
    /// <summary>NetDaemon's Device has only internal constructors; a test needs just its Id.</summary>
    public static Device Create(string id, params (string, string)[] identifiers)
    {
        var device = (Device)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Device));
        typeof(Device).GetProperty(nameof(Device.Id))!.SetValue(device, id);
        typeof(Device).GetProperty(nameof(Device.Identifiers))!.SetValue(device, identifiers);
        return device;
    }
}
