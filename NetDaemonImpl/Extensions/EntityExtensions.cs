using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NetDaemonImpl.Extensions
{
    public static class EntityExtensions
    {
        //public static void MyTurnOn(this ILightEntityCore target, long? transition = null, IReadOnlyCollection<int>? rgbColor = null, object? colorTempKelvin = null, long? brightnessPct = null, long? brightnessStepPct = null, object? effect = null, long? brightness = null, List<double>? xyColor = null, string? colorName = null)
        //{
        //    target.CallService("turn_on", new MyLightTurnOnParameters { Transition = transition, RgbColor = rgbColor, ColorTempKelvin = colorTempKelvin, BrightnessPct = brightnessPct, BrightnessStepPct = brightnessStepPct, Effect = effect, Brightness= brightness, XyColor = xyColor, ColorName = colorName });
        //}
        //public partial record MyLightTurnOnParameters : LightTurnOnParameters
        //{
        //    ///<summary> eg: [255, 100, 100, 50]</summary>
        //    [JsonPropertyName("rgbw_color")]
        //    public object? RgbwColor { get; init; }

        //    ///<summary> eg: [255, 100, 100, 50, 70]</summary>
        //    [JsonPropertyName("rgbww_color")]
        //    public object? RgbwwColor { get; init; }

        //    [JsonPropertyName("color_name")]
        //    public object? ColorName { get; init; }

        //    ///<summary> eg: [300, 70]</summary>
        //    [JsonPropertyName("hs_color")]
        //    public object? HsColor { get; init; }

        //    ///<summary> eg: [0.52, 0.43]</summary>
        //    [JsonPropertyName("xy_color")]
        //    public object? XyColor { get; init; }

        //    [JsonPropertyName("brightness")]
        //    public long? Brightness { get; init; }

        //    [JsonPropertyName("brightness_step")]
        //    public long? BrightnessStep { get; init; }

        //    [JsonPropertyName("white")]
        //    public object? White { get; init; }

        //    ///<summary> eg: relax</summary>
        //    [JsonPropertyName("profile")]
        //    public string? Profile { get; init; }

        //    [JsonPropertyName("flash")]
        //    public object? Flash { get; init; }
        //}

        public static bool IsOn(this LightEntity x)
        {
            return x.State == "on";
        }

        public static bool IsOff(this LightEntity x)
        {
            return x.State == "off";
        }

        public static bool IsOn(this SwitchEntity x)
        {
            return x.State == "on";
        }

        public static bool IsOff(this SwitchEntity x)
        {
            return x.State == "off";
        }

        public static bool IsOn(this InputBooleanEntity x)
        {
            return x.State == "on";
        }

        public static bool IsOff(this InputBooleanEntity x)
        {
            return x.State == "off";
        }

        /// <summary>Plays a radio station. The volume does not change.</summary>
        public static void PlayRadio(this MediaPlayerEntity target, RadioStation station)
        {
            target.PlayMedia(new MediaPlayerPlayMediaParameters
            {
                Media = new { media_content_id = station.Url, media_content_type = station.ContentType },
            });
        }

        public static void SetDatetime(this InputDatetimeEntity target, string? date = null, string? time = null, string? datetime = null, long? timestamp = null)
        {
            target.CallService("set_datetime", new MyInputDatetimeSetDatetimeParameters { Date = date, Time = time, Datetime = datetime, Timestamp = timestamp });
        }
    }

    public partial record MyInputDatetimeSetDatetimeParameters
    {
        ///<summary>The target date. eg: &quot;2019-04-20&quot;</summary>
        [JsonPropertyName("date")]
        public string? Date { get; init; }

        ///<summary>The target time. eg: &quot;05:04:20&quot;</summary>
        [JsonPropertyName("time")]
        public string? Time { get; init; }

        ///<summary>The target date &amp; time. eg: &quot;2019-04-20 05:04:20&quot;</summary>
        [JsonPropertyName("datetime")]
        public string? Datetime { get; init; }

        ///<summary>The target date &amp; time, expressed by a UNIX timestamp.</summary>
        [JsonPropertyName("timestamp")]
        public long? Timestamp { get; init; }
    }
}
