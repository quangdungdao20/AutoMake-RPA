using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface IJobQueue
{
	int PendingCount { get; }

	void Enqueue(JobContext job);

	Task<JobContext> DequeueAsync(CancellationToken ct = default(CancellationToken));

	IReadOnlyList<JobContext> GetPending();

	bool CancelPending(string jobId);
}
