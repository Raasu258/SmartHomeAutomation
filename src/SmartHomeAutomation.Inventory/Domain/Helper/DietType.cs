namespace SmartHomeAutomation.Inventory.Domain.Helper;

// Bewusst aufsteigend sortiert: je höher, desto strenger.
// Ein Rezept ist damit so streng wie seine "schwächste" Zutat (Minimum aller Zutaten).
public enum DietType
{
    Omnivore = 0,     // enthält Fleisch
    Pescetarian = 1,  // Fisch, aber kein Fleisch
    Vegetarian = 2,   // kein Fleisch/Fisch, aber z. B. Ei, Milch, Honig
    Vegan = 3         // keine tierischen Produkte
}
