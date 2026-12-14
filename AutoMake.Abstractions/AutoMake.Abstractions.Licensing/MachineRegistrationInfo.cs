using System;

namespace AutoMake.Abstractions.Licensing;

public record MachineRegistrationInfo
{
	public string MachineId { get; set; } = string.Empty;

	public string PcName { get; set; } = string.Empty;

	public string IpAddress { get; set; } = string.Empty;

	public string MacAddress { get; set; } = string.Empty;

	public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}
