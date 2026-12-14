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

namespace AutoMake.Triggers;

public class TriggerService(IJobQueue jobQueue, IProjectManager projectManager) : BackgroundService(), ITriggerService
{
	private static readonly string DisabledFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake", "disabled_jobs.json");

	private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

	private bool _isRunning;

	private CancellationToken _storedCt;

	public bool IsRunning => _isRunning;

	public string WatchFolder { get; set; } = string.Empty;

	public string JobsFolder { get; set; } = string.Empty;

	public List<string> AdditionalFolders { get; set; } = new List<string>();

	public event EventHandler<string>? TriggerReceived;

	public event EventHandler<TriggerResultEventArgs>? TriggerProcessed;

	public event EventHandler? WatcherStateChanged;

	private bool IsJobDisabled(string jobFilePath)
	{
		try
		{
			if (!File.Exists(DisabledFile))
			{
				return false;
			}
			return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(DisabledFile))?.Any((string p) => p.Equals(jobFilePath, StringComparison.OrdinalIgnoreCase)) ?? false;
		}
		catch
		{
			return false;
		}
	}

	protected override Task ExecuteAsync(CancellationToken stoppingToken)
	{
		_storedCt = stoppingToken;
		if (!string.IsNullOrEmpty(WatchFolder))
		{
			StartAllWatchers(stoppingToken);
		}
		return Task.CompletedTask;
	}

	public void Configure(string watchFolder, string jobsFolder, IEnumerable<string>? additionalFolders = null)
	{
		WatchFolder = watchFolder;
		JobsFolder = jobsFolder;
		AdditionalFolders = (additionalFolders ?? Array.Empty<string>()).Where((string f) => !string.IsNullOrWhiteSpace(f)).ToList();
		DisposeAllWatchers();
		StartAllWatchers(_storedCt);
	}

	public new Task StopAsync(CancellationToken ct = default(CancellationToken))
	{
		DisposeAllWatchers();
		this.WatcherStateChanged?.Invoke(this, EventArgs.Empty);
		return Task.CompletedTask;
	}

	private void DisposeAllWatchers()
	{
		foreach (FileSystemWatcher watcher in _watchers)
		{
			watcher.Dispose();
		}
		_watchers.Clear();
		_isRunning = false;
	}

	private void StartAllWatchers(CancellationToken ct)
	{
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(WatchFolder))
		{
			list.Add(WatchFolder);
		}
		list.AddRange(AdditionalFolders);
		foreach (string item in list)
		{
			FileSystemWatcher fileSystemWatcher = CreateWatcher(item, ct);
			if (fileSystemWatcher != null)
			{
				_watchers.Add(fileSystemWatcher);
			}
		}
		_isRunning = _watchers.Count > 0;
		if (_isRunning)
		{
			this.WatcherStateChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	private FileSystemWatcher? CreateWatcher(string folder, CancellationToken ct)
	{
		try
		{
			if (!Directory.Exists(folder))
			{
				Directory.CreateDirectory(folder);
			}
			FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(folder);
			fileSystemWatcher.Filter = "*.*";
			fileSystemWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime;
			fileSystemWatcher.EnableRaisingEvents = true;
			fileSystemWatcher.Created += async delegate(object _, FileSystemEventArgs e)
			{
				try
				{
					string name = e.Name;
					if (name != null && (name.EndsWith(".trigger", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
					{
						await ProcessTriggerFileAsync(e.FullPath, ct);
					}
				}
				catch (Exception ex2)
				{
					this.TriggerProcessed?.Invoke(this, new TriggerResultEventArgs(e.FullPath ?? "", success: false, "Watcher error: " + ex2.Message));
				}
			};
			return fileSystemWatcher;
		}
		catch (Exception ex)
		{
			this.TriggerProcessed?.Invoke(this, new TriggerResultEventArgs(folder, success: false, "Không thể tạo watcher cho '" + folder + "': " + ex.Message));
			return null;
		}
	}

	private async Task ProcessTriggerFileAsync(string filePath, CancellationToken ct)
	{
		string fileName = Path.GetFileName(filePath);
		string jobName = Path.GetFileNameWithoutExtension(filePath).Trim();
		try
		{
			this.TriggerReceived?.Invoke(this, filePath);
			(TriggerDefinition, string) tuple = await TriggerFileParser.ParseWithContentAsync(filePath);
			TriggerDefinition trigger = tuple.Item1;
			string rawContent = tuple.Item2;
			Dictionary<string, object?> variables = trigger?.Variables ?? new Dictionary<string, object>();
			int priority = trigger?.Priority ?? 0;
			WorkflowDefinition workflowDefinition = await FindJobAsync(jobName);
			if (workflowDefinition == null)
			{
				this.TriggerProcessed?.Invoke(this, new TriggerResultEventArgs(filePath, success: false, "[Trigger] Không tìm thấy job \"" + jobName + "\" — đã xóa trigger"));
				try
				{
					File.Delete(filePath);
					return;
				}
				catch
				{
					return;
				}
			}
			string jobFilePath = Directory.GetFiles(JobsFolder, "*.json").FirstOrDefault((string f) => Path.GetFileNameWithoutExtension(f).Equals(jobName, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
			if (IsJobDisabled(jobFilePath))
			{
				this.TriggerProcessed?.Invoke(this, new TriggerResultEventArgs(filePath, success: false, "[Trigger] Job \"" + jobName + "\" đang bị vô hiệu hóa — đã bỏ qua trigger"));
				try
				{
					File.Delete(filePath);
					return;
				}
				catch
				{
					return;
				}
			}
			jobQueue.Enqueue(new JobContext
			{
				WorkflowId = workflowDefinition.Id,
				WorkflowName = jobName,
				Workflow = workflowDefinition,
				Variables = variables,
				Priority = priority,
				TriggerSource = filePath,
				TriggerContent = rawContent,
				TriggerTitle = trigger?.Title,
				TriggerColumns = trigger?.Columns,
				TriggerRows = trigger?.Rows,
				TriggerTableSpans = trigger?.Spans
			});
			this.TriggerProcessed?.Invoke(this, new TriggerResultEventArgs(filePath, success: true, "[Trigger] Đã enqueue job \"" + workflowDefinition.Name + "\""));
			try
			{
				File.Delete(filePath);
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			this.TriggerProcessed?.Invoke(this, new TriggerResultEventArgs(filePath, success: false, "[Trigger] Lỗi xử lý " + fileName + ": " + ex.Message));
		}
	}

	private async Task<WorkflowDefinition?> FindJobAsync(string jobName)
	{
		if (string.IsNullOrEmpty(JobsFolder) || !Directory.Exists(JobsFolder))
		{
			return null;
		}
		string path = Path.Combine(JobsFolder, jobName + ".json");
		if (File.Exists(path))
		{
			return await projectManager.OpenProjectAsync(path);
		}
		string[] files = Directory.GetFiles(JobsFolder, "*.json");
		foreach (string path2 in files)
		{
			if (Path.GetFileNameWithoutExtension(path2).Equals(jobName, StringComparison.OrdinalIgnoreCase))
			{
				return await projectManager.OpenProjectAsync(path2);
			}
		}
		string[] files2 = Directory.GetFiles(JobsFolder, "*.json");
		foreach (string path3 in files2)
		{
			WorkflowDefinition workflowDefinition = await projectManager.OpenProjectAsync(path3);
			if (workflowDefinition != null && workflowDefinition.Name.Trim().Equals(jobName, StringComparison.OrdinalIgnoreCase))
			{
				return workflowDefinition;
			}
		}
		return null;
	}
}
