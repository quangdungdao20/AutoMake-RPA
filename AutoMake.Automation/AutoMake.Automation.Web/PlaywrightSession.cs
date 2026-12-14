using System.Diagnostics;
using Microsoft.Playwright;

namespace AutoMake.Automation.Web;

public sealed class PlaywrightSession
{
	public required IPlaywright Playwright { get; set; }

	public required IBrowser Browser { get; set; }

	public required IBrowserContext Context { get; set; }

	public required IPage CurrentPage { get; set; }

	public IFrameLocator? CurrentFrame { get; set; }

	public bool Attached { get; set; }

	public Process? OwnedProcess { get; set; }

	public bool DialogAutoHandled { get; set; }

	public bool AutoCloseNewTabsEnabled { get; set; }

	public bool OverlayAutoCloseEnabled { get; set; }

	public NetworkCapture? NetworkCapture { get; set; }
}
