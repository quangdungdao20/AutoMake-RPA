using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Notifications;

public class EmailNotificationService(AppSettings settings) : INotificationService
{
	public async Task SendAsync(string to, string subject, string body, List<string>? attachments = null, SmtpOverride? smtp = null, CancellationToken ct = default(CancellationToken))
	{
		string text = smtp?.Host;
		bool flag = text != null && text.Length > 0;
		string environmentVariable = Environment.GetEnvironmentVariable("EMAIL_USER");
		string environmentVariable2 = Environment.GetEnvironmentVariable("EMAIL_PASS");
		string environmentVariable3 = Environment.GetEnvironmentVariable("SMTP_HOST");
		string environmentVariable4 = Environment.GetEnvironmentVariable("SMTP_PORT");
		string environmentVariable5 = Environment.GetEnvironmentVariable("SMTP_SECURE");
		string text2 = (flag ? smtp.Host : FirstNonEmpty(environmentVariable3, settings.Smtp.Host));
		int result;
		int port = (flag ? smtp.Port : (int.TryParse(environmentVariable4, out result) ? result : settings.Smtp.Port));
		bool result2;
		bool flag2 = (flag ? smtp.UseSsl : (bool.TryParse(environmentVariable5, out result2) ? result2 : settings.Smtp.UseSsl));
		string username = (flag ? FirstNonEmpty(smtp.Username, environmentVariable, settings.Smtp.Username) : FirstNonEmpty(environmentVariable, settings.Smtp.Username));
		string password = (flag ? FirstNonEmpty(smtp.Password, environmentVariable2, settings.Smtp.Password) : FirstNonEmpty(environmentVariable2, settings.Smtp.Password));
		string fromAddress = (flag ? FirstNonEmpty(smtp.FromAddress, settings.Smtp.FromAddress, username) : FirstNonEmpty(settings.Smtp.FromAddress, username));
		string fromName = (flag ? FirstNonEmpty(smtp.FromName, settings.Smtp.FromName) : settings.Smtp.FromName);
		if (string.IsNullOrEmpty(text2))
		{
			return;
		}
		MimeMessage msg = CreateMessage(fromName, fromAddress, to, subject, body, attachments);
		using SmtpClient client = new SmtpClient();
		await client.ConnectAsync(text2, port, flag2 ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
		if (!string.IsNullOrEmpty(username))
		{
			await client.AuthenticateAsync(username, password, ct);
		}
		await client.SendAsync(FormatOptions.Default, new SendRequest(msg), ct);
		await client.DisconnectAsync(quit: true, ct);
	}

	public static MimeMessage CreateMessage(string fromName, string fromAddress, string to, string subject, string body, List<string>? attachments = null)
	{
		if (string.IsNullOrWhiteSpace(to))
		{
			throw new ArgumentException("Recipient address is required.", "to");
		}
		MimeMessage mimeMessage = new MimeMessage();
		if (!string.IsNullOrWhiteSpace(fromAddress))
		{
			mimeMessage.From.Add(new MailboxAddress(fromName ?? string.Empty, fromAddress));
		}
		string[] array = to.Split(new char[2] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text in array)
		{
			if (MailboxAddress.TryParse(text, out var mailbox))
			{
				mimeMessage.To.Add(mailbox);
			}
			else
			{
				mimeMessage.To.Add(MailboxAddress.Parse(text));
			}
		}
		if (mimeMessage.To.Count == 0)
		{
			throw new FormatException("Email 'to' must contain at least one valid recipient address.");
		}
		mimeMessage.Subject = subject ?? string.Empty;
		BodyBuilder bodyBuilder = new BodyBuilder
		{
			HtmlBody = (body ?? string.Empty)
		};
		if (attachments != null)
		{
			foreach (string item in attachments.Where(File.Exists))
			{
				bodyBuilder.Attachments.Add(item);
			}
		}
		mimeMessage.Body = bodyBuilder.ToMessageBody();
		return mimeMessage;
	}

	private static string FirstNonEmpty(params string?[] values)
	{
		return values.FirstOrDefault((string value) => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
	}

	public Task NotifyJobCompleteAsync(JobContext context, CancellationToken ct = default(CancellationToken))
	{
		if (!context.Workflow.Settings.NotifyOnComplete)
		{
			return Task.CompletedTask;
		}
		string notifyEmail = context.Workflow.Settings.NotifyEmail;
		if (string.IsNullOrEmpty(notifyEmail))
		{
			return Task.CompletedTask;
		}
		return SendAsync(notifyEmail, "✅ AutoMake Job Completed: " + context.WorkflowName, $"<h3>Job Completed</h3><p>Workflow: <b>{context.WorkflowName}</b></p><p>Duration: {context.Elapsed.TotalSeconds:F1}s</p><p>Steps: {context.StepResults.Count}</p>", null, null, ct);
	}

	public Task NotifyJobFailedAsync(JobContext context, string error, CancellationToken ct = default(CancellationToken))
	{
		if (!context.Workflow.Settings.NotifyOnFailure)
		{
			return Task.CompletedTask;
		}
		string notifyEmail = context.Workflow.Settings.NotifyEmail;
		if (string.IsNullOrEmpty(notifyEmail))
		{
			return Task.CompletedTask;
		}
		return SendAsync(notifyEmail, "❌ AutoMake Job Failed: " + context.WorkflowName, $"<h3>Job Failed</h3><p>Workflow: <b>{context.WorkflowName}</b></p><p>Error: {error}</p><p>Duration: {context.Elapsed.TotalSeconds:F1}s</p>", null, null, ct);
	}
}
