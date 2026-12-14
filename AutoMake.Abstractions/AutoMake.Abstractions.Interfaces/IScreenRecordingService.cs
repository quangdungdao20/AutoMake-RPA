using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Abstractions.Interfaces;

public interface IScreenRecordingService
{
	Task<string> StartAsync(string jobId, string startStepId, string savePath, int framesPerSecond, int? durationSeconds, int? stepCount, int? captureX, int? captureY, int? captureWidth, int? captureHeight, CancellationToken ct = default(CancellationToken));

	Task NotifyStepCompletedAsync(string jobId, string stepId);

	Task StopAsync(string jobId);
}
