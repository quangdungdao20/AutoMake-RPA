using System;
using System.Security.Cryptography;
using System.Text;

namespace AutoMake.Abstractions.Licensing;

public static class LicenseAdminCrypto
{
	private const int SaltLen = 16;

	private const int NonceLen = 12;

	private const int TagLen = 16;

	private const int Iterations = 100000;

	public static string Protect(byte[] privateKeyPkcs8, string password)
	{
		byte[] bytes = RandomNumberGenerator.GetBytes(16);
		byte[] bytes2 = RandomNumberGenerator.GetBytes(12);
		byte[] key = DeriveKey(password, bytes);
		byte[] array = new byte[privateKeyPkcs8.Length];
		byte[] array2 = new byte[16];
		using (AesGcm aesGcm = new AesGcm(key, 16))
		{
			aesGcm.Encrypt(bytes2, privateKeyPkcs8, array, array2);
		}
		byte[] array3 = new byte[44 + array.Length];
		Buffer.BlockCopy(bytes, 0, array3, 0, 16);
		Buffer.BlockCopy(bytes2, 0, array3, 16, 12);
		Buffer.BlockCopy(array2, 0, array3, 28, 16);
		Buffer.BlockCopy(array, 0, array3, 44, array.Length);
		return Convert.ToBase64String(array3);
	}

	public static byte[] Unprotect(string protectedB64, string password)
	{
		byte[] array = Convert.FromBase64String(protectedB64);
		byte[] salt = array.AsSpan(0, 16).ToArray();
		byte[] nonce = array.AsSpan(16, 12).ToArray();
		byte[] tag = array.AsSpan(28, 16).ToArray();
		byte[] array2 = array.AsSpan(44).ToArray();
		byte[] key = DeriveKey(password, salt);
		byte[] array3 = new byte[array2.Length];
		using AesGcm aesGcm = new AesGcm(key, 16);
		aesGcm.Decrypt(nonce, array2, tag, array3);
		return array3;
	}

	private static byte[] DeriveKey(string password, byte[] salt)
	{
		return Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, 100000, HashAlgorithmName.SHA256, 32);
	}
}
