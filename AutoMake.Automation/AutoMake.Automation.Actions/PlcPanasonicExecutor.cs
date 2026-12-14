using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Network;

namespace AutoMake.Automation.Actions;

public class PlcPanasonicExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.PlcPanasonic;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string op = Get(step, "operation", "ReadWord");
		int result;
		bool flag = !int.TryParse(Get(step, "station", "1"), out result);
		if (!flag)
		{
			bool flag2 = ((result < 0 || result > 99) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			result = 1;
		}
		if (!int.TryParse(Get(step, "timeoutMs", "3000"), out var result2) || result2 < 0)
		{
			result2 = 3000;
		}
		IMewtocolTransport transport = null;
		try
		{
			transport = BuildTransport(step, out string error);
			if (transport == null)
			{
				return StepResult.Fail(step.Id, step.Name, error);
			}
			MewtocolClient mewtocolClient = new MewtocolClient(transport, result, result2);
			string outVar = Get(step, "outputVariable", "plcValue");
			if (string.IsNullOrWhiteSpace(outVar))
			{
				outVar = "plcValue";
			}
			switch (op)
			{
			case "WriteWord":
			{
				MewtocolDevice device = MewtocolDevice.ParseWord(Get(step, "device", ""));
				ushort[] words = ParseWriteWords(Get(step, "value", ""), Get(step, "wordFormat", "Unsigned16"));
				if (words.Length == 0)
				{
					return StepResult.Fail(step.Id, step.Name, "Chưa nhập giá trị cần ghi");
				}
				await mewtocolClient.WriteWordsAsync(device, words, ct).ConfigureAwait(continueOnCapturedContext: false);
				return Ok(step, sw, $"Đã ghi {words.Length} word vào {device.Name}{device.Address}", (Key: "plcWritten", Value: words.Length));
			}
			case "FillWords":
			{
				MewtocolDevice device = MewtocolDevice.ParseWord(Get(step, "device", ""));
				int result4;
				int count = ((!int.TryParse(Get(step, "count", "1"), out result4) || result4 <= 0) ? 1 : Math.Min(result4, 60));
				ushort[] array2 = ParseWriteWords(Get(step, "value", "0"), Get(step, "wordFormat", "Unsigned16"));
				ushort value = (ushort)((array2.Length != 0) ? array2[0] : 0);
				await mewtocolClient.FillWordsAsync(device, count, value, ct).ConfigureAwait(continueOnCapturedContext: false);
				return Ok(step, sw, $"Đã ghi {value} vào {count} word từ {device.Name}{device.Address}", (Key: "plcWritten", Value: count));
			}
			case "ReadBit":
			{
				MewtocolDevice device = MewtocolDevice.ParseBit(Get(step, "device", ""));
				string text2 = ((await mewtocolClient.ReadBitAsync(device, ct).ConfigureAwait(continueOnCapturedContext: false)) ? "true" : "false");
				variables.Set(outVar, text2);
				variables.Set("plcValue", text2);
				return Ok(step, sw, device.Name + Get(step, "device", "") + " = " + text2, (Key: outVar, Value: text2));
			}
			case "ReadWordBits":
			{
				MewtocolDevice device = MewtocolDevice.ParseWord(Get(step, "device", ""));
				ushort num = (await mewtocolClient.ReadWordsAsync(device, 1, ct).ConfigureAwait(continueOnCapturedContext: false))[0];
				bool[] array = new bool[16];
				for (int i = 0; i < 16; i++)
				{
					array[i] = (num & (1 << i)) != 0;
					variables.Set($"plcBit{i}", array[i] ? "true" : "false");
				}
				variables.Set(outVar, num.ToString());
				variables.Set("plcValue", num.ToString());
				variables.Set("plcValuesJson", JsonSerializer.Serialize(array));
				return Ok(step, sw, $"{device.Name}{device.Address} = {num} → 16 bit ({{{{plcBit0}}}}…{{{{plcBit15}}}})", (Key: outVar, Value: num));
			}
			case "ToggleBit":
			{
				MewtocolDevice device = MewtocolDevice.ParseBit(Get(step, "device", ""));
				bool flag3 = await mewtocolClient.ToggleBitAsync(device, ct).ConfigureAwait(continueOnCapturedContext: false);
				string text3 = (flag3 ? "true" : "false");
				variables.Set(outVar, text3);
				variables.Set("plcValue", text3);
				return Ok(step, sw, $"Đã đảo {device.Name}{Get(step, "device", "")} → {(flag3 ? "ON" : "OFF")}", (Key: outVar, Value: text3));
			}
			case "WriteBit":
			{
				MewtocolDevice device = MewtocolDevice.ParseBit(Get(step, "device", ""));
				string text4 = Get(step, "value", "").Trim();
				bool on = text4 == "1" || text4.Equals("true", StringComparison.OrdinalIgnoreCase) || text4.Equals("on", StringComparison.OrdinalIgnoreCase);
				await mewtocolClient.WriteBitAsync(device, on, ct).ConfigureAwait(continueOnCapturedContext: false);
				return Ok(step, sw, $"Đã ghi bit {device.Name}{Get(step, "device", "")} = {(on ? "ON" : "OFF")}", (Key: "plcWritten", Value: 1));
			}
			case "SetBit":
			{
				MewtocolDevice device = MewtocolDevice.ParseBit(Get(step, "device", ""));
				await mewtocolClient.WriteBitAsync(device, on: true, ct).ConfigureAwait(continueOnCapturedContext: false);
				return Ok(step, sw, "SET " + device.Name + Get(step, "device", "") + " = ON", (Key: "plcWritten", Value: 1));
			}
			case "ResetBit":
			{
				MewtocolDevice device = MewtocolDevice.ParseBit(Get(step, "device", ""));
				await mewtocolClient.WriteBitAsync(device, on: false, ct).ConfigureAwait(continueOnCapturedContext: false);
				return Ok(step, sw, "RESET " + device.Name + Get(step, "device", "") + " = OFF", (Key: "plcWritten", Value: 1));
			}
			case "RawCommand":
			{
				string text5 = Get(step, "command", "").Trim();
				if (text5.Length == 0)
				{
					return StepResult.Fail(step.Id, step.Name, "Chưa nhập lệnh MEWTOCOL (vd #RCSX0000)");
				}
				string text6 = await mewtocolClient.SendRawAsync(text5, ct).ConfigureAwait(continueOnCapturedContext: false);
				variables.Set(outVar, text6);
				variables.Set("plcRawResponse", text6);
				return (text6.Length >= 4 && text6[3] == '!') ? StepResult.Fail(step.Id, step.Name, "PLC báo lỗi: " + text6) : Ok(step, sw, text6, (Key: outVar, Value: text6));
			}
			default:
			{
				MewtocolDevice device = MewtocolDevice.ParseWord(Get(step, "device", ""));
				int result3;
				int count = ((!int.TryParse(Get(step, "count", "1"), out result3) || result3 <= 0) ? 1 : Math.Min(result3, 60));
				List<string> list = FormatReadWords(await mewtocolClient.ReadWordsAsync(device, count, ct).ConfigureAwait(continueOnCapturedContext: false), Get(step, "wordFormat", "Unsigned16"));
				string text = string.Join(",", list);
				variables.Set(outVar, (count == 1 && list.Count == 1) ? list[0] : text);
				variables.Set("plcValue", (list.Count > 0) ? list[0] : "");
				variables.Set("plcValuesJson", JsonSerializer.Serialize(list));
				return Ok(step, sw, $"{device.Name}{device.Address} = {text}", (Key: outVar, Value: (list.Count == 1) ? list[0] : text));
			}
			}
		}
		catch (ArgumentException ex)
		{
			return StepResult.Fail(step.Id, step.Name, ex.Message);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex3)
		{
			return StepResult.Fail(step.Id, step.Name, "Lỗi PLC (" + op + "): " + ex3.Message, ex3);
		}
		finally
		{
			transport?.Dispose();
		}
	}

	private IMewtocolTransport? BuildTransport(WorkflowStep step, out string? error)
	{
		error = null;
		if (Get(step, "transport", "TCP").Equals("Serial", StringComparison.OrdinalIgnoreCase))
		{
			string text = Get(step, "portName", "");
			if (string.IsNullOrWhiteSpace(text))
			{
				error = "Cần nhập cổng COM (vd COM3)";
				return null;
			}
			if (!int.TryParse(Get(step, "baudRate", "9600"), out var result) || result <= 0)
			{
				result = 9600;
			}
			if (!int.TryParse(Get(step, "dataBits", "8"), out var result2))
			{
				result2 = 8;
			}
			if (!Enum.TryParse<Parity>(Get(step, "parity", "Odd"), ignoreCase: true, out var result3))
			{
				result3 = Parity.Odd;
			}
			if (!Enum.TryParse<StopBits>(Get(step, "stopBits", "One"), ignoreCase: true, out var result4))
			{
				result4 = StopBits.One;
			}
			return new SerialMewtocolTransport(text, result, result2, result3, result4);
		}
		string text2 = Get(step, "host", "");
		if (string.IsNullOrWhiteSpace(text2))
		{
			error = "Cần nhập IP của PLC";
			return null;
		}
		int result5;
		bool flag = !int.TryParse(Get(step, "port", "9094"), out result5);
		if (!flag)
		{
			bool flag2 = ((result5 < 1 || result5 > 65535) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			error = "Port không hợp lệ (1–65535)";
			return null;
		}
		return new TcpMewtocolTransport(text2, result5);
	}

	private static List<string> FormatReadWords(ushort[] words, string format)
	{
		switch (format)
		{
		case "Signed16":
			return words.Select((ushort w) => ((short)w).ToString(CultureInfo.InvariantCulture)).ToList();
		case "Hex":
			return words.Select((ushort w) => w.ToString("X4")).ToList();
		case "Int32":
		{
			List<string> list = new List<string>();
			for (int num = 0; num + 1 < words.Length; num += 2)
			{
				list.Add((words[num] | (words[num + 1] << 16)).ToString(CultureInfo.InvariantCulture));
			}
			if (words.Length % 2 == 1)
			{
				list.Add(words[^1].ToString(CultureInfo.InvariantCulture));
			}
			return list;
		}
		default:
			return words.Select((ushort w) => w.ToString(CultureInfo.InvariantCulture)).ToList();
		}
	}

	private static ushort[] ParseWriteWords(string raw, string format)
	{
		string[] array = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		List<ushort> list = new List<ushort>();
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (format == "Hex")
			{
				list.Add(Convert.ToUInt16(text.Replace("0x", "", StringComparison.OrdinalIgnoreCase), 16));
			}
			else if (format == "Int32")
			{
				uint num = (uint)long.Parse(text, CultureInfo.InvariantCulture);
				list.Add((ushort)(num & 0xFFFF));
				list.Add((ushort)(num >> 16));
			}
			else
			{
				list.Add((ushort)int.Parse(text, CultureInfo.InvariantCulture));
			}
		}
		return list.ToArray();
	}

	private StepResult Ok(WorkflowStep step, Stopwatch sw, string message, (string Key, object Value) output)
	{
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[output.Key] = output.Value;
		stepResult.Outputs["message"] = message;
		return stepResult;
	}

	private string Get(WorkflowStep step, string key, string fallback)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return fallback;
		}
		return variables.Resolve(value?.ToString() ?? fallback);
	}
}
