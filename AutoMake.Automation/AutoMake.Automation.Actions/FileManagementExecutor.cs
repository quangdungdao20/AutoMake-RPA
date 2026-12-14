using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class FileManagementExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.DeleteFile;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		try
		{
			return step.Type switch
			{
				StepType.DeleteFile => HandleDeleteFile(step, sw), 
				StepType.CopyFile => HandleCopyFile(step, sw), 
				StepType.MoveFile => HandleMoveFile(step, sw), 
				StepType.CreateFolder => HandleCreateFolder(step, sw), 
				StepType.DeleteFolder => HandleDeleteFolder(step, sw), 
				StepType.ListFiles => HandleListFiles(step, sw), 
				StepType.FileExists => HandleFileExists(step, sw), 
				StepType.FolderExists => HandleFolderExists(step, sw), 
				StepType.GetFileInfo => HandleGetFileInfo(step, sw), 
				_ => Task.FromResult(StepResult.Fail(step.Id, step.Name, $"Unhandled: {step.Type}")), 
			};
		}
		catch (Exception ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, ex.Message, ex));
		}
	}

	private Task<StepResult> HandleDeleteFile(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "path");
		bool flag = GetBool(s, "ignoreNotFound", def: true);
		if (File.Exists(text))
		{
			File.Delete(text);
			return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
		}
		if (Directory.Exists(text))
		{
			try
			{
				string[] files = Directory.GetFiles(text);
				for (int i = 0; i < files.Length; i++)
				{
					File.Delete(files[i]);
				}
				files = Directory.GetDirectories(text);
				for (int i = 0; i < files.Length; i++)
				{
					Directory.Delete(files[i], recursive: true);
				}
			}
			catch (Exception ex)
			{
				return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Failed to empty directory '" + text + "': " + ex.Message, ex));
			}
			return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
		}
		if (flag)
		{
			return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
		}
		return Task.FromResult(StepResult.Fail(s.Id, s.Name, "File or folder not found: " + text));
	}

	private Task<StepResult> HandleCopyFile(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "source");
		string text2 = Resolve(s, "destination");
		bool overwrite = GetBool(s, "overwrite", def: true);
		if (!File.Exists(text))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Source not found: " + text));
		}
		string directoryName = Path.GetDirectoryName(text2);
		if (!string.IsNullOrEmpty(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		File.Copy(text, text2, overwrite);
		return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
	}

	private Task<StepResult> HandleMoveFile(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "source");
		string text2 = Resolve(s, "destination");
		bool flag = GetBool(s, "overwrite", def: true);
		if (string.IsNullOrWhiteSpace(text))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Source path is empty."));
		}
		if (string.IsNullOrWhiteSpace(text2))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Destination path is empty."));
		}
		bool flag2 = Directory.Exists(text2);
		bool flag3 = text2.EndsWith(Path.DirectorySeparatorChar.ToString());
		bool flag4 = text2.EndsWith(Path.AltDirectorySeparatorChar.ToString());
		bool flag5 = !Path.HasExtension(text2) && !File.Exists(text2);
		bool flag6 = flag2 || flag3 || flag4 || flag5;
		if (Directory.Exists(text) && !flag6)
		{
			string[] files = Directory.GetFiles(text);
			if (files.Length == 0)
			{
				return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Source is a folder but contains no files to move: " + text));
			}
			text = files[0];
		}
		string fileName = Path.GetFileName(text);
		if (string.IsNullOrEmpty(fileName))
		{
			fileName = Path.GetFileName(text.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			if (string.IsNullOrEmpty(fileName))
			{
				return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Invalid source path."));
			}
		}
		string text3 = (flag6 ? Path.Combine(text2, fileName) : text2);
		try
		{
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "automake_crash.log");
			string contents = $"\n[{DateTime.Now:HH:mm:ss}] [MOVEFILE DEBUG]\n  source: '{text}'\n  dest: '{text2}'\n  sourceName: '{fileName}'\n  cond1 (DirExists): {flag2}\n  cond2 (EndsWithSep1): {flag3}\n  cond3 (EndsWithSep2): {flag4}\n  cond4 (NoExtAndNoFile): {flag5}\n  isDestFolder: {flag6}\n  targetPath: '{text3}'\n";
			File.AppendAllText(path, contents);
		}
		catch
		{
		}
		if (File.Exists(text))
		{
			string directoryName = Path.GetDirectoryName(text3);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			if (flag && File.Exists(text3))
			{
				File.Delete(text3);
			}
			try
			{
				File.Move(text, text3);
			}
			catch (IOException ex) when (ex.Message.Contains("identical roots", StringComparison.OrdinalIgnoreCase) || ex.HResult == -2147024879)
			{
				File.Copy(text, text3, overwrite: true);
				File.Delete(text);
			}
			return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
		}
		if (Directory.Exists(text))
		{
			string directoryName2 = Path.GetDirectoryName(text3);
			if (!string.IsNullOrEmpty(directoryName2))
			{
				Directory.CreateDirectory(directoryName2);
			}
			if (Directory.Exists(text3))
			{
				if (!flag)
				{
					return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Destination folder already exists: " + text3));
				}
				Directory.Delete(text3, recursive: true);
			}
			try
			{
				Directory.Move(text, text3);
			}
			catch (IOException ex2) when (ex2.Message.Contains("identical roots", StringComparison.OrdinalIgnoreCase) || ex2.HResult == -2147024879)
			{
				CopyDirectoryRecursive(text, text3);
				Directory.Delete(text, recursive: true);
			}
			return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
		}
		return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Source not found: " + text));
	}

	private static void CopyDirectoryRecursive(string sourceDir, string destDir)
	{
		Directory.CreateDirectory(destDir);
		string[] files = Directory.GetFiles(sourceDir);
		foreach (string text in files)
		{
			string destFileName = Path.Combine(destDir, Path.GetFileName(text));
			File.Copy(text, destFileName, overwrite: true);
		}
		files = Directory.GetDirectories(sourceDir);
		foreach (string text2 in files)
		{
			string destDir2 = Path.Combine(destDir, Path.GetFileName(text2));
			CopyDirectoryRecursive(text2, destDir2);
		}
	}

	private Task<StepResult> HandleCreateFolder(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "path");
		if (string.IsNullOrWhiteSpace(text))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Path is required."));
		}
		Directory.CreateDirectory(text);
		return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
	}

	private Task<StepResult> HandleDeleteFolder(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "path");
		bool recursive = GetBool(s, "recursive", def: false);
		bool flag = GetBool(s, "ignoreNotFound", def: true);
		if (!Directory.Exists(text))
		{
			if (flag)
			{
				return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
			}
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Folder not found: " + text));
		}
		Directory.Delete(text, recursive);
		return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
	}

	private Task<StepResult> HandleListFiles(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "path");
		string searchPattern = Get(s, "pattern", "*");
		bool flag = GetBool(s, "recursive", def: false);
		string text2 = Get(s, "outputVariable", "fileList");
		string text3 = Get(s, "countVariable", "fileCount");
		if (!Directory.Exists(text))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "Folder not found: " + text));
		}
		SearchOption searchOption = (flag ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
		string[] files = Directory.GetFiles(text, searchPattern, searchOption);
		string value = JsonSerializer.Serialize(files);
		variables.Set(text2, value);
		variables.Set(text3, files.Length.ToString());
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs[text2] = value;
		stepResult.Outputs[text3] = files.Length.ToString();
		return Task.FromResult(stepResult);
	}

	private Task<StepResult> HandleFileExists(WorkflowStep s, Stopwatch sw)
	{
		string path = Resolve(s, "path");
		string text = Get(s, "outputVariable", "fileExists");
		bool flag = File.Exists(path);
		variables.Set(text, flag ? "true" : "false");
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs[text] = (flag ? "true" : "false");
		return Task.FromResult(stepResult);
	}

	private Task<StepResult> HandleFolderExists(WorkflowStep s, Stopwatch sw)
	{
		string path = Resolve(s, "path");
		string text = Get(s, "outputVariable", "folderExists");
		bool flag = Directory.Exists(path);
		variables.Set(text, flag ? "true" : "false");
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs[text] = (flag ? "true" : "false");
		return Task.FromResult(stepResult);
	}

	private Task<StepResult> HandleGetFileInfo(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "path");
		string text2 = Get(s, "prefix", "file");
		if (!File.Exists(text))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "File not found: " + text));
		}
		FileInfo fileInfo = new FileInfo(text);
		Dictionary<string, string> obj = new Dictionary<string, string>
		{
			[text2 + "Name"] = fileInfo.Name,
			[text2 + "Extension"] = fileInfo.Extension,
			[text2 + "Directory"] = fileInfo.DirectoryName ?? "",
			[text2 + "SizeBytes"] = fileInfo.Length.ToString(),
			[text2 + "SizeKB"] = ((double)fileInfo.Length / 1024.0).ToString("F2"),
			[text2 + "SizeMB"] = ((double)fileInfo.Length / 1024.0 / 1024.0).ToString("F2"),
			[text2 + "Created"] = fileInfo.CreationTime.ToString("yyyy-MM-dd HH:mm:ss"),
			[text2 + "Modified"] = fileInfo.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")
		};
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		foreach (KeyValuePair<string, string> item in obj)
		{
			variables.Set(item.Key, item.Value);
			stepResult.Outputs[item.Key] = item.Value;
		}
		return Task.FromResult(stepResult);
	}

	private string Resolve(WorkflowStep s, string key)
	{
		object value;
		return variables.Resolve((!s.Parameters.TryGetValue(key, out value)) ? "" : (value?.ToString() ?? "")).Trim().Trim('"', '\'');
	}

	private static string Get(WorkflowStep s, string key, string def)
	{
		if (!s.Parameters.TryGetValue(key, out object value))
		{
			return def;
		}
		return value?.ToString() ?? def;
	}

	private static bool GetBool(WorkflowStep s, string key, bool def)
	{
		if (!s.Parameters.TryGetValue(key, out object value))
		{
			return def;
		}
		if (value == null)
		{
			return false;
		}
		return value.ToString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
	}
}
