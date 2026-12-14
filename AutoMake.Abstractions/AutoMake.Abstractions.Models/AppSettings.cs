using System.Collections.Generic;

namespace AutoMake.Abstractions.Models;

public class AppSettings
{
	public string TriggerWatchFolder { get; set; } = string.Empty;

	public int MaxParallelJobs { get; set; } = 3;

	public string AccentColor { get; set; } = "Blue";

	public int LogRetentionDays { get; set; } = 30;

	public string DefaultProjectsFolder { get; set; } = string.Empty;

	public string JobsFolder { get; set; } = string.Empty;

	public string Department { get; set; } = "Sales";

	public bool KeepAwakeEnabled { get; set; }

	public int KeepAwakeIntervalSeconds { get; set; } = 60;

	public bool VirtualComEnabled { get; set; }

	public bool ChatbotUseApi { get; set; }

	public string ChatbotUrl { get; set; } = string.Empty;

	public string ChatbotMethod { get; set; } = "POST";

	public string ChatbotHeaders { get; set; } = string.Empty;

	public string ChatbotBody { get; set; } = string.Empty;

	public string ChatbotResponseJsonPath { get; set; } = string.Empty;

	public int ScheduleOverdueThresholdMinutes { get; set; } = 5;

	public SmtpSettings Smtp { get; set; } = new SmtpSettings();

	public List<string> RecentProjects { get; set; } = new List<string>();

	public List<string> AdditionalTriggerFolders { get; set; } = new List<string>();

	// Theme settings
	public string ThemeType { get; set; } = "Dark";

	public string PrimaryColor { get; set; } = "Blue";

	public string SecondaryColor { get; set; } = "LightBlue";

	public string UpdateSource { get; set; } = "GitHub";
	public string UpdateFolder { get; set; } = string.Empty;
	public string UpdateRepository { get; set; } = "quangdungdao20/AutoMake";
}
