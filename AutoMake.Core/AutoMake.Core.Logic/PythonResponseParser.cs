using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Core.Logic;

public static class PythonResponseParser
{
	private const string Runner = "import json\nimport pathlib\nimport sys\n\ninput_text = pathlib.Path(sys.argv[1]).read_text(encoding=\"utf-8\")\ntry:\n    data = json.loads(input_text)\nexcept json.JSONDecodeError:\n    data = input_text\n\nscope = {\"input_text\": input_text, \"data\": data, \"result\": None}\nuser_code = pathlib.Path(sys.argv[2]).read_text(encoding=\"utf-8\")\nexec(compile(user_code, sys.argv[2], \"exec\"), scope)\nresult = scope.get(\"result\")\nif result is None:\n    raise ValueError(\"Python code must assign the final value to result\")\n\nif isinstance(result, (dict, list)):\n    output = json.dumps(result, ensure_ascii=False, indent=2)\nelse:\n    output = str(result)\npathlib.Path(sys.argv[3]).write_text(output, encoding=\"utf-8\")";

	public static async Task<(bool Success, string Result, string Error)> ExecuteAsync(string source, string code, string pythonExecutable, int timeoutSeconds, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(code))
		{
			return (Success: false, Result: "", Error: "Python code is required");
		}
		if (string.IsNullOrWhiteSpace(pythonExecutable))
		{
			return (Success: false, Result: "", Error: "Python executable is required");
		}
		string tempFolder = Path.Combine(Path.GetTempPath(), $"automake-api-{Guid.NewGuid():N}");
		Directory.CreateDirectory(tempFolder);
		string inputPath = Path.Combine(tempFolder, "input.txt");
		string codePath = Path.Combine(tempFolder, "filter.py");
		string outputPath = Path.Combine(tempFolder, "output.txt");
		string runnerPath = Path.Combine(tempFolder, "runner.py");
		try
		{
			await File.WriteAllTextAsync(inputPath, source, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct);
			await File.WriteAllTextAsync(codePath, code, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct);
			await File.WriteAllTextAsync(runnerPath, "import json\nimport pathlib\nimport sys\n\ninput_text = pathlib.Path(sys.argv[1]).read_text(encoding=\"utf-8\")\ntry:\n    data = json.loads(input_text)\nexcept json.JSONDecodeError:\n    data = input_text\n\nscope = {\"input_text\": input_text, \"data\": data, \"result\": None}\nuser_code = pathlib.Path(sys.argv[2]).read_text(encoding=\"utf-8\")\nexec(compile(user_code, sys.argv[2], \"exec\"), scope)\nresult = scope.get(\"result\")\nif result is None:\n    raise ValueError(\"Python code must assign the final value to result\")\n\nif isinstance(result, (dict, list)):\n    output = json.dumps(result, ensure_ascii=False, indent=2)\nelse:\n    output = str(result)\npathlib.Path(sys.argv[3]).write_text(output, encoding=\"utf-8\")", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct);
			using Process process = new Process
			{
				StartInfo = new ProcessStartInfo
				{
					FileName = pythonExecutable,
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true
				}
			};
			process.StartInfo.ArgumentList.Add(runnerPath);
			process.StartInfo.ArgumentList.Add(inputPath);
			process.StartInfo.ArgumentList.Add(codePath);
			process.StartInfo.ArgumentList.Add(outputPath);
			try
			{
				process.Start();
			}
			catch (Exception ex)
			{
				return (Success: false, Result: "", Error: "Cannot start Python: " + ex.Message);
			}
			Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
			Task<string> stderrTask = process.StandardError.ReadToEndAsync(ct);
			using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 1, 300)));
			try
			{
				await process.WaitForExitAsync(timeout.Token);
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				process.Kill(entireProcessTree: true);
				return (Success: false, Result: "", Error: $"Python filter timed out after {timeoutSeconds} seconds");
			}
			string stdout = await stdoutTask;
			string text = await stderrTask;
			if (process.ExitCode != 0)
			{
				return (Success: false, Result: "", Error: string.IsNullOrWhiteSpace(text) ? stdout : text.Trim());
			}
			if (!File.Exists(outputPath))
			{
				return (Success: false, Result: "", Error: "Python code did not produce a result");
			}
			return (Success: true, Result: await File.ReadAllTextAsync(outputPath, ct), Error: "");
		}
		finally
		{
			if (Directory.Exists(tempFolder))
			{
				Directory.Delete(tempFolder, recursive: true);
			}
		}
	}
}
