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

public class FolderWatchService(IJobQueue jobQueue, IProjectManager projectManager) : BackgroundService()
{
	private static readonly string ConfigFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake", "folder-watch-rules.json");

	private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

	private CancellationToken _ct;

	private string _jobsFolder = "";

	public List<FolderWatchRule> Rules { get; private set; } = new List<FolderWatchRule>();

	public event EventHandler<FolderWatchEventArgs>? FileDetected;

	public void Configure(string jobsFolder)
	{
		_jobsFolder = jobsFolder;
		ApplyRules();
	}

	protected override Task ExecuteAsync(CancellationToken stoppingToken)
	{
		_ct = stoppingToken;
		LoadRules();
		ApplyRules();
		return Task.CompletedTask;
	}

	public void LoadRules()
	{
		try
		{
			if (!File.Exists(ConfigFile))
			{
				Rules = new List<FolderWatchRule>();
				return;
			}
			string json = File.ReadAllText(ConfigFile);
			Rules = JsonSerializer.Deserialize<List<FolderWatchRule>>(json) ?? new List<FolderWatchRule>();
		}
		catch
		{
			Rules = new List<FolderWatchRule>();
		}
	}

	public void SaveAndApply(IEnumerable<FolderWatchRule> rules)
	{
		Rules = rules.ToList();
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(ConfigFile));
			File.WriteAllText(ConfigFile, JsonSerializer.Serialize(Rules, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
		}
		catch
		{
		}
		ApplyRules();
	}

	public void ApplyRules()
	{
		foreach (FileSystemWatcher watcher in _watchers)
		{
			try
			{
				watcher.Dispose();
			}
			catch
			{
			}
		}
		_watchers.Clear();
		foreach (FolderWatchRule item in Rules.Where((FolderWatchRule r) => r.IsEnabled && !string.IsNullOrEmpty(r.WatchFolder)))
		{
			try
			{
				if (!Directory.Exists(item.WatchFolder))
				{
					Directory.CreateDirectory(item.WatchFolder);
				}
				FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(item.WatchFolder)
				{
					Filter = item.FilePattern,
					IncludeSubdirectories = item.IncludeSubdirectories,
					NotifyFilter = (NotifyFilters.FileName | NotifyFilters.CreationTime),
					EnableRaisingEvents = true
				};
				FolderWatchRule captured = item;
				fileSystemWatcher.Created += delegate(object _, FileSystemEventArgs e)
				{
					_ = OnFileCreatedAsync(captured, e.FullPath);
				};
				_watchers.Add(fileSystemWatcher);
			}
			catch
			{
			}
		}
	}

	private async Task OnFileCreatedAsync(FolderWatchRule rule, string filePath)
	{
		_ = 2;
		try
		{
			await Task.Delay(rule.DelayMs, _ct);
			for (int i = 0; i < 15; i++)
			{
				try
				{
					using (File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
					{
					}
				}
				catch (IOException)
				{
					await Task.Delay(200, _ct);
					continue;
				}
				break;
			}
			if (File.Exists(filePath))
			{
				WorkflowDefinition workflowDefinition = await FindWorkflowAsync(rule.WorkflowName);
				if (workflowDefinition == null)
				{
					this.FileDetected?.Invoke(this, new FolderWatchEventArgs(filePath, rule.Name, success: false, $"[FolderWatch:{rule.Name}] Không tìm thấy workflow \"{rule.WorkflowName}\""));
					return;
				}
				FileInfo fileInfo = new FileInfo(filePath);
				Dictionary<string, object> variables = new Dictionary<string, object>
				{
					["triggerFilePath"] = filePath,
					["triggerFileName"] = fileInfo.Name,
					["triggerFileNameNoExt"] = Path.GetFileNameWithoutExtension(fileInfo.Name),
					["triggerFileExtension"] = fileInfo.Extension,
					["triggerFileDirectory"] = fileInfo.DirectoryName ?? "",
					["triggerFileSizeBytes"] = fileInfo.Length.ToString(),
					["triggerRuleName"] = rule.Name
				};
				jobQueue.Enqueue(new JobContext
				{
					WorkflowId = workflowDefinition.Id,
					WorkflowName = workflowDefinition.Name,
					Workflow = workflowDefinition,
					Variables = variables,
					TriggerSource = filePath
				});
				this.FileDetected?.Invoke(this, new FolderWatchEventArgs(filePath, rule.Name, success: true, $"[FolderWatch:{rule.Name}] File \"{fileInfo.Name}\" → chạy \"{workflowDefinition.Name}\""));
			}
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex3)
		{
			this.FileDetected?.Invoke(this, new FolderWatchEventArgs(filePath, rule.Name, success: false, "[FolderWatch:" + rule.Name + "] Lỗi: " + ex3.Message));
		}
	}

	private async Task<WorkflowDefinition?> FindWorkflowAsync(string name)
	{
		string jobsFolder = _jobsFolder;
		if (string.IsNullOrEmpty(jobsFolder) || !Directory.Exists(jobsFolder))
		{
			return null;
		}
		string[] files = Directory.GetFiles(jobsFolder, "*.json");
		foreach (string path in files)
		{
			if (Path.GetFileNameWithoutExtension(path).Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return await projectManager.OpenProjectAsync(path);
			}
		}
		string[] files2 = Directory.GetFiles(jobsFolder, "*.json");
		foreach (string path2 in files2)
		{
			WorkflowDefinition workflowDefinition = await projectManager.OpenProjectAsync(path2);
			if (workflowDefinition != null && workflowDefinition.Name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return workflowDefinition;
			}
		}
		return null;
	}
}
