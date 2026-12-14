using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Jobs;

public class SchedulerService(IJobQueue jobQueue, IProjectManager projectManager) : BackgroundService()
{
	private static readonly string SchedulesFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake", "schedules.json");

	private static readonly string DisabledFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake", "disabled_jobs.json");

	private readonly List<JobSchedule> _schedules = new List<JobSchedule>();

	private readonly HashSet<string> _disabledJobs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private readonly object _syncLock = new object();

	public int OverdueThresholdMinutes { get; set; } = 5;

	public IReadOnlyList<JobSchedule> Schedules
	{
		get
		{
			lock (_syncLock)
			{
				return _schedules.ToList().AsReadOnly();
			}
		}
	}

	public event EventHandler? SchedulesChanged;

	public void LoadSchedules()
	{
		bool flag = false;
		try
		{
			if (File.Exists(SchedulesFile))
			{
				List<JobSchedule> list = JsonSerializer.Deserialize<List<JobSchedule>>(File.ReadAllText(SchedulesFile));
				if (list != null)
				{
					lock (_syncLock)
					{
						_schedules.Clear();
						foreach (JobSchedule item in list)
						{
							if (string.IsNullOrEmpty(item.Id))
							{
								item.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
							}
							if (item.IsEnabled && item.NextRun.HasValue && item.NextRun.Value <= DateTime.Now)
							{
								item.UpdateNextRun();
								flag = true;
							}
							_schedules.Add(item);
						}
					}
				}
			}
		}
		catch
		{
		}
		if (flag)
		{
			PersistSchedules();
		}
		try
		{
			if (!File.Exists(DisabledFile))
			{
				return;
			}
			List<string> list2 = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(DisabledFile));
			if (list2 == null)
			{
				return;
			}
			lock (_syncLock)
			{
				_disabledJobs.Clear();
				foreach (string item2 in list2)
				{
					_disabledJobs.Add(item2);
				}
			}
		}
		catch
		{
		}
	}

	public void AddOrUpdateSchedule(JobSchedule schedule)
	{
		lock (_syncLock)
		{
			JobSchedule jobSchedule = _schedules.FirstOrDefault((JobSchedule s) => s.Id == schedule.Id);
			if (jobSchedule != null)
			{
				_schedules.Remove(jobSchedule);
			}
			schedule.UpdateNextRun();
			if (schedule.Type != ScheduleType.None)
			{
				_schedules.Add(schedule);
			}
		}
		PersistSchedules();
		this.SchedulesChanged?.Invoke(this, EventArgs.Empty);
	}

	public void RemoveScheduleById(string id)
	{
		lock (_syncLock)
		{
			_schedules.RemoveAll((JobSchedule s) => s.Id == id);
		}
		PersistSchedules();
		this.SchedulesChanged?.Invoke(this, EventArgs.Empty);
	}

	public void ClearJobSchedules(string jobPath)
	{
		lock (_syncLock)
		{
			_schedules.RemoveAll((JobSchedule s) => s.JobPath == jobPath);
		}
		PersistSchedules();
		this.SchedulesChanged?.Invoke(this, EventArgs.Empty);
	}

	public void RemoveSchedule(string jobPath)
	{
		ClearJobSchedules(jobPath);
	}

	public IReadOnlyList<JobSchedule> GetSchedules(string jobPath)
	{
		lock (_syncLock)
		{
			return _schedules.Where((JobSchedule s) => s.JobPath == jobPath).ToList();
		}
	}

	public JobSchedule? GetSchedule(string jobPath)
	{
		lock (_syncLock)
		{
			return _schedules.FirstOrDefault((JobSchedule s) => s.JobPath == jobPath);
		}
	}

	public bool IsJobDisabled(string jobPath)
	{
		lock (_syncLock)
		{
			return _disabledJobs.Contains(jobPath);
		}
	}

	public void SetJobDisabled(string jobPath, bool disabled)
	{
		lock (_syncLock)
		{
			if (disabled)
			{
				_disabledJobs.Add(jobPath);
			}
			else
			{
				_disabledJobs.Remove(jobPath);
			}
		}
		PersistDisabled();
	}

	private void PersistSchedules()
	{
		try
		{
			string contents;
			lock (_syncLock)
			{
				contents = JsonSerializer.Serialize(_schedules, new JsonSerializerOptions
				{
					WriteIndented = true
				});
			}
			Directory.CreateDirectory(Path.GetDirectoryName(SchedulesFile));
			File.WriteAllText(SchedulesFile, contents);
		}
		catch
		{
		}
	}

	private void PersistDisabled()
	{
		try
		{
			string contents;
			lock (_syncLock)
			{
				contents = JsonSerializer.Serialize(_disabledJobs.ToList(), new JsonSerializerOptions
				{
					WriteIndented = true
				});
			}
			Directory.CreateDirectory(Path.GetDirectoryName(DisabledFile));
			File.WriteAllText(DisabledFile, contents);
		}
		catch
		{
		}
	}

	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		LoadSchedules();
		while (!ct.IsCancellationRequested)
		{
			await Task.Delay(30000, ct).ContinueWith(delegate
			{
			});
			if (!ct.IsCancellationRequested)
			{
				try
				{
					await CheckSchedulesAsync(ct);
				}
				catch
				{
				}
			}
		}
	}

	private async Task CheckSchedulesAsync(CancellationToken ct)
	{
		DateTime now = DateTime.Now;
		List<JobSchedule> due;
		lock (_syncLock)
		{
			due = _schedules.Where((JobSchedule s) => s.IsEnabled && s.NextRun.HasValue && s.NextRun <= now && !_disabledJobs.Contains(s.JobPath)).ToList();
		}
		foreach (JobSchedule schedule in due)
		{
			try
			{
				TimeSpan timeSpan = now - schedule.NextRun.Value;
				int num = schedule.CustomOverdueMinutes ?? OverdueThresholdMinutes;
				if (num > 0 && timeSpan > TimeSpan.FromMinutes(num))
				{
					lock (_syncLock)
					{
						schedule.UpdateNextRun();
					}
					continue;
				}
				WorkflowDefinition workflowDefinition = await projectManager.OpenProjectAsync(schedule.JobPath);
				if (workflowDefinition == null)
				{
					lock (_syncLock)
					{
						schedule.UpdateNextRun();
					}
					continue;
				}
				jobQueue.Enqueue(new JobContext
				{
					WorkflowId = workflowDefinition.Id,
					WorkflowName = Path.GetFileNameWithoutExtension(schedule.JobPath),
					Workflow = workflowDefinition,
					TriggerSource = "Scheduler",
					ScheduledTime = schedule.NextRun,
					CustomOverdueMinutes = schedule.CustomOverdueMinutes
				});
				lock (_syncLock)
				{
					schedule.LastRun = now;
					schedule.UpdateNextRun();
				}
			}
			catch
			{
			}
		}
		if (due.Count > 0)
		{
			PersistSchedules();
		}
	}
}
