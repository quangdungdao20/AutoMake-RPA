using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class ShutdownPcExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ShutdownPC;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("action", out value)) ? "Shutdown" : (value?.ToString() ?? "Shutdown"));
		object value2;
		string template = ((!step.Parameters.TryGetValue("delaySeconds", out value2)) ? "30" : (value2?.ToString() ?? "30"));
		object value4;
		string value3 = ((!step.Parameters.TryGetValue("force", out value4)) ? "true" : (value4?.ToString() ?? "true"));
		object value6;
		string value5 = variables.Resolve((!step.Parameters.TryGetValue("message", out value6)) ? "AutoMake: Shutting down PC..." : (value6?.ToString() ?? "AutoMake: Shutting down PC..."));
		int.TryParse(variables.Resolve(template), out var result);
		if (result < 0)
		{
			result = 0;
		}
		bool.TryParse(value3, out var result2);
		switch (text.ToLowerInvariant())
		{
		case "restart":
		{
			string arguments2 = $"/r /t {result} {(result2 ? "/f" : "")} /c \"{value5}\"";
			Process.Start(new ProcessStartInfo("shutdown", arguments2)
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
			break;
		}
		case "sleep":
			Process.Start(new ProcessStartInfo("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0")
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
			break;
		case "signout":
		{
			string arguments3 = "/l " + (result2 ? "/f" : "");
			Process.Start(new ProcessStartInfo("shutdown", arguments3)
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
			break;
		}
		default:
		{
			string arguments = $"/s /t {result} {(result2 ? "/f" : "")} /c \"{value5}\"";
			Process.Start(new ProcessStartInfo("shutdown", arguments)
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
			break;
		}
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		stepResult.Outputs["_debug"] = $"Executed {text} (Delay: {result}s)";
		return Task.FromResult(stepResult);
	}
}
