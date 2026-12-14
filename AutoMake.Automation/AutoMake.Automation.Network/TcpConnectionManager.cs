using System;
using System.Collections.Concurrent;

namespace AutoMake.Automation.Network;

public sealed class TcpConnectionManager
{
	private readonly ConcurrentDictionary<string, TcpConnection> _connections = new ConcurrentDictionary<string, TcpConnection>(StringComparer.OrdinalIgnoreCase);

	public TcpConnection Create(string name)
	{
		Remove(name);
		TcpConnection tcpConnection = new TcpConnection();
		_connections[name] = tcpConnection;
		return tcpConnection;
	}

	public bool TryGet(string name, out TcpConnection connection)
	{
		return _connections.TryGetValue(name, out connection);
	}

	public void Remove(string name)
	{
		if (_connections.TryRemove(name, out TcpConnection value))
		{
			value.Dispose();
		}
	}
}
