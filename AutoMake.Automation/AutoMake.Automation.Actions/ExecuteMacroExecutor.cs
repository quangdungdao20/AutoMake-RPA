using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class ExecuteMacroExecutor(IVariableService variables) : IStepExecutor
{
	private const int SW_RESTORE = 9;

	public StepType SupportedType => StepType.ExecuteMacro;

	[DllImport("ole32.dll", PreserveSig = false)]
	private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid pclsid);

	[DllImport("oleaut32.dll", PreserveSig = false)]
	private static extern void GetActiveObject(ref Guid rclsid, nint pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint hWnd, int nCmdShow);

	private static object? GetActiveObjectHelper(string progId)
	{
		try
		{
			CLSIDFromProgID(progId, out var pclsid);
			GetActiveObject(ref pclsid, IntPtr.Zero, out object ppunk);
			return ppunk;
		}
		catch
		{
			return null;
		}
	}

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		ct.ThrowIfCancellationRequested();
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		object value2;
		object value3;
		string filePath = variables.Resolve((step.Parameters.TryGetValue("filePath", out value) && !string.IsNullOrWhiteSpace(value?.ToString())) ? value.ToString() : ((step.Parameters.TryGetValue("FilePath", out value2) && !string.IsNullOrWhiteSpace(value2?.ToString())) ? value2.ToString() : ((step.Parameters.TryGetValue("path", out value3) && !string.IsNullOrWhiteSpace(value3?.ToString())) ? value3.ToString() : ""))).Trim();
		object value4;
		object value5;
		string macroName = variables.Resolve((step.Parameters.TryGetValue("macroName", out value4) && !string.IsNullOrWhiteSpace(value4?.ToString())) ? value4.ToString() : ((step.Parameters.TryGetValue("MacroName", out value5) && !string.IsNullOrWhiteSpace(value5?.ToString())) ? value5.ToString() : "")).Trim();
		if (string.IsNullOrEmpty(macroName))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Tên Macro (MacroName) không được để trống."));
		}
		object value6;
		object value7;
		string argsString = variables.Resolve((step.Parameters.TryGetValue("arguments", out value6) && value6 != null) ? value6.ToString() : ((step.Parameters.TryGetValue("Arguments", out value7) && value7 != null) ? value7.ToString() : "")).Trim();
		object value8;
		string outputVar = variables.Resolve((step.Parameters.TryGetValue("outputVariable", out value8) && !string.IsNullOrWhiteSpace(value8?.ToString())) ? value8.ToString() : "macroResult").Trim();
		if (!string.IsNullOrEmpty(filePath) && !File.Exists(filePath))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Không tìm thấy file Excel tại đường dẫn: " + filePath));
		}
		StepResult stepResult = null;
		Thread thread = new Thread((ThreadStart)delegate
		{
			dynamic val = null;
			COMException ex3 = default(COMException);
			try
			{
				dynamic val2 = null;
				if (!string.IsNullOrEmpty(filePath))
				{
					string fullPath = Path.GetFullPath(filePath);
					string fileName = Path.GetFileName(filePath);
					object activeObjectHelper = GetActiveObjectHelper("Excel.Application");
					if (activeObjectHelper != null)
					{
						val = activeObjectHelper;
						try
						{
							foreach (dynamic item in val.Workbooks)
							{
								try
								{
									string a = item.FullName?.ToString() ?? "";
									string a2 = item.Name?.ToString() ?? "";
									if (string.Equals(a, fullPath, StringComparison.OrdinalIgnoreCase) || string.Equals(a2, fileName, StringComparison.OrdinalIgnoreCase))
									{
										val2 = item;
										break;
									}
								}
								catch
								{
								}
							}
						}
						catch
						{
						}
						if (val2 == null)
						{
							try
							{
								val.AutomationSecurity = 1;
							}
							catch
							{
							}
							context.LiveLog?.Invoke("[ExecuteMacro] Opening workbook '" + fileName + "' in running Excel instance...");
							val2 = val.Workbooks.Open(fullPath);
						}
					}
					else
					{
						context.LiveLog?.Invoke("[ExecuteMacro] Starting Excel application to open '" + fileName + "'...");
						Type typeFromProgID = Type.GetTypeFromProgID("Excel.Application");
						if (typeFromProgID == null)
						{
							stepResult = StepResult.Fail(step.Id, step.Name, "Không tìm thấy Microsoft Excel (Excel.Application) trên máy tính này.");
							return;
						}
						val = Activator.CreateInstance(typeFromProgID);
						try
						{
							val.AutomationSecurity = 1;
						}
						catch
						{
						}
						val.Visible = true;
						val2 = val.Workbooks.Open(fullPath);
					}
				}
				else
				{
					object activeObjectHelper2 = GetActiveObjectHelper("Excel.Application");
					if (activeObjectHelper2 == null)
					{
						stepResult = StepResult.Fail(step.Id, step.Name, "Không tìm thấy ứng dụng Excel đang chạy trên máy. Vui lòng mở file Excel chứa Macro hoặc chọn đường dẫn file Excel trong cài đặt.");
						return;
					}
					val = activeObjectHelper2;
					try
					{
						val2 = val.ActiveWorkbook;
					}
					catch
					{
					}
					if (val2 == null)
					{
						stepResult = StepResult.Fail(step.Id, step.Name, "Excel đang mở nhưng không có file (workbook) nào đang kích hoạt ở cửa sổ hiện tại.");
						return;
					}
				}
				try
				{
					val2.Activate();
				}
				catch
				{
				}
				try
				{
					nint num = (nint)val.Hwnd;
					if (num != IntPtr.Zero)
					{
						ShowWindow(num, 9);
						SetForegroundWindow(num);
					}
				}
				catch
				{
				}
				string text = "";
				try
				{
					text = val2.Name?.ToString() ?? "";
				}
				catch
				{
				}
				context.LiveLog?.Invoke($"[ExecuteMacro] Running macro '{macroName}' in workbook '{text}'...");
				List<object> list = new List<object>();
				string text2 = macroName;
				if (!string.IsNullOrEmpty(text) && !macroName.Contains('!'))
				{
					text2 = "'" + text + "'!" + macroName;
				}
				list.Add(text2);
				if (!string.IsNullOrEmpty(argsString))
				{
					string[] array = argsString.Split(',');
					for (int i = 0; i < array.Length; i++)
					{
						string text3 = array[i].Trim();
						double result2;
						bool result3;
						if (int.TryParse(text3, out var result))
						{
							list.Add(result);
						}
						else if (double.TryParse(text3, NumberStyles.Any, CultureInfo.InvariantCulture, out result2))
						{
							list.Add(result2);
						}
						else if (bool.TryParse(text3, out result3))
						{
							list.Add(result3);
						}
						else if (text3.Length >= 2 && ((text3.StartsWith('"') && text3.EndsWith('"')) || (text3.StartsWith('\'') && text3.EndsWith('\''))))
						{
							list.Add(text3.Substring(1, text3.Length - 2));
						}
						else
						{
							list.Add(text3);
						}
					}
				}
				object obj9 = null;
				try
				{
					obj9 = InvokeExcelRun(val, list.ToArray());
				}
				catch (Exception ex)
				{
					if (!(text2 != macroName))
					{
						throw;
					}
					try
					{
						list[0] = macroName;
						obj9 = InvokeExcelRun(val, list.ToArray());
					}
					catch
					{
						throw ex;
					}
				}
				sw.Stop();
				Dictionary<string, object> outputs = new Dictionary<string, object>
				{
					[outputVar] = obj9?.ToString() ?? "",
					["macroName"] = macroName,
					["workbookName"] = text,
					["filePath"] = filePath
				};
				variables.Set(outputVar, obj9?.ToString() ?? "");
				context.Variables[outputVar] = obj9?.ToString() ?? "";
				context.LiveLog?.Invoke($"[ExecuteMacro] Macro '{macroName}' in '{text}' executed successfully in {sw.ElapsedMilliseconds}ms.");
				StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				stepResult2.Outputs = outputs;
				stepResult = stepResult2;
			}
			catch (TargetInvocationException ex2) when (((Func<bool>)delegate
			{
				// Could not convert BlockContainer to single expression
				ex3 = ex2.InnerException as COMException;
				return ex3 != null;
			}).Invoke())
			{
				uint errorCode = (uint)ex3.ErrorCode;
				string error = errorCode switch
				{
					2148189298u => "Excel đang ở chế độ chỉnh sửa ô (Edit mode) hoặc đang mở hộp thoại modal. Vui lòng nhấn Enter hoặc Esc trên Excel để thoát chế độ sửa ô rồi chạy lại.", 
					2148140012u => "Không thể chạy Macro '" + macroName + "'. Vui lòng kiểm tra lại tên Macro và đảm bảo file Excel hỗ trợ Macro (.xlsm, .xlsb, .xls) và đã bật 'Enable Content/Enable Macros'.", 
					_ => $"Lỗi COM Excel khi chạy Macro '{macroName}': {ex3.Message} (0x{errorCode:X8})", 
				};
				stepResult = StepResult.Fail(step.Id, step.Name, error);
			}
			catch (COMException ex4)
			{
				uint errorCode2 = (uint)ex4.ErrorCode;
				string error2 = errorCode2 switch
				{
					2148189298u => "Excel đang ở chế độ chỉnh sửa ô (Edit mode) hoặc đang mở hộp thoại modal. Vui lòng nhấn Enter hoặc Esc trên Excel để thoát chế độ sửa ô rồi chạy lại.", 
					2148140012u => "Không thể chạy Macro '" + macroName + "'. Vui lòng kiểm tra lại tên Macro và đảm bảo file Excel hỗ trợ Macro (.xlsm, .xlsb, .xls) và đã bật 'Enable Content/Enable Macros'.", 
					_ => $"Lỗi COM Excel khi chạy Macro '{macroName}': {ex4.Message} (0x{errorCode2:X8})", 
				};
				stepResult = StepResult.Fail(step.Id, step.Name, error2);
			}
			catch (Exception ex5)
			{
				stepResult = StepResult.Fail(step.Id, step.Name, "Lỗi khi thực thi Macro '" + macroName + "': " + ex5.Message);
			}
			finally
			{
				if (val != null)
				{
					try
					{
						Marshal.ReleaseComObject(val);
					}
					catch
					{
					}
				}
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();
		return Task.FromResult(stepResult ?? StepResult.Fail(step.Id, step.Name, "Thực thi Macro không xác định kết quả."));
	}

	private static object? InvokeExcelRun(object excel, object[] args)
	{
		return excel.GetType().InvokeMember("Run", BindingFlags.InvokeMethod, null, excel, args);
	}
}
