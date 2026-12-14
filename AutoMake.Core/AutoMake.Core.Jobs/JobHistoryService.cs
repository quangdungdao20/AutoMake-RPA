using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Jobs;

public class JobHistoryService
{
	private static readonly string HistoryFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake", "job_history.json");

	private const int MaxEntries = 500;

	private readonly List<JobHistoryEntry> _entries;

	public IReadOnlyList<JobHistoryEntry> Entries => _entries;

	public event EventHandler<JobHistoryEntry>? EntryAdded;

	public JobHistoryService(IWorkflowEngine engine)
	{
		_entries = Load();
		engine.JobStatusChanged += OnJobStatusChanged;
	}

	private void OnJobStatusChanged(object? sender, JobStatusChangedEventArgs e)
	{
		JobStatus status = e.Context.Status;
		if ((uint)(status - 3) <= 2u)
		{
			JobHistoryEntry jobHistoryEntry = new JobHistoryEntry
			{
				JobId = e.Context.JobId,
				WorkflowName = e.Context.WorkflowName,
				StartTime = e.Context.StartTime.ToLocalTime(),
				EndTime = (e.Context.EndTime ?? DateTime.UtcNow).ToLocalTime(),
				Status = e.Context.Status,
				TotalSteps = e.Context.StepResults.Count,
				FailedSteps = e.Context.StepResults.Count((StepResult r) => !r.Success),
				TriggerSource = (string.IsNullOrEmpty(e.Context.TriggerSource) ? "Manual" : e.Context.TriggerSource),
				FirstError = e.Context.StepResults.FirstOrDefault((StepResult r) => !r.Success)?.ErrorMessage,
				Steps = e.Context.StepResults.Select((StepResult r, int i) => new JobHistoryStepEntry
				{
					StepIndex = i + 1,
					StepName = r.StepName,
					Success = r.Success,
					DurationMs = r.Duration.TotalMilliseconds,
					ErrorMessage = r.ErrorMessage
				}).ToList()
			};
			_entries.Insert(0, jobHistoryEntry);
			if (_entries.Count > 500)
			{
				_entries.RemoveRange(500, _entries.Count - 500);
			}
			this.EntryAdded?.Invoke(this, jobHistoryEntry);
			SaveAsync();
		}
	}

	public void RecordSkippedJob(JobContext job, TimeSpan overdue, int thresholdMinutes)
	{
		DateTime now = DateTime.Now;
		JobHistoryEntry jobHistoryEntry = new JobHistoryEntry
		{
			JobId = job.JobId,
			WorkflowName = job.WorkflowName,
			StartTime = (job.ScheduledTime ?? now),
			EndTime = now,
			Status = JobStatus.Cancelled,
			TotalSteps = 0,
			FailedSteps = 0,
			TriggerSource = "Scheduler (Skipped)",
			FirstError = $"Bỏ qua do quá giờ lịch chạy ({Math.Round(overdue.TotalMinutes, 1)} phút > giới hạn {thresholdMinutes} phút). Chờ lịch tiếp theo.",
			Steps = new List<JobHistoryStepEntry>()
		};
		_entries.Insert(0, jobHistoryEntry);
		if (_entries.Count > 500)
		{
			_entries.RemoveRange(500, _entries.Count - 500);
		}
		this.EntryAdded?.Invoke(this, jobHistoryEntry);
		SaveAsync();
	}

	public void Remove(JobHistoryEntry entry)
	{
		_entries.Remove(entry);
		SaveAsync();
	}

	public void Clear()
	{
		_entries.Clear();
		SaveAsync();
	}

	private static List<JobHistoryEntry> Load()
	{
		try
		{
			if (!File.Exists(HistoryFile))
			{
				return new List<JobHistoryEntry>();
			}
			List<JobHistoryEntry> list = JsonSerializer.Deserialize<List<JobHistoryEntry>>(File.ReadAllText(HistoryFile)) ?? new List<JobHistoryEntry>();
			foreach (JobHistoryEntry item in list)
			{
				if (item.Steps == null)
				{
					continue;
				}
				for (int i = 0; i < item.Steps.Count; i++)
				{
					if (item.Steps[i].StepIndex == 0)
					{
						item.Steps[i].StepIndex = i + 1;
					}
				}
			}
			return list;
		}
		catch
		{
			return new List<JobHistoryEntry>();
		}
	}

	private async Task SaveAsync()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(HistoryFile));
			string contents = JsonSerializer.Serialize(_entries, new JsonSerializerOptions
			{
				WriteIndented = false
			});
			await File.WriteAllTextAsync(HistoryFile, contents);
		}
		catch
		{
		}
	}
}
