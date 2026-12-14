using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Core.Engine;

public class BreakpointManager
{
	private readonly Dictionary<string, SemaphoreSlim> _breakpoints = new Dictionary<string, SemaphoreSlim>();

	private string? _pausedAtStepId;

	public string? PausedAtStepId => _pausedAtStepId;

	public async Task WaitAtBreakpointAsync(string stepId, CancellationToken ct)
	{
		_pausedAtStepId = stepId;
		SemaphoreSlim semaphoreSlim = new SemaphoreSlim(0, 1);
		_breakpoints[stepId] = semaphoreSlim;
		await semaphoreSlim.WaitAsync(ct);
		_pausedAtStepId = null;
		_breakpoints.Remove(stepId);
	}

	public void Continue(string stepId)
	{
		if (_breakpoints.TryGetValue(stepId, out SemaphoreSlim value))
		{
			value.Release();
		}
	}

	public void ContinueAll()
	{
		foreach (SemaphoreSlim value in _breakpoints.Values)
		{
			value.Release();
		}
		_breakpoints.Clear();
		_pausedAtStepId = null;
	}

	public bool IsPausedAt(string stepId)
	{
		return _pausedAtStepId == stepId;
	}
}
