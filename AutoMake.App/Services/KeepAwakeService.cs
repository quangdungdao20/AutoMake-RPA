using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.App.Services;

internal static class KeepAwakeService
{
	private struct INPUT
	{
		public uint type;

		public MOUSEINPUT mi;
	}

	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private const uint ES_CONTINUOUS = 2147483648u;

	private const uint ES_SYSTEM_REQUIRED = 1u;

	private const uint ES_DISPLAY_REQUIRED = 2u;

	private const uint INPUT_MOUSE = 0u;

	private const uint MOUSEEVENTF_MOVE = 1u;

	private static CancellationTokenSource? _cts;

	[DllImport("kernel32.dll")]
	private static extern uint SetThreadExecutionState(uint esFlags);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

	public static void Enable(int intervalSeconds = 60)
	{
		Disable();
		SetThreadExecutionState(2147483651u);
		_cts = new CancellationTokenSource();
		CancellationToken token = _cts.Token;
		Task.Run(async delegate
		{
			while (!token.IsCancellationRequested)
			{
				try
				{
					await Task.Delay(intervalSeconds * 1000, token);
					if (token.IsCancellationRequested)
					{
						break;
					}
					SendInput(1u, new INPUT[1]
					{
						new INPUT
						{
							type = 0u,
							mi = new MOUSEINPUT
							{
								dx = 3,
								mouseData = 0u,
								dwFlags = 1u
							}
						}
					}, Marshal.SizeOf<INPUT>());
					await Task.Delay(300, token);
					SendInput(1u, new INPUT[1]
					{
						new INPUT
						{
							type = 0u,
							mi = new MOUSEINPUT
							{
								dx = -3,
								mouseData = 0u,
								dwFlags = 1u
							}
						}
					}, Marshal.SizeOf<INPUT>());
				}
				catch (OperationCanceledException)
				{
					break;
				}
			}
		}, CancellationToken.None);
	}

	public static void Disable()
	{
		_cts?.Cancel();
		_cts?.Dispose();
		_cts = null;
		SetThreadExecutionState(2147483648u);
	}
}
