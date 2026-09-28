namespace SmartHomeAutomation.Kitchen.Application.Helper;

public sealed class ResponseWrapper
{
    public bool Success { get; set; }
    public required string Message { get; set; }
    public string? Description { get; set; }
    
}