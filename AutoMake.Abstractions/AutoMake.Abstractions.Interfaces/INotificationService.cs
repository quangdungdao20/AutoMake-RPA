using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface INotificationService
{
	Task SendAsync(string to, string subject, string body, List<string>? attachments = null, SmtpOverride? smtp = null, CancellationToken ct = default(CancellationToken));

	Task NotifyJobCompleteAsync(JobContext context, CancellationToken ct = default(CancellationToken));

	Task NotifyJobFailedAsync(JobContext context, string error, CancellationToken ct = default(CancellationToken));
}
