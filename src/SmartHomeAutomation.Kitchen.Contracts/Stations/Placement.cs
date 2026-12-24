namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Wo etwas steht und wie groß es ist, in Metern. X = rechts, Y = Höhe der Unterkante über dem Boden, Z = nach vorne.
// X und Z meinen die Mitte. Rotation in Grad um die senkrechte Achse.
public sealed record Placement(double X, double Y, double Z, int Rotation, double Width, double Height, double Depth);
