using System.Diagnostics.CodeAnalysis;

namespace SmartHomeAutomation.UI.Api;

// Was der User im ImagePicker mit dem Bild gemacht hat. null = nichts geändert.
// Hochgeladen wird erst nach dem Speichern des Produkts/Rezepts: Ein neues hat vorher noch keine Id.
public sealed record ImageChange(byte[]? Data, string? ContentType)
{
    public static ImageChange Remove { get; } = new(null, null);

    public static ImageChange Upload(byte[] data, string contentType) => new(data, contentType);

    [MemberNotNullWhen(false, nameof(Data), nameof(ContentType))]
    public bool IsRemove => Data is null;
}
