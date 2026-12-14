using System;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Abstractions.Interfaces;

public interface IHttpProcessingPopup : IDisposable
{
	void ReportResult(int statusCode, bool isSuccess, long elapsedMs, string? message = null);

	Task WaitForCompletionAsync(int delayAfterMs, CancellationToken ct = default(CancellationToken));

	void NotifyStreaming()
	{
	}
}
