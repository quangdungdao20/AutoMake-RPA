using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Converters;

public class StepTypeToColorConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		return new SolidColorBrush((value is StepType type) ? GetColor(type) : Colors.Gray);
	}

	public static Color GetColor(StepType type)
	{
		switch (type)
		{
		case StepType.Click:
		case StepType.DoubleClick:
		case StepType.RightClick:
		case StepType.MouseMove:
		case StepType.MouseScroll:
		case StepType.DragDrop:
		case StepType.ClickContinues:
			return Color.FromRgb(25, 118, 210);
		case StepType.TypeText:
		case StepType.KeyPress:
		case StepType.HotKey:
			return Color.FromRgb(0, 172, 193);
		case StepType.OpenApp:
		case StepType.FocusWindow:
		case StepType.CloseWindow:
		case StepType.MinimizeWindow:
		case StepType.MaximizeWindow:
		case StepType.Delay:
		case StepType.CloseApp:
		case StepType.ShutdownPC:
			return Color.FromRgb(67, 160, 71);
		case StepType.Screenshot:
		case StepType.FindElement:
		case StepType.ImageClick:
		case StepType.WaitForImage:
		case StepType.ReadScreenText:
		case StepType.ReadBarcode:
		case StepType.RecordScreen:
		case StepType.GetUiValue:
		case StepType.SetUiValue:
		case StepType.SelectUiOption:
		case StepType.SetUiChecked:
		case StepType.WaitForUiElementDisappear:
		case StepType.SetData:
			return Color.FromRgb(244, 81, 30);
		case StepType.WaitUntil:
		case StepType.If:
		case StepType.Loop:
		case StepType.SetVariable:
		case StepType.GetVariable:
		case StepType.Log:
		case StepType.Comment:
		case StepType.TryCatchFinally:
		case StepType.Break:
		case StepType.EndLoop:
		case StepType.Else:
		case StepType.EndIf:
		case StepType.DateTime:
		case StepType.Math:
		case StepType.Text:
		case StepType.MonitorUntil:
		case StepType.Switch:
		case StepType.Case:
		case StepType.Default:
		case StepType.EndSwitch:
			return Color.FromRgb(142, 36, 170);
		case StepType.OpenBrowser:
		case StepType.CloseBrowser:
		case StepType.NavigateTo:
		case StepType.WebClick:
		case StepType.WebDoubleClick:
		case StepType.WebRightClick:
		case StepType.WebType:
		case StepType.WebGetText:
		case StepType.WebGetAttribute:
		case StepType.WebWaitForElement:
		case StepType.WebRunScript:
		case StepType.WebTakeScreenshot:
		case StepType.WebSwitchFrame:
		case StepType.WebSwitchTab:
		case StepType.WebDismissPopup:
			return Color.FromRgb(57, 73, 171);
		case StepType.CopyToClipboard:
		case StepType.PasteFromClipboard:
		case StepType.SetClipboard:
		case StepType.GetClipboard:
		case StepType.ReadFile:
		case StepType.WriteFile:
		case StepType.AppendFile:
		case StepType.ReadExcel:
		case StepType.SendEmail:
		case StepType.WriteExcel:
		case StepType.AppendExcelRow:
		case StepType.ReadCsv:
		case StepType.WriteCsv:
		case StepType.DatabaseQuery:
		case StepType.SerialPort:
		case StepType.TcpCommunication:
		case StepType.PlcPanasonic:
		case StepType.ExecuteMacro:
			return Color.FromRgb(0, 137, 123);
		case StepType.DeleteFile:
		case StepType.CopyFile:
		case StepType.MoveFile:
		case StepType.CreateFolder:
		case StepType.DeleteFolder:
		case StepType.ListFiles:
		case StepType.FileExists:
		case StepType.FolderExists:
		case StepType.GetFileInfo:
			return Color.FromRgb(124, 179, 66);
		case StepType.HttpRequest:
		case StepType.ParseApiResponse:
			return Color.FromRgb(229, 57, 53);
		case StepType.RunScript:
		case StepType.CallJob:
		case StepType.RunCommand:
			return Color.FromRgb(84, 110, 122);
		case StepType.OpenEdge:
		case StepType.MinimizeEdge:
			return Color.FromRgb(0, 120, 212);
		case StepType.ShowPopup:
		case StepType.GetTriggerVariable:
		case StepType.PasteToWindow:
		case StepType.ScrollingPopup:
			return Color.FromRgb(109, 76, 65);
		default:
			return Color.FromRgb(97, 97, 97);
		}
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
