using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public sealed class ScreenRecordingService : IScreenRecordingService, IAsyncDisposable
{
	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int index);

	private sealed class ActiveRecording
	{
		public int RemainingStepValue;

		public string StartStepId { get; }

		public string SavePath { get; }

		public int? RemainingSteps { get; }

		public int Left { get; }

		public int Top { get; }

		public int Width { get; }

		public int Height { get; }

		public int FramesPerSecond { get; }

		public VideoWriter Writer { get; }

		public CancellationTokenSource Cancellation { get; }

		public Task? CaptureTask { get; set; }

		public ActiveRecording(string startStepId, string savePath, int? remainingSteps, int left, int top, int width, int height, int framesPerSecond, VideoWriter writer, CancellationTokenSource cancellation)
		{
			StartStepId = startStepId;
			SavePath = savePath;
			RemainingSteps = remainingSteps;
			RemainingStepValue = remainingSteps.GetValueOrDefault();
			Left = left;
			Top = top;
			Width = width;
			Height = height;
			FramesPerSecond = framesPerSecond;
			Writer = writer;
			Cancellation = cancellation;
		}
	}

	private readonly ConcurrentDictionary<string, ActiveRecording> _recordings = new ConcurrentDictionary<string, ActiveRecording>();

	public async Task<string> StartAsync(string jobId, string startStepId, string savePath, int framesPerSecond, int? durationSeconds, int? stepCount, int? captureX, int? captureY, int? captureWidth, int? captureHeight, CancellationToken ct = default(CancellationToken))
	{
		await StopAsync(jobId);
		int screenWidth = GetSystemMetrics(0);
		int screenHeight = GetSystemMetrics(1);
		if (screenWidth <= 0 || screenHeight <= 0)
		{
			throw new InvalidOperationException("Primary screen is not available");
		}
		int left = captureX ?? 0;
		int top = captureY ?? 0;
		int num = captureWidth ?? screenWidth;
		int num2 = captureHeight ?? screenHeight;
		int num3 = num - num % 2;
		int num4 = num2 - num2 % 2;
		if (num3 < 2 || num4 < 2)
		{
			throw new InvalidOperationException("Screen recording region is too small");
		}
		VideoWriter videoWriter = new VideoWriter(savePath, VideoWriter.FourCC('m', 'p', '4', 'v'), framesPerSecond, new OpenCvSharp.Size(num3, num4));
		if (!videoWriter.IsOpened())
		{
			videoWriter.Dispose();
			throw new InvalidOperationException("Cannot create video file: " + savePath);
		}
		CancellationTokenSource cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(ct);
		ActiveRecording recording = new ActiveRecording(startStepId, savePath, stepCount, left, top, num3, num4, framesPerSecond, videoWriter, cancellationTokenSource);
		if (!_recordings.TryAdd(jobId, recording))
		{
			videoWriter.Dispose();
			cancellationTokenSource.Dispose();
			throw new InvalidOperationException("A screen recording is already active for this job");
		}
		recording.CaptureTask = Task.Run(() => CaptureAsync(recording), CancellationToken.None);
		if (durationSeconds.HasValue)
		{
			StopAfterDelayAsync(jobId, durationSeconds.Value, cancellationTokenSource.Token);
		}
		return savePath;
	}

	public async Task NotifyStepCompletedAsync(string jobId, string stepId)
	{
		if (_recordings.TryGetValue(jobId, out ActiveRecording value) && !(value.StartStepId == stepId) && value.RemainingSteps.HasValue && Interlocked.Decrement(ref value.RemainingStepValue) <= 0)
		{
			await StopAsync(jobId);
		}
	}

	public async Task StopAsync(string jobId)
	{
		if (_recordings.TryRemove(jobId, out ActiveRecording recording))
		{
			recording.Cancellation.Cancel();
			if (recording.CaptureTask != null)
			{
				await recording.CaptureTask;
			}
			recording.Cancellation.Dispose();
		}
	}

	public async ValueTask DisposeAsync()
	{
		foreach (string key in _recordings.Keys)
		{
			await StopAsync(key);
		}
	}

	private async Task StopAfterDelayAsync(string jobId, int durationSeconds, CancellationToken ct)
	{
		_ = 1;
		try
		{
			await Task.Delay(TimeSpan.FromSeconds(durationSeconds), ct);
			await StopAsync(jobId);
		}
		catch (OperationCanceledException)
		{
		}
	}

	private static async Task CaptureAsync(ActiveRecording recording)
	{
		using Bitmap bitmap = new Bitmap(recording.Width, recording.Height, PixelFormat.Format24bppRgb);
		using Graphics graphics = Graphics.FromImage(bitmap);
		TimeSpan frameInterval = TimeSpan.FromSeconds(1.0 / (double)recording.FramesPerSecond);
		Stopwatch clock = Stopwatch.StartNew();
		TimeSpan nextFrame = TimeSpan.Zero;
		try
		{
			while (!recording.Cancellation.IsCancellationRequested)
			{
				graphics.CopyFromScreen(recording.Left, recording.Top, 0, 0, new System.Drawing.Size(recording.Width, recording.Height));
				using Mat frame = bitmap.ToMat();
				recording.Writer.Write(frame);
				nextFrame += frameInterval;
				TimeSpan timeSpan = nextFrame - clock.Elapsed;
				if (timeSpan > TimeSpan.Zero)
				{
					await Task.Delay(timeSpan, recording.Cancellation.Token);
				}
				else if (timeSpan < -frameInterval)
				{
					nextFrame = clock.Elapsed;
				}
			}
		}
		catch (OperationCanceledException)
		{
		}
		finally
		{
			recording.Writer.Release();
			recording.Writer.Dispose();
		}
	}
}
