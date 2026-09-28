namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

// Beim Anlegen haben Zutaten noch keine Id. Deshalb wird über die Position (0-basiert)
// in der Ingredients-Liste desselben Requests referenziert.
public sealed record StepIngredientInput(int IngredientIndex, decimal Amount);
