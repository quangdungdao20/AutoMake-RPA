namespace AutoMake.Abstractions.Models;

public class SmtpSettings
{
	public string Host { get; set; } = "smtp.example.com";

	public int Port { get; set; } = 25;

	public string Username { get; set; } = string.Empty;

	public string Password { get; set; } = string.Empty;

	public bool UseSsl { get; set; }

	public string FromAddress { get; set; } = string.Empty;

	public string FromName { get; set; } = "AutoMake";
}
