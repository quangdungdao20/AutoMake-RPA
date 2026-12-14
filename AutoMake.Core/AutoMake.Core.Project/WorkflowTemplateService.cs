using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Project;

public class WorkflowTemplateService
{
	public IReadOnlyList<WorkflowTemplate> GetTemplates()
	{
		WorkflowTemplate[] obj = new WorkflowTemplate[7]
		{
			new WorkflowTemplate
			{
				Name = "Blank Workflow",
				Description = "Workflow rỗng — bắt đầu từ đầu",
				Icon = "FileOutline",
				Category = "General",
				Workflow = new WorkflowDefinition
				{
					Name = "New Workflow"
				}
			},
			null,
			null,
			null,
			null,
			null,
			null
		};
		WorkflowTemplate obj2 = new WorkflowTemplate
		{
			Name = "Web Login",
			Description = "Mở trình duyệt, điền form login, nhấn nút Submit",
			Icon = "Web",
			Category = "Web"
		};
		WorkflowDefinition obj3 = new WorkflowDefinition
		{
			Name = "Web Login"
		};
		int num = 10;
		List<WorkflowStep> list = new List<WorkflowStep>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<WorkflowStep> span = CollectionsMarshal.AsSpan(list);
		span[0] = Step(StepType.SetVariable, "Set URL", new
		{
			variableName = "loginUrl",
			value = "https://example.com/login"
		});
		span[1] = Step(StepType.SetVariable, "Set Username", new
		{
			variableName = "username",
			value = "admin"
		});
		span[2] = Step(StepType.SetVariable, "Set Password", new
		{
			variableName = "password",
			value = ""
		});
		span[3] = Step(StepType.OpenBrowser, "Open Browser", new
		{
			url = "{{loginUrl}}",
			browserType = "Chrome"
		});
		span[4] = Step(StepType.WebType, "Enter Username", new
		{
			selectorType = "Id",
			selector = "username",
			text = "{{username}}"
		});
		span[5] = Step(StepType.WebType, "Enter Password", new
		{
			selectorType = "Id",
			selector = "password",
			text = "{{password}}"
		});
		span[6] = Step(StepType.WebClick, "Click Login", new
		{
			selectorType = "CssSelector",
			selector = "button[type='submit']"
		});
		span[7] = Step(StepType.Delay, "Wait After Login", new
		{
			milliseconds = "2000"
		});
		span[8] = Step(StepType.WebTakeScreenshot, "Screenshot", new { });
		span[9] = Step(StepType.CloseBrowser, "Close Browser", new { });
		obj3.Steps = list;
		obj2.Workflow = obj3;
		obj[1] = obj2;
		WorkflowTemplate obj4 = new WorkflowTemplate
		{
			Name = "Read File & Process",
			Description = "Đọc file văn bản, xử lý nội dung, ghi kết quả ra file khác",
			Icon = "FileDocumentOutline",
			Category = "Data"
		};
		WorkflowDefinition obj5 = new WorkflowDefinition
		{
			Name = "Read File And Process"
		};
		num = 6;
		List<WorkflowStep> list2 = new List<WorkflowStep>(num);
		CollectionsMarshal.SetCount(list2, num);
		Span<WorkflowStep> span2 = CollectionsMarshal.AsSpan(list2);
		span2[0] = Step(StepType.SetVariable, "Set Input Path", new
		{
			variableName = "inputFile",
			value = "C:\\input.txt"
		});
		span2[1] = Step(StepType.SetVariable, "Set Output Path", new
		{
			variableName = "outputFile",
			value = "C:\\output.txt"
		});
		span2[2] = Step(StepType.ReadFile, "Read File", new
		{
			path = "{{inputFile}}",
			variableName = "fileContent",
			encoding = "UTF-8"
		});
		span2[3] = Step(StepType.Log, "Log Content", new
		{
			message = "File content: {{fileContent}}",
			level = "Info"
		});
		span2[4] = Step(StepType.WriteFile, "Write Output", new
		{
			path = "{{outputFile}}",
			content = "Processed: {{fileContent}}",
			encoding = "UTF-8"
		});
		span2[5] = Step(StepType.ShowPopup, "Done", new
		{
			title = "Hoàn thành",
			message = "Đã xử lý xong file!",
			durationSeconds = "3"
		});
		obj5.Steps = list2;
		obj4.Workflow = obj5;
		obj[2] = obj4;
		WorkflowTemplate obj6 = new WorkflowTemplate
		{
			Name = "HTTP API Call",
			Description = "Gọi REST API, lưu kết quả vào biến, hiển thị response",
			Icon = "ApiOutline",
			Category = "HTTP / API"
		};
		WorkflowDefinition obj7 = new WorkflowDefinition
		{
			Name = "HTTP API Call"
		};
		num = 8;
		List<WorkflowStep> list3 = new List<WorkflowStep>(num);
		CollectionsMarshal.SetCount(list3, num);
		Span<WorkflowStep> span3 = CollectionsMarshal.AsSpan(list3);
		span3[0] = Step(StepType.SetVariable, "Set API Key", new
		{
			variableName = "apiKey",
			value = "your-api-key-here"
		});
		span3[1] = Step(StepType.SetVariable, "Set Base URL", new
		{
			variableName = "baseUrl",
			value = "https://api.example.com"
		});
		span3[2] = Step(StepType.HttpRequest, "Call API", new
		{
			url = "{{baseUrl}}/v1/data",
			method = "GET",
			authType = "BearerToken",
			authValue = "{{apiKey}}",
			outputBody = "responseBody",
			outputStatus = "responseStatus",
			timeoutMs = "30000"
		});
		span3[3] = Step(StepType.If, "Check Status", new
		{
			condition = "{{responseStatus}} == '200'"
		});
		span3[4] = Step(StepType.Log, "Log Response", new
		{
			message = "API response: {{responseBody}}",
			level = "Success"
		});
		span3[5] = Step(StepType.FocusWindow, "Focus Target Window", new
		{
			windowTitle = ""
		});
		span3[6] = Step(StepType.PasteToWindow, "Paste To Window", new
		{
			text = "{{responseBody}}",
			windowTitle = "",
			delayMs = "300"
		});
		span3[7] = Step(StepType.ShowPopup, "Show Result", new
		{
			title = "Kết quả API",
			message = "Status: {{responseStatus}}\nĐã paste response vào cửa sổ.",
			durationSeconds = "3"
		});
		obj7.Steps = list3;
		obj6.Workflow = obj7;
		obj[3] = obj6;
		WorkflowTemplate obj8 = new WorkflowTemplate
		{
			Name = "Excel → Paste To Zalo",
			Description = "Đọc file Excel và dán bảng dạng văn bản vào cửa sổ Zalo",
			Icon = "TableLarge",
			Category = "Trigger"
		};
		WorkflowDefinition obj9 = new WorkflowDefinition
		{
			Name = "Excel Paste Workflow"
		};
		num = 6;
		List<WorkflowStep> list4 = new List<WorkflowStep>(num);
		CollectionsMarshal.SetCount(list4, num);
		Span<WorkflowStep> span4 = CollectionsMarshal.AsSpan(list4);
		span4[0] = Step(StepType.GetTriggerVariable, "Get Trigger", new { });
		span4[1] = Step(StepType.ReadExcel, "Read Excel File", new
		{
			filePath = "C:\\data\\report.xlsx",
			sheetName = "",
			hasHeader = "true",
			range = ""
		});
		span4[2] = Step(StepType.Log, "Log Row Count", new
		{
			message = "Đọc được {{excelRowCount}} dòng × {{excelColCount}} cột từ [{{excelSheetName}}]",
			level = "Info"
		});
		span4[3] = Step(StepType.FocusWindow, "Focus Zalo", new
		{
			windowTitle = "Zalo"
		});
		span4[4] = Step(StepType.Delay, "Wait Focus", new
		{
			milliseconds = "500"
		});
		span4[5] = Step(StepType.PasteToWindow, "Paste Table", new
		{
			text = "{{excelTable}}",
			windowTitle = "Zalo",
			delayMs = "300",
			tableFormat = "TextArt"
		});
		obj9.Steps = list4;
		obj8.Workflow = obj9;
		obj[4] = obj8;
		WorkflowTemplate obj10 = new WorkflowTemplate
		{
			Name = "Excel → COM Port (từng dòng)",
			Description = "Một action Serial tự đọc file Excel và gửi từng dòng qua cổng COM (serial)",
			Icon = "SerialPort",
			Category = "Data"
		};
		WorkflowDefinition obj11 = new WorkflowDefinition
		{
			Name = "Excel To Serial"
		};
		num = 1;
		List<WorkflowStep> list5 = new List<WorkflowStep>(num);
		CollectionsMarshal.SetCount(list5, num);
		CollectionsMarshal.AsSpan(list5)[0] = Step(StepType.SerialPort, "Gửi từng dòng Excel qua COM", new
		{
			source = "TableRows",
			filePath = "C:\\data\\input.xlsx",
			sheetName = "",
			hasHeader = "true",
			csvDelimiter = ",",
			portName = "COM3",
			baudRate = "9600",
			parity = "None",
			dataBits = "8",
			stopBits = "One",
			sendColumn = "",
			rowDelimiter = ",",
			lineEnding = "CRLF",
			delayBetweenMs = "200",
			readResponse = "false",
			readTimeoutMs = "1000",
			outputVariable = "serialRowsSent"
		});
		obj11.Steps = list5;
		obj10.Workflow = obj11;
		obj[5] = obj10;
		WorkflowTemplate obj12 = new WorkflowTemplate
		{
			Name = "Trigger → Paste Workflow",
			Description = "Đọc biến từ file trigger, tự động paste nội dung vào cửa sổ",
			Icon = "LightningBolt",
			Category = "Trigger"
		};
		WorkflowDefinition obj13 = new WorkflowDefinition
		{
			Name = "Trigger Paste Workflow"
		};
		num = 3;
		List<WorkflowStep> list6 = new List<WorkflowStep>(num);
		CollectionsMarshal.SetCount(list6, num);
		Span<WorkflowStep> span5 = CollectionsMarshal.AsSpan(list6);
		span5[0] = Step(StepType.GetTriggerVariable, "Get Trigger Content", new
		{
			triggerKey = "triggerContent",
			outputVariable = "triggerOutput",
			windowTitle = "",
			delayMs = "200",
			autoPaste = "true"
		});
		span5[1] = Step(StepType.Log, "Log Value", new
		{
			message = "Trigger value: {{triggerOutput}}",
			level = "Info"
		});
		span5[2] = Step(StepType.ShowPopup, "Done", new
		{
			title = "Đã paste",
			message = "Nội dung: {{triggerOutput}}",
			durationSeconds = "2"
		});
		obj13.Steps = list6;
		obj12.Workflow = obj13;
		obj[6] = obj12;
		return obj;
	}

	private static WorkflowStep Step(StepType type, string name, object parameters)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		PropertyInfo[] properties = parameters.GetType().GetProperties();
		foreach (PropertyInfo propertyInfo in properties)
		{
			dictionary[propertyInfo.Name] = propertyInfo.GetValue(parameters)?.ToString();
		}
		return new WorkflowStep
		{
			Id = Guid.NewGuid().ToString("N").Substring(0, 8),
			Type = type,
			Name = name,
			Enabled = true,
			Parameters = dictionary
		};
	}
}
