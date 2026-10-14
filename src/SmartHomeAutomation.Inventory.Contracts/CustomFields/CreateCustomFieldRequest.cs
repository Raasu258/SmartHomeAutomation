namespace SmartHomeAutomation.Inventory.Contracts.CustomFields;

public sealed record CreateCustomFieldRequest(string Name, CustomFieldType Type);
