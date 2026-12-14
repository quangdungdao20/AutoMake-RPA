using System;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Automation.Network;

public interface IMewtocolTransport : IDisposable
{
	Task<string> QueryAsync(string frame, int timeoutMs, CancellationToken ct);
}
