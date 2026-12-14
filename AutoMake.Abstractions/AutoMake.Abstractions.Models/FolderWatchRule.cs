using System;

namespace AutoMake.Abstractions.Models;

public class FolderWatchRule
{
	public string Id { get; set; } = Guid.NewGuid().ToString();

	public string Name { get; set; } = "";

	public string WatchFolder { get; set; } = "";

	public string FilePattern { get; set; } = "*.*";

	public string WorkflowName { get; set; } = "";

	public bool IsEnabled { get; set; } = true;

	public bool IncludeSubdirectories { get; set; }

	public int DelayMs { get; set; } = 500;
}
