using System;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Abstractions.Interfaces;

public interface ITriggerService
{
	bool IsRunning { get; }

	string WatchFolder { get; set; }

	event EventHandler<string>? TriggerReceived;

	event EventHandler<TriggerResultEventArgs>? TriggerProcessed;

	event EventHandler? WatcherStateChanged;

	Task StartAsync(CancellationToken ct = default(CancellationToken));

	Task StopAsync(CancellationToken ct = default(CancellationToken));
}
