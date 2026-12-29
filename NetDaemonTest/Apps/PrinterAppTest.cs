using Moq;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Apps;

public class PrinterAppTest : TestBase
{
    private const string Status = "sensor.h3c_h3c_00x00a000000000000_print_status";
    private const string Stage = "sensor.h3c_h3c_00x00a000000000000_print_stage";
    private const string Print = "sensor.h3c_h3c_00x00a000000000000_current_print";
    private const string Hms = "sensor.h3c_h3c_00x00a000000000000_hms_errors";
    private const string Maintenance = "sensor.h3c_h3c_00x00a000000000000_maintenance";
    private const string Elapsed = "sensor.h3c_00x00a000000000000_print_elapsed_time";
    private const string Weight = "sensor.h3c_00x00a000000000000_print_weight";
    private const string House = "input_text.housestate";

    private const string Buffer = "0700_4000_0002_0001";
    private const string BufferHtA = "1800_4000_0002_0001";
    private const string BufferHtB = "1801_4000_0002_0001";
    private const string UsbDrive = "0500_0300_0002_0056";
    private const string Runout = "0700_2000_0002_0001";
    private const string Clog = "0300_8003";

    private readonly List<(string Title, string Message, NotifyPriorityEnum Priority, NotifyTagEnum? Tag)> _messages = [];
    private readonly List<NotifyTagEnum> _cleared = [];

    private void Set(string entity, string state, object? attributes = null) => HaMock.Object.TriggerStateChange(entity, state, attributes);

    private void SetErrors(params string[] codes) =>
        Set(Hms, codes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new { errors = codes.Select(x => new { code = x, severity = "warning", description = $"Text {x}" }).ToArray() });

    private void Wait(double seconds) => Scheduler.AdvanceBy(TimeSpan.FromSeconds(seconds).Ticks);

    private void StartApp(string status = "printing", string house = "Home", params string[] errors)
    {
        ResetAllMocks();
        Scheduler.AdvanceTo(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero).UtcTicks);
        Set(House, house);
        Set(Status, status);
        Set(Stage, "printing");
        Set(Print, "Minecraft+Skeleton+Horse_Skeleton");
        Set(Elapsed, "9.08333333333333");
        Set(Weight, "202.66");
        Set(Maintenance, "ok", new { tasks = new[] { new { name = "Clean Fans (H3C)", due = false } } });
        SetErrors(errors);
        SettingsProviderMock.Setup(x => x.Get(Settings.Printer.ReportErrorsAfter)).Returns(30);
        SettingsProviderMock.Setup(x => x.Get(Settings.Printer.ReportOfflineAfter)).Returns(5);
        NotifyMock.Setup(x => x.NotifyGsmKen(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyPriorityEnum>(), It.IsAny<NotifyTagEnum?>(), null))
            .Callback<string, string, NotifyPriorityEnum, NotifyTagEnum?, List<NotifyActionEnum>?>((title, message, priority, tag, _) =>
                _messages.Add((title, message, priority, tag)));
        NotifyMock.Setup(x => x.Clear(It.IsAny<NotifyTagEnum>())).Callback<NotifyTagEnum>(_cleared.Add);
        Context.GetApp<PrinterApp>();
    }

    [Fact]
    public void Finished_ReportsNameDurationAndWeight_WithoutSound()
    {
        StartApp("idle");
        Set(Status, "preparing");
        Set(Status, "printing");
        Assert.Empty(_messages);

        Set(Status, "finished");

        Assert.Equal([("H3C is klaar", "Minecraft Skeleton Horse Skeleton, 9 u 5 min, 203 g", NotifyPriorityEnum.low, (NotifyTagEnum?)NotifyTagEnum.Printer)], _messages);
    }

    [Fact]
    public void Finished_NamesTheMaintenanceThatIsDue()
    {
        StartApp();
        Set(Elapsed, "0.466666666666667");
        Set(Maintenance, "overdue", new
        {
            tasks = new[]
            {
                new { name = "Clean Build Plate", due = true },
                new { name = "Clean Fans (H3C)", due = false },
                new { name = "Clean Hotends (H3C)", due = true },
            },
        });

        Set(Status, "finished");

        Assert.Equal("Minecraft Skeleton Horse Skeleton, 28 min, 203 g\nOnderhoud nodig: Clean Build Plate, Clean Hotends", _messages.Single().Message);
    }

    [Fact]
    public void Finished_LeavesOutWhatIsUnknown()
    {
        StartApp();
        Set(Elapsed, "unavailable");
        Set(Weight, "0");
        Set(Maintenance, "unavailable");

        Set(Status, "finished");

        Assert.Equal("Minecraft Skeleton Horse Skeleton", _messages.Single().Message);
    }

    [Fact]
    public void Finished_TurnedOff_NoMessage()
    {
        StartApp();
        SetToggle(Settings.Printer.ReportFinished, false);

        Set(Status, "finished");

        Assert.Empty(_messages);
    }

    [Theory]
    [InlineData("finished")]
    [InlineData("failed")]
    [InlineData("idle")]
    public void NotPrinting_NothingIsReported(string last)
    {
        StartApp("finished");

        Set(Status, "offline");
        Wait(3600);
        Set(Status, last);
        SetErrors(Runout);
        Wait(3600);

        Assert.Empty(_messages);
    }

    [Fact]
    public void Paused_ReportsTheReason_AndClearsAtResume()
    {
        StartApp();

        Set(Stage, "paused_filament_runout");
        Set(Status, "paused");
        Wait(29);
        Assert.Empty(_messages);
        Wait(1);

        Assert.Equal([("H3C wacht op jou", "Minecraft Skeleton Horse Skeleton\nHet filament is op", NotifyPriorityEnum.high, (NotifyTagEnum?)NotifyTagEnum.Printer)], _messages);
        Assert.Empty(_cleared);
        Set(Status, "printing");
        Assert.Equal([NotifyTagEnum.Printer], _cleared);
    }

    [Fact]
    public void Paused_ShorterThanTheDelay_NoMessage()
    {
        StartApp();

        Set(Status, "paused");
        Wait(20);
        Set(Status, "printing");
        Wait(60);

        Assert.Empty(_messages);
        Assert.Empty(_cleared);
    }

    [Fact]
    public void Paused_ConnectionLostForAMoment_IsReportedOnce()
    {
        StartApp();

        Set(Status, "paused");
        Wait(60);
        Set(Status, "unavailable");
        Wait(10);
        Set(Status, "paused");
        Wait(60);

        Assert.Single(_messages);
        Assert.Empty(_cleared);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paused_WithAnError_GivesOneMessage(bool errorFirst)
    {
        StartApp();

        if (errorFirst)
        {
            SetErrors(Clog);
            Wait(1);
            Set(Status, "paused");
        }
        else
        {
            Set(Status, "paused");
            Wait(1);
            SetErrors(Clog);
        }
        Wait(120);

        Assert.Equal($"Minecraft Skeleton Horse Skeleton\nText {Clog}", _messages.Single().Message);
        Assert.Equal("H3C wacht op jou", _messages.Single().Title);
    }

    [Fact]
    public void Paused_BeforeTheStartOfTheApp_IsNotReportedAgain_ButIsCleared()
    {
        StartApp("paused");
        Wait(120);
        Assert.Empty(_messages);

        Set(Status, "printing");
        Assert.Equal([NotifyTagEnum.Printer], _cleared);
        Set(Status, "finished");
        Assert.Equal("H3C is klaar", _messages.Single().Title);
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("idle")]
    public void Failed_IsReportedOnce(string status)
    {
        StartApp();

        Set(Status, status);
        Set(Print, "Next");
        Wait(10);
        Set(Status, "idle");
        Wait(60);

        Assert.Equal([("H3C is gestopt", "Minecraft Skeleton Horse Skeleton\nMislukt of met de hand gestopt", NotifyPriorityEnum.high, (NotifyTagEnum?)NotifyTagEnum.Printer)], _messages);
    }

    [Fact]
    public void Failed_NamesTheErrorThatComesJustAfterIt_AndNotTheKnownOnes()
    {
        StartApp();

        Set(Status, "failed");
        Wait(5);
        SetErrors(Buffer, BufferHtA, BufferHtB, Clog, UsbDrive);
        Wait(120);

        Assert.Equal($"Minecraft Skeleton Horse Skeleton\nText {Clog}", _messages.Single().Message);
    }

    [Fact]
    public void Error_IsReportedAfterTheDelay_AndClearedWhenSolved()
    {
        StartApp();

        SetErrors(Buffer, Runout);
        Wait(29);
        Assert.Empty(_messages);
        Wait(1);
        Assert.Equal([("H3C", $"Text {Runout}", NotifyPriorityEnum.high, (NotifyTagEnum?)NotifyTagEnum.PrinterError)], _messages);

        Set(Hms, "unavailable");
        Assert.Empty(_cleared);
        SetErrors(Buffer);
        Assert.Equal([NotifyTagEnum.PrinterError], _cleared);
    }

    [Fact]
    public void Error_SolvedWithinTheDelay_NoMessage()
    {
        StartApp();

        SetErrors(Runout);
        Wait(20);
        SetErrors();
        Wait(60);

        Assert.Empty(_messages);
        Assert.Empty(_cleared);
    }

    [Fact]
    public void Error_OtherOneWithTheSameNumberOfErrors_IsReported()
    {
        StartApp();

        SetErrors(Runout);
        Wait(30);
        SetErrors(Clog);
        Wait(30);

        Assert.Equal([$"Text {Runout}", $"Text {Clog}"], _messages.Select(x => x.Message));
    }

    [Fact]
    public void Error_ComesBack_IsReportedAtMostOncePerHour()
    {
        StartApp();

        SetErrors(Runout);
        Wait(30);
        SetErrors();
        SetErrors(Runout);
        Wait(3500);
        Assert.Single(_messages);

        SetErrors();
        Wait(90);
        SetErrors(Runout);
        Wait(30);
        Assert.Equal(2, _messages.Count);
    }

    [Fact]
    public void Error_WithoutDescription_ShowsTheCode()
    {
        StartApp();

        Set(Hms, "1", new { errors = new[] { new { code = Runout } } });
        Wait(30);

        Assert.Equal($"Fout {Runout}", _messages.Single().Message);
    }

    [Fact]
    public void KnownErrors_AreNeverReported()
    {
        StartApp();

        SetErrors(Buffer, UsbDrive);
        Wait(3600);

        Assert.Empty(_messages);
    }

    [Fact]
    public void Error_FromBeforeTheStartOfTheApp_IsNotReportedAgain_ButIsCleared()
    {
        StartApp("printing", "Home", Runout);

        SetErrors(Runout, Buffer);
        Wait(120);
        Assert.Empty(_messages);
        SetErrors(Buffer);

        Assert.Equal([NotifyTagEnum.PrinterError], _cleared);
    }

    [Fact]
    public void Error_ThatIsAlreadyThereWhenAPrintStarts_IsReported()
    {
        StartApp("idle", "Home", Runout);

        Set(Status, "printing");
        Wait(30);

        Assert.Equal($"Text {Runout}", _messages.Single().Message);
    }

    [Fact]
    public void Error_PendingWhenThePrintFinishes_NoMessage()
    {
        StartApp();

        SetErrors(Runout);
        Wait(10);
        Set(Status, "finished");
        Wait(60);

        Assert.Equal("H3C is klaar", _messages.Single().Title);
    }

    [Fact]
    public void Offline_DuringAPrint_IsReportedAfterFiveMinutes_AndClearedWhenBack()
    {
        StartApp();

        Set(Status, "offline");
        Wait(200);
        Set(Status, "unavailable");
        Wait(99);
        Assert.Empty(_messages);
        Wait(1);
        Assert.Equal([("H3C", "Geen verbinding tijdens de print", NotifyPriorityEnum.high, (NotifyTagEnum?)NotifyTagEnum.PrinterOffline)], _messages);

        Set(Status, "printing");
        Assert.Equal([NotifyTagEnum.PrinterOffline], _cleared);
    }

    [Fact]
    public void Offline_ShortInterruption_NoMessage_AndTheEndIsStillReported()
    {
        StartApp();

        Set(Status, "unavailable");
        Wait(60);
        Set(Status, "finished");
        Wait(3600);

        Assert.Equal("H3C is klaar", _messages.Single().Title);
        Assert.Empty(_cleared);
    }

    [Fact]
    public void Sleeping_NothingMakesASound()
    {
        StartApp("printing", "Sleeping");

        SetErrors(Runout);
        Wait(30);
        Set(Status, "paused");
        Wait(30);
        Set(Status, "offline");
        Wait(300);
        Set(Status, "failed");
        Wait(10);

        Assert.Equal([NotifyTagEnum.PrinterError, NotifyTagEnum.Printer, NotifyTagEnum.PrinterOffline, NotifyTagEnum.Printer], _messages.Select(x => x.Tag!.Value));
        Assert.All(_messages, x => Assert.Equal(NotifyPriorityEnum.low, x.Priority));
    }
}
