namespace SmartHomeAutomation.Inventory.Contracts.CustomFields;

public sealed record CustomFieldDto(Guid Id, string Name, CustomFieldType Type);
