using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace AutoMake.Automation.Web;

/// <summary>Records network traffic for one browser context and protects the export for the current Windows user.</summary>
public sealed class NetworkCapture
{
	private readonly IBrowserContext _context;
	private readonly string _path;
	private readonly int _maxBodyBytes;
	private readonly int _maxEntries;
	private readonly object _gate = new();
	private readonly List<object> _entries = new();
	private readonly List<Task> _pending = new();
	private bool _stopped;
	private int _omitted;

	public NetworkCapture(IBrowserContext context, string path, int maxBodyBytes, int maxEntries)
	{
		_context = context;
		_path = path;
		_maxBodyBytes = maxBodyBytes;
		_maxEntries = maxEntries;
		_context.RequestFinished += OnFinished;
		_context.RequestFailed += OnFailed;
	}

	public string Path => _path;

	public static async Task<string> ReadAsync(string path)
	{
		byte[] encrypted = await File.ReadAllBytesAsync(path);
		byte[] plaintext = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
		try { return System.Text.Encoding.UTF8.GetString(plaintext); }
		finally { CryptographicOperations.ZeroMemory(plaintext); }
	}

	private void OnFinished(object? sender, IRequest request) => Track(RecordAsync(request, null));

	private void OnFailed(object? sender, IRequest request) => Track(RecordAsync(request, request.Failure));

	private void Track(Task task)
	{
		lock (_gate)
		{
			if (!_stopped)
			{
				_pending.Add(task);
			}
		}
		_ = task.ContinueWith(_ =>
		{
			lock (_gate) { _pending.Remove(task); }
		}, TaskScheduler.Default);
	}

	private async Task RecordAsync(IRequest request, string? failure)
	{
		try
		{
			IResponse? response = failure == null ? await request.ResponseAsync() : null;
			var entry = new
			{
				TimeUtc = DateTime.UtcNow,
				request.Url,
				request.Method,
				request.ResourceType,
				RequestHeaders = await request.AllHeadersAsync(),
				RequestBody = Limit(request.PostDataBuffer),
				Status = response?.Status,
				ResponseHeaders = response == null ? null : await response.AllHeadersAsync(),
				ResponseBody = response == null ? null : Limit(await response.BodyAsync()),
				Failure = failure
			};
			lock (_gate)
			{
				if (_entries.Count < _maxEntries) _entries.Add(entry);
				else _omitted++;
			}
		}
		catch (Exception ex)
		{
			lock (_gate)
			{
				if (_entries.Count < _maxEntries) _entries.Add(new { TimeUtc = DateTime.UtcNow, request.Url, Error = ex.Message });
				else _omitted++;
			}
		}
	}

	private object? Limit(byte[]? bytes) => bytes == null ? null : new
	{
		Base64 = Convert.ToBase64String(bytes, 0, Math.Min(bytes.Length, _maxBodyBytes)),
		OriginalLength = bytes.Length,
		Truncated = bytes.Length > _maxBodyBytes
	};

	public async Task<int> StopAsync()
	{
		Task[] pending;
		lock (_gate)
		{
			if (_stopped) return _entries.Count;
			_stopped = true;
			_context.RequestFinished -= OnFinished;
			_context.RequestFailed -= OnFailed;
			pending = _pending.ToArray();
		}
		await Task.WhenAll(pending);
		var cookies = await _context.CookiesAsync();
		object[] entries;
		int omitted;
		lock (_gate) { entries = _entries.ToArray(); omitted = _omitted; }
		byte[] plaintext = JsonSerializer.SerializeToUtf8Bytes(new
		{
			Format = "AutoMake.NetworkCapture.v1",
			SavedAtUtc = DateTime.UtcNow,
			Entries = entries,
			OmittedEntries = omitted,
			Cookies = cookies.Select(c => new { c.Name, c.Value, c.Domain, c.Path, c.Expires, c.HttpOnly, c.Secure, c.SameSite })
		});
		try
		{
			byte[] encrypted = ProtectedData.Protect(plaintext, null, DataProtectionScope.CurrentUser);
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(_path))!);
			await File.WriteAllBytesAsync(_path, encrypted);
			return entries.Length;
		}
		finally { CryptographicOperations.ZeroMemory(plaintext); }
	}
}
