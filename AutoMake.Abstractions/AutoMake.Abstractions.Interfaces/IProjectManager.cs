using System.Collections.Generic;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface IProjectManager
{
	Task<string> CreateProjectAsync(string name, string basePath);

	Task<WorkflowDefinition?> OpenProjectAsync(string path);

	Task SaveProjectAsync(WorkflowDefinition workflow, string path);

	Task<string> ExportProjectAsync(string projectPath, string outputPath);

	IReadOnlyList<string> GetRecentProjects();

	void AddRecentProject(string path);
}
