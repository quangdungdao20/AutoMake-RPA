using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class RunCommandExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.RunCommand;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("shell", out value)) ? "cmd" : (value?.ToString() ?? "cmd"));
		object value2;
		string text2 = variables.Resolve((!step.Parameters.TryGetValue("command", out value2)) ? "" : (value2?.ToString() ?? ""));
		object value3;
		string text3 = variables.Resolve((!step.Parameters.TryGetValue("workingDirectory", out value3)) ? "" : (value3?.ToString() ?? ""));
		object value4;
		string outVar = ((!step.Parameters.TryGetValue("outputVariable", out value4)) ? "" : (value4?.ToString() ?? ""));
		object value5;
		string errVar = ((!step.Parameters.TryGetValue("errorVariable", out value5)) ? "" : (value5?.ToString() ?? ""));
		object value6;
		string exitVar = ((!step.Parameters.TryGetValue("exitCodeVariable", out value6)) ? "" : (value6?.ToString() ?? ""));
		object value7;
		bool failOnErr = !step.Parameters.TryGetValue("failOnError", out value7) || value7?.ToString() != "false";
		if (string.IsNullOrWhiteSpace(text2))
		{
			return StepResult.Fail(step.Id, step.Name, "Lệnh (command) không được để trống");
		}
		bool isPs = text.Equals("powershell", StringComparison.OrdinalIgnoreCase) || text.Equals("pwsh", StringComparison.OrdinalIgnoreCase);
		(string, string) tuple;
		switch (text.ToLowerInvariant())
		{
		case "powershell":
		case "pwsh":
			tuple = BuildPsArgs(text, text2);
			break;
		case "bash":
			tuple = ("bash", "-c \"" + text2.Replace("\"", "\\\"") + "\"");
			break;
		default:
			tuple = ("cmd.exe", "/d /c chcp 65001 >nul & " + text2);
			break;
		}
		(string, string) tuple2 = tuple;
		string item = tuple2.Item1;
		string item2 = tuple2.Item2;
		ProcessStartInfo processStartInfo = new ProcessStartInfo(item, item2)
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8
		};
		if (!string.IsNullOrWhiteSpace(text3) && Directory.Exists(text3))
		{
			processStartInfo.WorkingDirectory = text3;
		}
		using Process process = Process.Start(processStartInfo) ?? throw new InvalidOperationException("Không thể khởi động tiến trình: " + item);
		Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
		Task<string> stderrTask = process.StandardError.ReadToEndAsync(ct);
		await process.WaitForExitAsync(ct);
		string stdout = (await stdoutTask).TrimEnd();
		string text4 = (await stderrTask).TrimEnd();
		if (isPs)
		{
			text4 = StripClixml(text4);
		}
		if (!string.IsNullOrEmpty(outVar))
		{
			variables.Set(outVar, stdout);
		}
		if (!string.IsNullOrEmpty(errVar))
		{
			variables.Set(errVar, text4);
		}
		if (!string.IsNullOrEmpty(exitVar))
		{
			variables.Set(exitVar, process.ExitCode);
		}
		string value8 = $"Exit {process.ExitCode}" + ((stdout.Length > 0) ? (": " + stdout.Substring(0, Math.Min(120, stdout.Length))) : "");
		if (process.ExitCode != 0 && failOnErr)
		{
			return StepResult.Fail(step.Id, step.Name, $"Command exited with code {process.ExitCode}" + ((text4.Length > 0) ? (": " + text4.Substring(0, Math.Min(300, text4.Length))) : ""));
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = value8;
		return stepResult;
	}

	private static (string exe, string args) BuildPsArgs(string shell, string command)
	{
		string text = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue';$ErrorActionPreference='Stop';" + command));
		return (exe: shell.Equals("pwsh", StringComparison.OrdinalIgnoreCase) ? "pwsh.exe" : "powershell.exe", args: "-NoProfile -NonInteractive -EncodedCommand " + text);
	}

	private static string StripClixml(string stderr)
	{
		if (!stderr.TrimStart().StartsWith("#< CLIXML", StringComparison.OrdinalIgnoreCase))
		{
			return stderr;
		}
		MatchCollection matchCollection = Regex.Matches(stderr, "<S S=\"Error\">(.*?)</S>", RegexOptions.Singleline);
		if (matchCollection.Count == 0)
		{
			return "";
		}
		return string.Join("\n", from m in matchCollection
			select m.Groups[1].Value.Replace("_x000D_", "").Replace("_x000A_", "\n").Replace("&amp;", "&")
				.Replace("&lt;", "<")
				.Replace("&gt;", ">")
				.Replace("&quot;", "\"") into s
			where !string.IsNullOrWhiteSpace(s)
			select s).Trim();
	}
}
