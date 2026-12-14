using System.Runtime.InteropServices;

namespace AutoMake.Automation.Actions;

internal static class ExcelComRetry
{
	public static bool IsBusy(COMException ex)
	{
		uint hResult = (uint)ex.HResult;
		if (hResult == 2147549185u || hResult == 2147549450u)
		{
			return true;
		}
		return false;
	}
}
