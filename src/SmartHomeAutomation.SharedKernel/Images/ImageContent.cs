namespace SmartHomeAutomation.SharedKernel.Images;

// Was beim Abrufen eines Bildes an den Client geht.
public sealed record ImageContent(byte[] Data, string ContentType);
