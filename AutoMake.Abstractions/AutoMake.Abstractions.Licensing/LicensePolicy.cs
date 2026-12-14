using System;

namespace AutoMake.Abstractions.Licensing;

public static class LicensePolicy
{
	public static bool IsExpired(DateTimeOffset activatedUtc, DateTimeOffset lastOpenedUtc, DateTimeOffset currentUtc)
	{
		if (!(currentUtc >= activatedUtc.AddYears(1)))
		{
			return currentUtc >= lastOpenedUtc.AddMonths(2);
		}
		return true;
	}
}
