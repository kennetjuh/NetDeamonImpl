using Microsoft.Extensions.Options;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using System.Collections.Generic;
using System.Linq;

namespace NetDaemonImpl.Modules.Notify
{
    public class NotifyActions
    {
        private readonly Entities Entities;
        private readonly Services Services;
        public Dictionary<NotifyActionEnum, NotifyAction> Actions { get; set; }

        public NotifyActions(IHaContext haContext, INotify notify, IThinginoClient thinginoClient, IOptions<ThinginoSettings> options, IOptions<FrigateSettings> frigateOptions)
        {
            Entities = new Entities(haContext);
            Services = new Services(haContext);
            var settings = options?.Value ?? new ThinginoSettings();

            var actions = new List<NotifyAction>()
            {
                new NotifyAction(NotifyActionEnum.RefreshHouseState, "Vernieuwen"),
                new NotifyAction(NotifyActionEnum.UriDashboard, "Dashboard", "/dashboard-homecontrol/home"),
                new NotifyAction(NotifyActionEnum.AlarmDisarm, "Uitzetten"),
                new NotifyAction(NotifyActionEnum.UriAlarmDashboard, "Dashboard", "/dashboard-alarm/alarm"),
                new NotifyAction(NotifyActionEnum.HeatingAway, "Afwezig"),
                new NotifyAction(NotifyActionEnum.Heating17, "17°"),
                new NotifyAction(NotifyActionEnum.Heating18, "18°"),
                new NotifyAction(NotifyActionEnum.HeatingVakantie, "Vakantie"),
                new NotifyAction(NotifyActionEnum.HeatingKidsWeek, "Kids week"),
                new NotifyAction(NotifyActionEnum.HeatingKantoorWeek, "Kantoor week"),
                new NotifyAction(NotifyActionEnum.WasteDone, "Gedaan"),
                new NotifyAction(NotifyActionEnum.AnswerCall, "Opnemen", async ()=>await thinginoClient.AnswerDeurbelAsync(settings?.Voordeur!)),
            };
            var voordeurUrl = frigateOptions.Value.VoordeurUrl;
            if (!string.IsNullOrWhiteSpace(voordeurUrl))
            {
                actions.Add(new NotifyAction(NotifyActionEnum.UriDeurbel, "Camera", voordeurUrl));
                // The Frigate home page: the same site as the doorbell camera link
                if (Uri.TryCreate(voordeurUrl, UriKind.Absolute, out var uri))
                {
                    actions.Add(new NotifyAction(NotifyActionEnum.UriFrigate, "Frigate", uri.GetLeftPart(UriPartial.Authority) + "/"));
                }
            }
            Actions = actions.ToDictionary(x => x.Id, x => x);
        }
    }
}
