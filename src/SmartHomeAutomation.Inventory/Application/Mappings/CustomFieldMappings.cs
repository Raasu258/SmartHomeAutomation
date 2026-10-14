using SmartHomeAutomation.Inventory.Contracts.CustomFields;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class CustomFieldMappings
{
    public static CustomFieldDto ToDto(this CustomField field) =>
        new(field.Id, field.Name, field.Type);

    public static CustomFieldValueDto ToDto(this CustomFieldValue value) =>
        new(value.CustomFieldId, value.Value);
}
