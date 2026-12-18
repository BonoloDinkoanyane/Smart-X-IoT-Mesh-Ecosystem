namespace SmartX.Api.Models;

// a registered sensor and any other related data
public class SensorProfile
{
    public string DeviceId { get; init; } = string.Empty;   // MAC address or unique node ID
    public string Location { get; init; } = string.Empty;  
    public SensorCategory Category { get; init; }
    public List<string> AttachmentPaths { get; init; } = new();
}
