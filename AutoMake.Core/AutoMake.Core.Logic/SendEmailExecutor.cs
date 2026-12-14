using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Abstractions.Security;

namespace AutoMake.Core.Logic;

public class SendEmailExecutor(INotificationService notification, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.SendEmail;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string text = Resolve(step, "to");
		string subject = Resolve(step, "subject");
		string body = Resolve(step, "body");
		string text2 = Resolve(step, "attachments");
		if (string.IsNullOrWhiteSpace(text))
		{
			return StepResult.Fail(step.Id, step.Name, "Email 'to' is required");
		}
		List<string> attachments = (string.IsNullOrEmpty(text2) ? null : text2.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList());
		string text3 = Resolve(step, "smtpHost");
		SmtpOverride smtp = null;
		if (!string.IsNullOrEmpty(text3))
		{
			string s = Resolve(step, "smtpPort");
			smtp = new SmtpOverride
			{
				Host = text3,
				Port = (int.TryParse(s, out var result) ? result : 587),
				UseSsl = Resolve(step, "smtpUseSsl").Equals("true", StringComparison.OrdinalIgnoreCase),
				Username = Resolve(step, "smtpUsername"),
				Password = (CredentialStore.Read("Smtp", step.Id) ?? ""),
				FromAddress = Resolve(step, "fromEmail"),
				FromName = Resolve(step, "fromName")
			};
		}
		await notification.SendAsync(text, subject, body, attachments, smtp, ct);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	private string Resolve(WorkflowStep s, string key)
	{
		object value;
		return variables.Resolve((!s.Parameters.TryGetValue(key, out value)) ? "" : (value?.ToString() ?? ""));
	}
}
