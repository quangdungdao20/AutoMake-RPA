using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Project;

public class ProjectManager : IProjectManager
{
	private const string WorkflowFileName = "workflow.json";

	private static readonly string AppDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake");

	private static readonly string SettingsFile = Path.Combine(AppDataPath, "recent_projects.json");

	public async Task<string> CreateProjectAsync(string name, string basePath)
	{
		string projectPath = Path.Combine(basePath, SanitizeName(name));
		Directory.CreateDirectory(projectPath);
		Directory.CreateDirectory(Path.Combine(projectPath, "assets", "images"));
		Directory.CreateDirectory(Path.Combine(projectPath, "logs"));
		Directory.CreateDirectory(Path.Combine(projectPath, "output"));
		await WorkflowSerializer.SaveAsync(new WorkflowDefinition
		{
			Name = name
		}, Path.Combine(projectPath, "workflow.json"));
		AddRecentProject(projectPath);
		return projectPath;
	}

	public async Task<WorkflowDefinition?> OpenProjectAsync(string path)
	{
		string workflowFile = (File.Exists(path) ? path : Path.Combine(path, "workflow.json"));
		WorkflowDefinition obj = await WorkflowSerializer.LoadAsync(workflowFile);
		if (obj != null)
		{
			AddRecentProject(Path.GetDirectoryName(workflowFile) ?? path);
		}
		return obj;
	}

	public async Task SaveProjectAsync(WorkflowDefinition workflow, string path)
	{
		string path2 = (path.EndsWith(".json") ? path : Path.Combine(path, "workflow.json"));
		await WorkflowSerializer.SaveAsync(workflow, path2);
	}

	public async Task<string> ExportProjectAsync(string projectPath, string outputPath)
	{
		string zipPath = (outputPath.EndsWith(".zip") ? outputPath : Path.Combine(outputPath, $"{Path.GetFileName(projectPath)}_{DateTime.Now:yyyyMMdd_HHmmss}.zip"));
		await Task.Run(delegate
		{
			ZipFile.CreateFromDirectory(projectPath, zipPath, CompressionLevel.Optimal, includeBaseDirectory: true);
		});
		return zipPath;
	}

	public IReadOnlyList<string> GetRecentProjects()
	{
		try
		{
			if (!File.Exists(SettingsFile))
			{
				return Array.Empty<string>();
			}
			return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(SettingsFile)) ?? new List<string>();
		}
		catch
		{
			return Array.Empty<string>();
		}
	}

	public void AddRecentProject(string path)
	{
		try
		{
			Directory.CreateDirectory(AppDataPath);
			List<string> list = GetRecentProjects().ToList();
			list.Remove(path);
			list.Insert(0, path);
			if (list.Count > 10)
			{
				list = list.Take(10).ToList();
			}
			File.WriteAllText(SettingsFile, JsonSerializer.Serialize(list));
		}
		catch
		{
		}
	}

	private static string SanitizeName(string name)
	{
		return string.Concat(name.Select((char c) => (!Path.GetInvalidFileNameChars().Contains(c)) ? c : '_'));
	}
}
