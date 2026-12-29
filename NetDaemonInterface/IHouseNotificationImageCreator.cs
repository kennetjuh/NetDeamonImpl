using System;

namespace NetDaemonInterface
{
    /// <summary>Which column of the picture a value goes in.</summary>
    public enum ImageSide { Left, Right }

    /// <summary>
    /// The picture in the house state notification: a phone-sized status card (1024x512).
    /// No coordinates: the order of the calls is the order on the picture.
    /// - Status: a label with icon in the top row, shown only while its condition is true.
    ///   Labels that do not fit in the row are left out.
    /// - Value: a row with icon, value and an optional note, in the left or right column.
    ///   Icons, values and notes are aligned in columns.
    ///   With valueIcon the value is an icon as long as that gives one, and the text otherwise.
    /// - Footer: small text at the bottom left; several footers are joined. The time of the picture is shown at the bottom right.
    /// Bright or dim: status labels and values with live: true are bright. Use live: true only for what sends
    /// a new notification when it changes; everything else is a snapshot and is drawn dim, like the footer.
    /// A value that returns null is shown as a dash; a footer or note that returns an empty text is left out.
    /// </summary>
    public interface IHouseNotificationImageCreator
    {
        /// <summary>Removes the whole configuration. Call it before configuring: the picture stays when the apps are loaded again, for example after a Home Assistant restart.</summary>
        void Clear();
        void Status(byte[] icon, string label, Func<bool> condition, bool highlight = false);
        void Value(ImageSide side, byte[] icon, Func<string?> value, Func<string?>? note = null, bool live = false, Func<byte[]?>? valueIcon = null);
        void Footer(Func<string?> text);
        void CreateImage();
        string GetImagePath();
    }
}
