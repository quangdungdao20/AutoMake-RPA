using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface IDetectionEngine
{
	Task<DetectionResult> FindElementAsync(DetectionTarget target, int timeoutMs = 5000, CancellationToken ct = default(CancellationToken));

	Task<bool> ExistsAsync(DetectionTarget target, CancellationToken ct = default(CancellationToken));

	Task<string?> ExtractTextAsync(DetectionTarget target, CancellationToken ct = default(CancellationToken));
}
