using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Jobs;

public class WorkerPool(IJobQueue queue, IWorkflowEngine engine) : BackgroundService()
{
	private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

	private readonly Dictionary<string, CancellationTokenSource> _jobTokens = new Dictionary<string, CancellationTokenSource>();

	private readonly List<JobContext> _activeJobs = new List<JobContext>();

	private readonly object _lock = new object();

	public IReadOnlyList<JobContext> ActiveJobs
	{
		get
		{
			lock (_lock)
			{
				return _activeJobs.ToList();
			}
		}
	}

	public int OverdueThresholdMinutes { get; set; } = 5;

	public event EventHandler<JobContext>? JobStarted;

	public event EventHandler<JobContext>? JobFinished;

	public event EventHandler<(JobContext Job, TimeSpan Overdue)>? JobSkipped;

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				await _semaphore.WaitAsync(stoppingToken);
				JobContext job;
				try
				{
					job = await queue.DequeueAsync(stoppingToken);
				}
				catch
				{
					_semaphore.Release();
					throw;
				}
				int num = job.CustomOverdueMinutes ?? OverdueThresholdMinutes;
				if (num <= 0 || !job.ScheduledTime.HasValue || !(job.TriggerSource == "Scheduler"))
				{
					goto IL_0203;
				}
				TimeSpan timeSpan = DateTime.Now - job.ScheduledTime.Value;
				if (!(timeSpan > TimeSpan.FromMinutes(num)))
				{
					goto IL_0203;
				}
				_semaphore.Release();
				try
				{
					this.JobSkipped?.Invoke(this, (job, timeSpan));
				}
				catch
				{
				}
				goto end_IL_001d;
				IL_0203:
				CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
				lock (_lock)
				{
					_jobTokens[job.JobId] = cts;
					_activeJobs.Add(job);
				}
				Task.Run(async delegate
				{
					try
					{
						this.JobStarted?.Invoke(this, job);
						await engine.RunAsync(job, cts.Token);
					}
					catch (OperationCanceledException)
					{
					}
					catch (Exception)
					{
					}
					finally
					{
						lock (_lock)
						{
							_jobTokens.Remove(job.JobId);
							_activeJobs.Remove(job);
						}
						_semaphore.Release();
						try
						{
							this.JobFinished?.Invoke(this, job);
						}
						catch
						{
						}
						cts.Dispose();
					}
				}, stoppingToken);
				end_IL_001d:;
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}
	}

	public void CancelJob(string jobId)
	{
		lock (_lock)
		{
			if (_jobTokens.TryGetValue(jobId, out CancellationTokenSource value))
			{
				value.Cancel();
			}
		}
	}

	public void CancelAll()
	{
		lock (_lock)
		{
			foreach (CancellationTokenSource value in _jobTokens.Values)
			{
				value.Cancel();
			}
		}
	}
}
