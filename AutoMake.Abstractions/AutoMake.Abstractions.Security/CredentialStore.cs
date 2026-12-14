using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace AutoMake.Abstractions.Security;

public static class CredentialStore
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct Credential
	{
		public int Flags;

		public int Type;

		public string TargetName;

		public string? Comment;

		public long LastWritten;

		public int CredentialBlobSize;

		public nint CredentialBlob;

		public int Persist;

		public int AttributeCount;

		public nint Attributes;

		public string? TargetAlias;

		public string UserName;
	}

	private const int CredentialTypeGeneric = 1;

	private const int CredentialPersistLocalMachine = 2;

	public static string GetTarget(string category, string stepId)
	{
		return "AutoMake." + category + "." + stepId;
	}

	public static void Save(string category, string stepId, string password)
	{
		if (string.IsNullOrEmpty(password))
		{
			throw new ArgumentException("Password cannot be empty", "password");
		}
		byte[] bytes = Encoding.Unicode.GetBytes(password);
		nint num = Marshal.AllocCoTaskMem(bytes.Length);
		try
		{
			Marshal.Copy(bytes, 0, num, bytes.Length);
			Credential credential = new Credential
			{
				Type = 1,
				TargetName = GetTarget(category, stepId),
				CredentialBlobSize = bytes.Length,
				CredentialBlob = num,
				Persist = 2,
				UserName = Environment.UserName
			};
			if (!CredWrite(ref credential, 0))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not save password");
			}
		}
		finally
		{
			CryptographicOperations.ZeroMemory(bytes);
			Marshal.FreeCoTaskMem(num);
		}
	}

	public static string? Read(string category, string stepId)
	{
		if (!CredRead(GetTarget(category, stepId), 1, 0, out var credentialPointer))
		{
			int lastWin32Error = Marshal.GetLastWin32Error();
			if (lastWin32Error == 1168)
			{
				return null;
			}
			throw new Win32Exception(lastWin32Error, "Could not read password");
		}
		try
		{
			Credential credential = Marshal.PtrToStructure<Credential>(credentialPointer);
			if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0)
			{
				return null;
			}
			return Marshal.PtrToStringUni(credential.CredentialBlob, credential.CredentialBlobSize / 2);
		}
		finally
		{
			CredFree(credentialPointer);
		}
	}

	public static void Delete(string category, string stepId)
	{
		if (!CredDelete(GetTarget(category, stepId), 1, 0))
		{
			int lastWin32Error = Marshal.GetLastWin32Error();
			if (lastWin32Error != 1168)
			{
				throw new Win32Exception(lastWin32Error, "Could not delete password");
			}
		}
	}

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CredWriteW", SetLastError = true)]
	private static extern bool CredWrite(ref Credential credential, int flags);

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CredReadW", SetLastError = true)]
	private static extern bool CredRead(string target, int type, int flags, out nint credentialPointer);

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CredDeleteW", SetLastError = true)]
	private static extern bool CredDelete(string target, int type, int flags);

	[DllImport("advapi32.dll")]
	private static extern void CredFree(nint buffer);
}
