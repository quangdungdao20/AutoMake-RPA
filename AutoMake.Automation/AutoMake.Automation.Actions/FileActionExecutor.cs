using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class FileActionExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ReadFile;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		try
		{
			return step.Type switch
			{
				StepType.ReadFile => HandleRead(step, sw), 
				StepType.WriteFile => HandleWrite(step, sw, append: false), 
				StepType.AppendFile => HandleWrite(step, sw, append: true), 
				_ => Task.FromResult(StepResult.Fail(step.Id, step.Name, $"Unhandled file step: {step.Type}")), 
			};
		}
		catch (Exception ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, ex.Message, ex));
		}
	}

	private Task<StepResult> HandleRead(WorkflowStep s, Stopwatch sw)
	{
		string text = Resolve(s, "path");
		string text2 = Get(s, "variableName", "fileContent");
		if (!File.Exists(text))
		{
			return Task.FromResult(StepResult.Fail(s.Id, s.Name, "File not found: " + text));
		}
		string value = File.ReadAllText(text, GetEncoding(s));
		variables.Set(text2, value);
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs[text2] = value;
		return Task.FromResult(stepResult);
	}

	private Task<StepResult> HandleWrite(WorkflowStep s, Stopwatch sw, bool append)
	{
		string path = Resolve(s, "path");
		string contents = Resolve(s, "content");
		Encoding encoding = GetEncoding(s);
		string directoryName = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		if (append)
		{
			File.AppendAllText(path, contents, encoding);
		}
		else
		{
			File.WriteAllText(path, contents, encoding);
		}
		return Task.FromResult(StepResult.Ok(s.Id, s.Name, sw.Elapsed));
	}

	private string Resolve(WorkflowStep s, string key)
	{
		object value;
		return variables.Resolve((!s.Parameters.TryGetValue(key, out value)) ? "" : (value?.ToString() ?? ""));
	}

	private static string Get(WorkflowStep s, string key, string def)
	{
		if (!s.Parameters.TryGetValue(key, out object value))
		{
			return def;
		}
		return value?.ToString() ?? def;
	}

	private static Encoding GetEncoding(WorkflowStep s)
	{
		string text = Get(s, "encoding", "UTF-8").ToUpperInvariant();
		if (!(text == "UTF-16"))
		{
			if (text == "ASCII")
			{
				return Encoding.ASCII;
			}
			return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
		}
		return Encoding.Unicode;
	}
}
