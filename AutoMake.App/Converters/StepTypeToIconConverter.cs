using System;
using System.Globalization;
using System.Windows.Data;
using MaterialDesignThemes.Wpf;
using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Converters;

public class StepTypeToIconConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		return (value is StepType type) ? GetIcon(type) : PackIconKind.CogOutline;
	}

	public static PackIconKind GetIcon(StepType type)
	{
		return type switch
		{
			StepType.Click => PackIconKind.CursorDefaultClick, 
			StepType.ClickContinues => PackIconKind.CursorDefaultClick, 
			StepType.DoubleClick => PackIconKind.GestureDoubleTap, 
			StepType.RightClick => PackIconKind.GestureTapButton, 
			StepType.MouseMove => PackIconKind.CursorMove, 
			StepType.MouseScroll => PackIconKind.MouseScrollWheel, 
			StepType.DragDrop => PackIconKind.Drag, 
			StepType.TypeText => PackIconKind.FormTextbox, 
			StepType.KeyPress => PackIconKind.Keyboard, 
			StepType.HotKey => PackIconKind.KeyboardSettings, 
			StepType.OpenApp => PackIconKind.ApplicationOutline, 
			StepType.FocusWindow => PackIconKind.WindowRestore, 
			StepType.CloseWindow => PackIconKind.WindowClose, 
			StepType.MinimizeWindow => PackIconKind.WindowMinimize, 
			StepType.MaximizeWindow => PackIconKind.WindowMaximize, 
			StepType.Delay => PackIconKind.TimerOutline, 
			StepType.WaitUntil => PackIconKind.TimerSandFull, 
			StepType.If => PackIconKind.SourceBranch, 
			StepType.Switch => PackIconKind.DirectionsFork, 
			StepType.Case => PackIconKind.SourceBranch, 
			StepType.Default => PackIconKind.SourceBranch, 
			StepType.EndSwitch => PackIconKind.SourceBranch, 
			StepType.Loop => PackIconKind.Repeat, 
			StepType.MonitorUntil => PackIconKind.Repeat, 
			StepType.EndLoop => PackIconKind.RepeatOff, 
			StepType.Else => PackIconKind.SourceBranch, 
			StepType.EndIf => PackIconKind.SourceBranch, 
			StepType.Break => PackIconKind.ExitToApp, 
			StepType.DateTime => PackIconKind.CalendarClock, 
			StepType.Math => PackIconKind.Calculator, 
			StepType.Text => PackIconKind.FormatText, 
			StepType.PlcPanasonic => PackIconKind.Memory, 
			StepType.TryCatchFinally => PackIconKind.ShieldCheckOutline, 
			StepType.SetVariable => PackIconKind.Variable, 
			StepType.GetVariable => PackIconKind.VariableBox, 
			StepType.Screenshot => PackIconKind.CameraOutline, 
			StepType.RecordScreen => PackIconKind.VideoOutline, 
			StepType.FindElement => PackIconKind.MagnifyScan, 
			StepType.GetUiValue => PackIconKind.FormTextbox, 
			StepType.SetUiValue => PackIconKind.FormTextboxPassword, 
			StepType.SelectUiOption => PackIconKind.FormDropdown, 
			StepType.SetUiChecked => PackIconKind.Check, 
			StepType.WaitForUiElementDisappear => PackIconKind.EyeOffOutline, 
			StepType.ImageClick => PackIconKind.ImageFilterCenterFocus, 
			StepType.WaitForImage => PackIconKind.ImageSyncOutline, 
			StepType.ReadScreenText => PackIconKind.TextRecognition, 
			StepType.ReadBarcode => PackIconKind.BarcodeScan, 
			StepType.CopyToClipboard => PackIconKind.ContentCopy, 
			StepType.PasteFromClipboard => PackIconKind.ContentPaste, 
			StepType.SetClipboard => PackIconKind.ClipboardTextOutline, 
			StepType.GetClipboard => PackIconKind.ClipboardArrowDownOutline, 
			StepType.OpenBrowser => PackIconKind.Web, 
			StepType.CloseBrowser => PackIconKind.WebOff, 
			StepType.NavigateTo => PackIconKind.NavigationVariant, 
			StepType.WebClick => PackIconKind.CursorDefaultOutline, 
			StepType.WebDoubleClick => PackIconKind.CursorDefaultClickOutline, 
			StepType.WebRightClick => PackIconKind.GestureTapHold, 
			StepType.WebType => PackIconKind.WebBox, 
			StepType.WebGetText => PackIconKind.TextBoxSearchOutline, 
			StepType.WebGetAttribute => PackIconKind.TagTextOutline, 
			StepType.WebWaitForElement => PackIconKind.WebClock, 
			StepType.WebRunScript => PackIconKind.CodeTags, 
			StepType.WebTakeScreenshot => PackIconKind.MonitorScreenshot, 
			StepType.WebSwitchFrame => PackIconKind.ViewDashboardOutline, 
			StepType.WebSwitchTab => PackIconKind.ViewCarouselOutline, 
			StepType.WebDismissPopup => PackIconKind.CloseBoxMultipleOutline, 
			StepType.ReadFile => PackIconKind.FileOutline, 
			StepType.WriteFile => PackIconKind.FileEditOutline, 
			StepType.AppendFile => PackIconKind.FilePlusOutline, 
			StepType.ReadExcel => PackIconKind.FileExcelOutline, 
			StepType.WriteExcel => PackIconKind.FileExcel, 
			StepType.AppendExcelRow => PackIconKind.TableRowPlusAfter, 
			StepType.ExecuteMacro => PackIconKind.FileCodeOutline, 
			StepType.ReadCsv => PackIconKind.FileDelimitedOutline, 
			StepType.WriteCsv => PackIconKind.FileDelimited, 
			StepType.DatabaseQuery => PackIconKind.DatabaseSearchOutline, 
			StepType.SerialPort => PackIconKind.SerialPort, 
			StepType.TcpCommunication => PackIconKind.LanConnect, 
			StepType.HttpRequest => PackIconKind.Api, 
			StepType.ParseApiResponse => PackIconKind.FilterOutline, 
			StepType.DeleteFile => PackIconKind.FileRemoveOutline, 
			StepType.CopyFile => PackIconKind.FileMultipleOutline, 
			StepType.MoveFile => PackIconKind.FileMoveOutline, 
			StepType.CreateFolder => PackIconKind.FolderPlusOutline, 
			StepType.DeleteFolder => PackIconKind.FolderRemoveOutline, 
			StepType.ListFiles => PackIconKind.FolderSearchOutline, 
			StepType.FileExists => PackIconKind.FileCheckOutline, 
			StepType.FolderExists => PackIconKind.FolderCheckOutline, 
			StepType.GetFileInfo => PackIconKind.FileCogOutline, 
			StepType.SendEmail => PackIconKind.EmailOutline, 
			StepType.ShowPopup => PackIconKind.MessageAlertOutline, 
			StepType.ScrollingPopup => PackIconKind.MessageTextFastOutline, 
			StepType.Log => PackIconKind.FormatListBulleted, 
			StepType.Comment => PackIconKind.CommentTextOutline, 
			StepType.GetTriggerVariable => PackIconKind.FileImportOutline, 
			StepType.PasteToWindow => PackIconKind.ClipboardArrowRightOutline, 
			StepType.SetData => PackIconKind.DatabaseExport, 
			StepType.RunScript => PackIconKind.ScriptTextOutline, 
			StepType.CallJob => PackIconKind.CallMade, 
			StepType.RunCommand => PackIconKind.ConsoleLine, 
			StepType.OpenEdge => PackIconKind.MicrosoftEdge, 
			StepType.MinimizeEdge => PackIconKind.ArrowCollapseDown, 
			_ => PackIconKind.CogOutline, 
		};
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		throw new NotImplementedException();
	}
}
