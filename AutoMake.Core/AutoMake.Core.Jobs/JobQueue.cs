using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Jobs;

public class JobQueue : IJobQueue
{
	private readonly SemaphoreSlim _available = new SemaphoreSlim(0);

	private readonly List<JobContext> _pending = new List<JobContext>();

	private readonly object _lock = new object();

	public int PendingCount
	{
		get
		{
			lock (_lock)
			{
				return _pending.Count;
			}
		}
	}

	public void Enqueue(JobContext job)
	{
		lock (_lock)
		{
			_pending.Add(job);
		}
		_available.Release();
	}

	public async Task<JobContext> DequeueAsync(CancellationToken ct = default(CancellationToken))
	{
		await _available.WaitAsync(ct);
		lock (_lock)
		{
			JobContext jobContext = _pending[0];
			foreach (JobContext item in _pending)
			{
				bool flag = jobContext.TriggerSource == "Scheduler";
				bool flag2 = item.TriggerSource == "Scheduler";
				if ((flag && !flag2) || (flag == flag2 && item.Priority > jobContext.Priority))
				{
					jobContext = item;
				}
			}
			_pending.Remove(jobContext);
			return jobContext;
		}
	}

	public IReadOnlyList<JobContext> GetPending()
	{
		lock (_lock)
		{
			return (from job in _pending
				orderby job.TriggerSource == "Scheduler", job.Priority descending
				select job).ToList();
		}
	}

	public bool CancelPending(string jobId)
	{
		lock (_lock)
		{
			JobContext jobContext = _pending.FirstOrDefault((JobContext j) => j.JobId == jobId);
			if (jobContext == null)
			{
				return false;
			}
			_pending.Remove(jobContext);
			_available.Wait(0);
			return true;
		}
	}
}
