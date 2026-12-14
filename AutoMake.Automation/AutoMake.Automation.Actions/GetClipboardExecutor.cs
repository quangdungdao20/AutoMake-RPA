using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class GetClipboardExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.GetClipboard;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string name = ((!step.Parameters.TryGetValue("variableName", out value)) ? "clipboardText" : (value?.ToString() ?? "clipboardText"));
		string text = "";
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				text = Clipboard.GetText();
			}
			catch
			{
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();
		variables.Set(name, text);
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
