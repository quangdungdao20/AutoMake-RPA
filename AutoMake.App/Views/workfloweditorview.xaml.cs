using System;
using System.CodeDom.Compiler;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using ClosedXML.Excel;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Abstractions.Security;
using AutoMake.Automation.Actions;
using AutoMake.Automation.Detection;
using AutoMake.Automation.Helpers;
using AutoMake.Automation.Native;
using AutoMake.Core.Engine;
using AutoMake.Core.Logic;
using AutoMake.Core.Project;
using AutoMake.App.Converters;
using AutoMake.App.Infrastructure;
using AutoMake.App.Services;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class WorkflowEditorView : System.Windows.Controls.UserControl
{
	private sealed class StoryLineSetting
	{
		public bool Enabled { get; set; } = true;

		public string Text { get; set; } = "";
	}

	private enum RunStepRangeMode
	{
		ThisStep,
		ToEnd,
		ToStep
	}

	public static readonly DependencyProperty StepCardWidthProperty = DependencyProperty.Register("StepCardWidth", typeof(double), typeof(WorkflowEditorView), new PropertyMetadata(340.0));

	public static readonly DependencyProperty StepCardScaleProperty = DependencyProperty.Register("StepCardScale", typeof(double), typeof(WorkflowEditorView), new PropertyMetadata(1.0));

	private (string groupName, (StepType stepType, string label)[] items)[] _toolboxGroups = Array.Empty<(string, (StepType, string)[])>();

	private readonly List<StepType> _selectedToolboxSteps = new List<StepType>();

	private List<StepType> _toolboxClipboard = new List<StepType>();

	private bool _toolboxSelectionActive;

	private StepNodeViewModel? _potentialDragNode;

	private System.Windows.Point _dragStartScreen;

	private bool _isDragging;

	private Border? _ghost;

	private TranslateTransform? _ghostTransform;

	private int _dropTargetIndex = -1;

	private bool _finishingInlineRename;

	private bool _isRubberBand;

	private System.Windows.Point _rubberBandOrigin;

	private bool _stepWasClicked;

	private readonly HashSet<string> _collapsedStepIds = new HashSet<string>();

	private static readonly Dictionary<StepType, (string desc, string example)> _descriptions = new Dictionary<StepType, (string, string)>
	{
		[StepType.Click] = ("Mô phỏng click chuột trái vào một vị trí tọa độ hoặc phần tử UI.", "Tọa độ: x=520, y=340\nUIAutomation: elementName=Đồng ý, controlType=Button"),
		[StepType.ClickContinues] = ("Mô phỏng click chuột liên tục không ngắt quãng. Mỗi lần click trong lúc Record sẽ tự động sinh ra một action Continues Click mới trong UI.", "Tọa độ: x=520, y=340\nUIAutomation: elementName=Đồng ý, controlType=Button"),
		[StepType.DoubleClick] = ("Click đúp chuột trái — thường dùng để mở file hoặc chỉnh sửa ô trong bảng.", "x=200, y=150"),
		[StepType.RightClick] = ("Click chuột phải vào vị trí chỉ định để mở context menu.", "x=400, y=300"),
		[StepType.MouseMove] = ("Di chuyển con trỏ chuột đến tọa độ chỉ định mà không click.", "x=800, y=450"),
		[StepType.MouseScroll] = ("Cuộn trang hoặc danh sách lên hoặc xuống. Delta 120 = 1 bước cuộn.", "direction=Down, delta=120\nx=0, y=0  (= vị trí chuột hiện tại)"),
		[StepType.DragDrop] = ("Giữ chuột trái tại tọa độ nguồn, kéo mượt đến tọa độ đích rồi thả.", "sourceX=200\nsourceY=300\ndestinationX=900\ndestinationY=500\ndurationMs=500"),
		[StepType.TypeText] = ("Nhập văn bản vào vị trí focus hiện tại. Hỗ trợ {{variables}} và clearFirst để xóa trước.", "text=Xin chào {{name}}\nclearFirst=true\ntypingDelay=30"),
		[StepType.KeyPress] = ("Nhấn một phím bàn phím đơn lẻ.", "key=Return\nkey=Escape\nkey=F5\nkey=Tab\nkey=Delete"),
		[StepType.HotKey] = ("Gửi tổ hợp phím tắt. Modifiers có thể kết hợp bằng dấu +.", "modifiers=Ctrl,  key=C       → Ctrl+C\nmodifiers=Ctrl+Shift,  key=S → Lưu\nmodifiers=Alt,  key=F4      → Đóng"),
		[StepType.Delay] = ("Dừng lại một khoảng thời gian (ms) trước khi chạy bước tiếp theo.", "milliseconds=1000   (= 1 giây)\nmilliseconds=500    (= 0.5 giây)"),
		[StepType.OpenApp] = ("Mở file EXE, BAT hoặc CMD. Ứng dụng được tự động kiểm tra để không mở trùng.", "path=C:\\App\\MyApp.exe"),
		[StepType.FocusWindow] = ("Đưa cửa sổ ứng dụng lên foreground và kích hoạt focus. Tìm theo tiêu đề gần đúng.", "windowTitle=Notepad\nwindowTitle=Microsoft Excel"),
		[StepType.CloseWindow] = ("Gửi lệnh đóng cửa sổ ứng dụng theo tiêu đề.", "windowTitle=Untitled - Notepad"),
		[StepType.MinimizeWindow] = ("Thu nhỏ cửa sổ xuống thanh taskbar.", "windowTitle=Chrome"),
		[StepType.MaximizeWindow] = ("Phóng to cửa sổ ra toàn màn hình.", "windowTitle=Excel"),
		[StepType.Screenshot] = ("Chụp ảnh toàn màn hình và lưu vào file PNG. Để trống savePath sẽ tự tạo tên theo timestamp.", "savePath=C:\\screenshots\\shot_{{timestamp}}.png"),
		[StepType.RecordScreen] = ("Quay toàn màn hình hoặc một khu vực tùy chọn thành video MP4. Có thể tự dừng theo thời gian hoặc sau N step tiếp theo.", "captureMode=Region\nx=100\ny=100\nwidth=1280\nheight=720\nstopMode=Duration\ndurationSeconds=30"),
		[StepType.FindElement] = ("Tìm phần tử UI bằng UIAutomation. Kết quả lưu tọa độ vào {{foundElement.x}}, {{foundElement.y}} và cờ {{elementFound}}.", "automationId=btnSubmit\ncontrolType=Button\nelementName=Xác nhận\n→ dùng IF: {{elementFound}} == 'true'"),
		[StepType.GetUiValue] = ("Đọc text, value hoặc trạng thái của control Windows bằng UI Automation.", "automationId=txtName\ncontrolType=Edit\noutputVariable=customerName"),
		[StepType.SetUiValue] = ("Đặt trực tiếp giá trị cho TextBox/Edit hỗ trợ ValuePattern.", "automationId=txtName\nvalue={{customerName}}"),
		[StepType.SelectUiOption] = ("Mở ComboBox và chọn một ListItem theo tên hiển thị.", "automationId=cboStatus\ncontrolType=ComboBox\noption=Completed"),
		[StepType.SetUiChecked] = ("Đặt trạng thái Checked, Unchecked hoặc Toggle cho control hỗ trợ TogglePattern.", "automationId=chkRemember\ncontrolType=CheckBox\nstate=Checked"),
		[StepType.WaitForUiElementDisappear] = ("Chờ phần tử UI biến mất trước khi chạy bước tiếp theo.", "elementName=Đang xử lý...\ncontrolType=Text\npollingInterval=300"),
		[StepType.InvokeUiElement] = ("Kích hoạt control bằng Invoke/Selection/Toggle/ExpandCollapse pattern, không cần di chuyển chuột.", "automationId=btnSubmit\ncontrolType=Button"),
		[StepType.FocusUiElement] = ("Đưa keyboard focus trực tiếp tới control bằng FlaUI.", "automationId=txtName\ncontrolType=Edit"),
		[StepType.ExpandCollapseUiElement] = ("Mở, đóng hoặc đảo trạng thái ComboBox, TreeItem và menu bằng ExpandCollapsePattern.", "automationId=cboStatus\nstate=Expanded"),
		[StepType.ScrollUiElement] = ("Cuộn control bằng ScrollPattern mà không phụ thuộc vị trí con trỏ.", "automationId=resultsGrid\nverticalAmount=LargeIncrement"),
		[StepType.SetUiWindowState] = ("Đổi trạng thái cửa sổ bằng WindowPattern.", "windowTitle=Notepad\ncontrolType=Window\nwindowState=Maximized"),
		[StepType.ReadScreenText] = ("Chụp một vùng màn hình rồi dùng Tesseract OCR đọc text. Hỗ trợ Việt + Anh.\n\nCHẾ ĐỘ THƯỜNG (tableOutput = tắt):\n  Trả về plain text — phù hợp đọc label, tiêu đề, giá trị đơn lẻ.\n\nCHẾ ĐỘ BẢNG (tableOutput = bật):\n  Dùng tọa độ X của từng từ để nhận dạng cột thực tế — không đoán từ khoảng trắng.\n  Xuất tab-separated: mỗi dòng = 1 hàng bảng, mỗi tab = ranh giới cột.\n\nXUẤT FILE TRỰC TIẾP:\n  1. Bật 'Xuất kết quả OCR ra file'\n  2. Chọn xlsx hoặc txt và đường dẫn lưu\n  3. Đường dẫn file được lưu vào {{ocrFile}}", "lang=vie\noutputVariable=ocrText\ntableOutput=true\nexportToFile=true\nfileFormat=xlsx\nfilePath=C:\\OCR\\ketqua_{{timestamp}}.xlsx"),
		[StepType.ReadBarcode] = ("Chụp một vùng màn hình rồi tự động đọc QR Code hoặc barcode. Hỗ trợ QR, Code 128, Code 39, EAN, UPC, Data Matrix và nhiều định dạng phổ biến.\n\nKết quả:\n  {{barcodeText}}   — nội dung mã\n  {{barcodeFormat}} — loại mã đã nhận dạng\n  {{barcodeFile}}   — đường dẫn file đã xuất", "outputVariable=barcodeText\nformatVariable=barcodeFormat\nexportToFile=true\nfileFormat=xlsx\nfilePath=C:\\Barcode\\ketqua_{{timestamp}}.xlsx"),
		[StepType.SetData] = ("Lấy dữ liệu (Ảnh, Bảng DataTable, hoặc Văn bản) từ GetData hoặc biến bất kỳ để paste vào ứng dụng đích hoặc hiển thị lên màn hình.\n\nHỖ TRỢ ĐA DẠNG:\n  • Bảng dữ liệu (Table/TSV): Dán đa định dạng (HTML + TSV) chuẩn từng hàng, từng cột vào Excel, Teams, Word.\n  • Hình ảnh (Image): Nạp ảnh bitmap vào Clipboard và dán vào cửa sổ chat, Word, Paint, hoặc hiển thị popup.\n  • Văn bản (Text): Dán hoặc gõ phím trực tiếp vào vị trí con trỏ.\n\nCHẾ ĐỘ XUẤT:\n  • Paste (Ctrl+V vào cửa sổ đang focus)\n  • Type (Mô phỏng gõ phím)\n  • Copy to Clipboard\n  • Show Popup (Cửa sổ xem trước)", "variableName={{GetData_Table1}}\ndataType=Auto\noutputMode=Paste\ndelayMs=200\npressEnter=false"),
		[StepType.ImageClick] = ("Click chuột vào vị trí tìm thấy hình ảnh trên màn hình bằng template matching (OpenCV). Teach bằng cách kéo chọn vùng ảnh.", "clickType=Left / Right / Double\nthreshold=0.85  (0.0–1.0)\noffsetX=0, offsetY=0\n→ {{imageMatchX}}, {{imageMatchY}}, {{imageMatchScore}}"),
		[StepType.WaitForImage] = ("Đợi cho đến khi hình ảnh xuất hiện trên màn hình. Lưu tọa độ và cờ kết quả vào biến.", "timeout=30000ms\npollingMs=500\nthreshold=0.85\nfoundVariable=imageFound\n→ {{imageFound}}=='true'\n→ {{outputVarX}}, {{outputVarY}}"),
		[StepType.If] = ("Rẽ nhánh theo điều kiện. Các bước GIỮA If và End If chạy khi điều kiện đúng; thêm Else để có nhánh sai. Hỗ trợ ==, !=, >, <, >=, <=, &&, ||.", "If {{status}} == 'active'\n  …bước khi đúng…\nElse\n  …bước khi sai…\nEnd If"),
		[StepType.Else] = ("Đặt giữa If và End If — các bước sau Else chạy khi điều kiện If sai.", "If … → Else → … → End If"),
		[StepType.EndIf] = ("Đóng khối If gần nhất.", "If … → End If"),
		[StepType.Switch] = ("Rẽ nhánh theo nhiều trường hợp. So sánh giá trị biểu thức/biến trong expression với từng nhánh Case.", "expression={{imageFound}}\nexpression={{status}}"),
		[StepType.Case] = ("Nhánh kiểm tra giá trị của Switch. Các bước sau Case sẽ chạy khi giá trị khớp (không phân biệt hoa thường).", "caseValue=true\ncaseValue=false\ncaseValue=OK"),
		[StepType.Default] = ("Nhánh mặc định của Switch — chạy khi không có nhánh Case nào khớp.", "(không cần tham số)"),
		[StepType.EndSwitch] = ("Đóng khối Switch gần nhất.", "(không cần tham số)"),
		[StepType.Loop] = ("Lặp các bước GIỮA Loop và End Loop. Count = số lần cố định; WhileCondition = lặp khi điều kiện đúng (kiểm tra đầu mỗi vòng).", "Loop (WhileCondition: true)\n  Serial Port (Listen) → {{serialData}}\n  If {{serialData}} == 'STOP'\n    Break\n  End If\n  Write Excel …\nEnd Loop"),
		[StepType.MonitorUntil] = ("Lặp các bước GIỮA Monitor Until và End Loop cho đến khi điều kiện dừng đúng. Dùng để theo dõi trạng thái API, OCR, file, database hoặc UI.", "Monitor Until condition={{status}} == 'OK'\n  Http Request → {{apiResult}}\n  Parse Api Response → {{status}}\nEnd Loop"),
		[StepType.EndLoop] = ("Đóng vòng Loop gần nhất — các bước sau End Loop chạy khi vòng lặp xong.", "Loop … → End Loop"),
		[StepType.Break] = ("Thoát ngay vòng Loop gần nhất. Thường đặt trong If: đủ điều kiện → Break. Ngoài Loop thì dừng các bước còn lại của job.", "Loop (while true)\n  Serial Port (Listen) → {{serialData}}\n  If {{serialData}} == 'STOP'\n    Break\n  End If\nEnd Loop"),
		[StepType.TryCatchFinally] = ("Chạy một Job trong nhánh Try. Nếu Job đó lỗi, chạy Catch Job. Finally Job luôn chạy dù Try thành công hay thất bại.\n\nCác Job được chọn từ thư viện Job hiện tại và dùng chung biến với Job cha.", "tryJob=XuLyDuLieu\ncatchJob=GhiNhanLoi\nfinallyJob=DongUngDung\n\nKhi lỗi có thể dùng:\n{{lastError}} — nội dung lỗi\n{{failedStep}} — bước gây lỗi\n{{trySucceeded}} — true/false"),
		[StepType.WaitUntil] = ("Chờ đến khi ảnh xuất hiện HOẶC điều kiện biểu thức đúng.\n\nChế độ ảnh: Teach vùng ảnh → thoát ngay khi ảnh xuất hiện trên màn hình.\nChế độ biểu thức: nhập condition → thoát khi biểu thức = true.\nCó thể kết hợp cả hai.", "Teach ảnh mẫu rồi để condition trống\nHOẶC: condition={{fileExists}}=='true'\npollingInterval=500"),
		[StepType.SetVariable] = ("Gán giá trị cho biến. Hỗ trợ {{expressions}} và phép tính cơ bản.", "variableName=total\nvalue={{price}}\nvariableName=msg\nvalue=Xin chào {{name}}!"),
		[StepType.Math] = ("Tính biểu thức số học: + - * / % với ngoặc và {{biến}}. Kết quả lưu vào biến (mặc định {{mathResult}}). Số thập phân dùng dấu chấm.", "expression={{a}} + {{b}} * 2\nexpression=({{price}} * {{qty}}) * 1.1, decimals=0\nexpression={{total}} / {{count}}, decimals=2"),
		[StepType.Text] = ("Xử lý chuỗi trong một action, chọn qua Operation:\n• Substring — cắt theo vị trí (1 = đầu; -4 = 4 ký tự cuối)\n• Replace — thay thế/xoá chuỗi con\n• Split — tách theo ký tự phân cách, lấy phần thứ N\n• Trim / Case / Length / Pad — làm sạch, đổi hoa thường, đếm, đệm ký tự\n• Find — vị trí chuỗi con + {{textFound}}\n• RegexExtract — trích theo mẫu regex", "Substring: input={{maDon}}, startIndex=-4 → 4 ký tự cuối\nReplace: search=-, replaceWith= → xoá dấu gạch\nSplit: delimiter=\\, index=-1 → tên file từ đường dẫn\nRegexExtract: pattern=\\d{6} → dãy 6 số đầu tiên"),
		[StepType.DateTime] = ("Mọi thao tác ngày giờ trong một action, chọn qua Operation:\n• Get — lấy/định dạng thời điểm, tách sẵn năm/tháng/ngày/giờ/thứ/cuối tuần/timestamp\n• Add — cộng/trừ năm/tháng/ngày/giờ/phút/giây (số âm = trừ)\n• Diff — khoảng cách giữa hai thời điểm\n• WaitUntil — đứng chờ đến một mốc giờ\n• StopwatchStart/Stop — đo thời gian chạy các bước ở giữa", "Get: format=dd/MM/yyyy → {{dateTime}}, {{dtDayOfWeek}}, {{dtIsWeekend}}\nAdd: days=-7 → một tuần trước\nDiff: fromValue={{startTime}} → {{timeDiff}} giây\nWaitUntil: targetTime=07:30"),
		[StepType.GetVariable] = ("Đọc giá trị biến hiện tại vào một biến khác.", "variableName=responseBody\noutputVariable=apiResult"),
		[StepType.Log] = ("Ghi thông điệp vào log — hiển thị trong Run History và/hoặc xuất ra file.\n\nTHAM SỐ:\n• message     — nội dung cần ghi (hỗ trợ {{biến}})\n• level       — Info | Warn | Error | Debug | Success\n• logFolder   — thư mục lưu file (nhấn \ud83d\udcc1 để chọn)\n• logFileName — tên file, KHÔNG cần nhập đuôi (vd: report, log_{{date}})\n• logFormat   — txt | csv | xlsx  → đuôi file tự gán theo định dạng này\n• tableMode   — bật khi message chứa dữ liệu dạng bảng\n• appendMode  — true = thêm vào cuối, false = ghi đè\n\nVÍ DỤ 1 — Log text đơn giản ra file txt:\n  logFolder  = C:\\Logs\n  logFileName= app\n  logFormat  = txt  →  tạo file app.txt\n  message    = Hoàn thành bước {{stepName}}\n\nVÍ DỤ 2 — OCR → xuất bảng ra Excel:\n  (ReadScreenText → lưu vào biến ocrResult)\n  logFolder  = C:\\Reports\n  logFileName= ketqua_{{date}}\n  logFormat  = xlsx  →  tạo file ketqua_{{date}}.xlsx\n  tableMode  = true\n  message    = {{ocrResult}}\n\nNhận dạng bảng tự động:\n  • Tab-separated (\\t) → mỗi tab = một cột\n  • Pipe-separated  (|) → markdown table\n  • 2+ dấu cách liên tiếp → tách cột", "message=Đã xử lý {{count}} dòng\nlevel=Info\nlogFileName=report\nlogFormat=xlsx"),
		[StepType.Comment] = ("Ghi chú giải thích — không thực thi. Dùng để tài liệu hóa workflow.", "text=Bước này gọi API để lấy danh sách nhân viên"),
		[StepType.OpenBrowser] = ("Tự động bám vào Chrome/Edge đang mở sẵn (nếu trình duyệt được khởi động kèm --remote-debugging-port=9222); không có thì tự mở trình duyệt mới.", "url=https://portal.company.com/login\nbrowserType=Chrome\nheadless=false"),
		[StepType.NavigateTo] = ("Chuyển đến URL mới trong trình duyệt đang mở.", "url=https://portal.company.com/dashboard\nurl={{nextPageUrl}}"),
		[StepType.WebClick] = ("Click vào phần tử trên trang web — nhận dạng theo selector (CSS/XPath/Id/Text...), không theo tọa độ. Dùng được cho HTML thường và Nexacro (component render ra DOM).", "selectorType=CssSelector\nselector=#btn-submit\nselector=.nav-item:nth-child(2)\nselectorType=Text\nselector=Xác nhận"),
		[StepType.WebDoubleClick] = ("Double click vào phần tử trên trang web — nhận dạng theo selector giống Web Click.", "selectorType=CssSelector\nselector=.file-row"),
		[StepType.WebRightClick] = ("Right click (mở context menu) vào phần tử trên trang web.", "selectorType=CssSelector\nselector=.file-row"),
		[StepType.WebType] = ("Nhập văn bản vào ô input trên trang web. clearFirst=true để xóa trước khi nhập. pressEnterAfter=true để bấm Enter sau khi nhập xong (submit form/tìm kiếm).", "selector=#email\ntext={{email}}\nclearFirst=true\npressEnterAfter=true"),
		[StepType.WebGetText] = ("Đọc nội dung text của phần tử trên trang và lưu vào biến.", "selector=.balance-amount\nvariableName=currentBalance"),
		[StepType.WebGetAttribute] = ("Đọc giá trị một attribute (href, value, class...) của phần tử và lưu vào biến.", "selector=#link1\nattribute=href\nvariableName=linkUrl"),
		[StepType.WebWaitForElement] = ("Chờ đến khi phần tử xuất hiện trên trang (hoặc timeout).", "selector=#loading-overlay\ntimeout=15000"),
		[StepType.WebRunScript] = ("Thực thi đoạn JavaScript trên trang và lưu kết quả trả về vào biến.", "script=return document.querySelector('#total').innerText;\nvariableName=totalText"),
		[StepType.WebTakeScreenshot] = ("Chụp ảnh màn hình trang web hiện tại, lưu ra file PNG.", "path=C:\\output\\screen_{{date}}.png  (để trống = file tạm)\n→ {{webScreenshotPath}}"),
		[StepType.WebSwitchFrame] = ("Chuyển thao tác các bước web tiếp theo vào bên trong một <iframe>. Để trống selector để quay lại trang chính.", "selector=#paymentFrame\nselector=  (để trống → quay lại trang chính)"),
		[StepType.WebSwitchTab] = ("Chuyển tab/cửa sổ đang thao tác sang tab khác (theo index, 0 = tab đầu tiên).", "index=1  (tab thứ 2)\nindex=  (để trống = tab mới nhất)"),
		[StepType.WebDismissPopup] = ("Tự động skip/tắt popup: bấm OK hộp thoại alert/confirm/prompt của trình duyệt, đóng tab/cửa sổ mới bật ra ngoài ý muốn, và dò-bấm nút Đóng/Accept/Skip của banner cookie consent hay popup quảng cáo đang che trang. Đặt gần đầu workflow (sau Open Browser) — phần xử lý hộp thoại/tab mới áp dụng cho cả các bước sau, chỉ cần thêm bước này một lần.", "handleDialogs=true\ncloseNewTabs=true\ncloseOverlay=true\nextraCloseTexts=Không dùng nữa, Later"),
		[StepType.CloseBrowser] = ("Đóng trình duyệt web đang mở trong workflow này.", "(không cần tham số)"),
		[StepType.ReadFile] = ("Đọc toàn bộ nội dung file văn bản vào một biến.", "path=C:\\data\\config.json\nvariableName=configText\nencoding=UTF-8"),
		[StepType.WriteFile] = ("Ghi nội dung vào file (tạo mới hoặc ghi đè toàn bộ). Hỗ trợ {{variables}}.", "path=C:\\output\\report_{{date}}.txt\ncontent=Kết quả: {{result}}"),
		[StepType.AppendFile] = ("Thêm nội dung vào cuối file mà không xóa nội dung cũ. Tự tạo file nếu chưa có.", "path=C:\\logs\\app.log\ncontent=[{{timestamp}}] {{message}}"),
		[StepType.SetClipboard] = ("Ghi text vào clipboard. Dùng trước bước Paste hoặc để chia sẻ dữ liệu.", "text={{triggerContent}}\ntext=Nội dung cần copy"),
		[StepType.GetClipboard] = ("Đọc nội dung clipboard hiện tại vào một biến.", "variableName=clipText\n→ dùng tiếp: {{clipText}}"),
		[StepType.ReadExcel] = ("Đọc file Excel (.xlsx) vào bộ nhớ. Kết quả lưu dạng bảng — dùng tiếp với Paste To Window để paste vào Zalo, Teams, Outlook.", "filePath=C:\\data\\report.xlsx\nsheetName=Sheet1  (để trống = sheet đầu)\nhasHeader=true\nrange=A1:E20  (để trống = toàn bộ vùng dùng)\n→ {{excelRowCount}}, {{excelColCount}}, {{excelSheetName}}"),
		[StepType.WriteExcel] = ("Mode Table: ghi bảng trong bộ nhớ ra file Excel mới (dùng Read Excel trước).\nMode Cell: ghi một giá trị vào một ô, giữ nguyên các ô khác của file đang có.", "Table: filePath=C:\\output\\result.xlsx\nsheetName=Sheet1\nincludeHeader=true\noverwrite=true\n→ {{excelOutputPath}}, {{excelWrittenRows}}\n\nCell: filePath=C:\\data\\report.xlsx\nsheetName=Sheet1\ncell=C2\nvalue={{status}}"),
		[StepType.AppendExcelRow] = ("Thêm một dòng mới sau dòng cuối của Sheet.", "filePath=C:\\data\\report.xlsx\nsheetName=Sheet1\nvalues={{name}}|{{email}}|{{status}}\ndelimiter=|"),
		[StepType.ExecuteMacro] = ("Thực thi một Macro VBA trong file Excel đang mở ở cửa sổ hiện tại.\nTự động kết nối tới tiến trình Excel đang mở và chạy Macro được chỉ định.", "MacroName=ExportData\narguments=10, \"Report\"\n→ {{macroResult}}"),
		[StepType.ReadCsv] = ("Đọc CSV vào bảng dữ liệu hiện tại; hỗ trợ field có dấu phẩy, dấu nháy và xuống dòng.", "filePath=C:\\data\\input.csv\ndelimiter=,\nhasHeader=true"),
		[StepType.WriteCsv] = ("Ghi bảng dữ liệu hiện tại ra CSV UTF-8.", "filePath=C:\\output\\result.csv\ndelimiter=,\nincludeHeader=true\noverwrite=true"),
		[StepType.DatabaseQuery] = ("Chạy truy vấn trên SQL Server, Oracle, MySQL, PostgreSQL hoặc MongoDB. Kết quả có thể lưu thành bảng hoặc lấy một cột cụ thể vào biến.", "provider=PostgreSQL\nconnectionString=Host=localhost;Port=5432\ndatabaseName=MyDatabase\ntableName=users\nsqlCommand=SELECT id, name FROM {{table}}\n→ {{dbResult}}, {{dbRowCount}}"),
		[StepType.SendEmail] = ("Gửi email qua SMTP. Mặc định dùng cấu hình SMTP chung trong Settings của ứng dụng — chỉ điền smtpHost khi bước này cần gửi qua một tài khoản SMTP khác (vd Gmail, mailbox riêng của khách hàng). Mật khẩu SMTP lưu trong Windows Credential Manager, không lưu vào file workflow.", "to=manager@company.com\nsubject=Báo cáo {{date}}\nbody=<b>Kết quả:</b> {{summary}}\nattachments=C:\\out\\report.pdf;C:\\out\\log.txt\n\nGhi đè SMTP (tuỳ chọn): smtpHost=smtp.gmail.com\nsmtpPort=587\nsmtpUseSsl=true\nsmtpUsername=bot@company.com\nfromEmail=bot@company.com\nfromName=RPA Bot"),
		[StepType.TcpCommunication] = ("TCP/IP client (TcpClient async). Operation = Connect / Disconnect / Send / Receive / SendAndReceive. Giữ kết nối theo tên qua nhiều bước. Protocol = Raw (Text/Hex); mở rộng MEWTOCOL, MC Protocol, Modbus TCP sau này.", "operation=Connect, host=192.168.0.10, port=502\noperation=SendAndReceive, data=STATUS?, terminator=\\r → {{tcpResponse}}\noperation=Disconnect"),
		[StepType.SerialPort] = ("Mở cổng COM (serial). source=Text: gửi 1 giá trị, đọc phản hồi vào biến. source=TableRows: gửi từng dòng của bảng (Read Excel/CSV/Database Query nạp trước). Dùng cho cân điện tử, Arduino, PLC, máy quét.", "Text:      portName=COM3, sendData=STATUS, lineEnding=CRLF → {{serialResponse}}\nTableRows: portName=COM3, sendColumn=Barcode, delayBetweenMs=200 → {{serialRowsSent}}"),
		[StepType.PlcPanasonic] = ("Kết nối PLC Panasonic (FP series) qua MEWTOCOL-COM — Serial (RS232/485) hoặc Ethernet (TCP). Đọc/ghi word (DT/LD/FL), bit (X/Y/R/L), Set/Reset/Toggle contact, Fill vùng word, hoặc tự gõ lệnh MEWTOCOL thô. Word device địa chỉ thập phân; bit device ký tự cuối là bit hex (R10 = word 1, bit 0).", "transport=TCP, host=192.168.1.5, port=9094\noperation=ReadWord, device=DT100 → {{plcValue}}\noperation=SetBit, device=R10\noperation=RawCommand, command=#RT → {{plcRawResponse}}"),
		[StepType.DeleteFile] = ("Xóa một file. Bật ignoreNotFound để không báo lỗi nếu file không tồn tại.", "path=C:\\temp\\working.csv\nignoreNotFound=true"),
		[StepType.CopyFile] = ("Sao chép file từ nguồn sang đích. Bật overwrite để ghi đè nếu file đích đã tồn tại.", "source=C:\\data\\template.xlsx\ndestination=C:\\output\\report_{{date}}.xlsx\noverwrite=true"),
		[StepType.MoveFile] = ("Di chuyển hoặc đổi tên file. Giữ nguyên thư mục và chỉ đổi tên = rename.", "source=C:\\temp\\data.csv\ndestination=C:\\archive\\data_{{date}}.csv"),
		[StepType.CreateFolder] = ("Tạo thư mục mới. Tự động tạo các thư mục cha nếu chưa tồn tại.", "path=C:\\output\\{{date}}\\reports"),
		[StepType.DeleteFolder] = ("Xóa thư mục. Bật recursive để xóa toàn bộ nội dung bên trong. Cẩn thận — không thể khôi phục.", "path=C:\\temp\\working\nrecursive=true\nignoreNotFound=true"),
		[StepType.ListFiles] = ("Liệt kê file trong thư mục theo pattern. Kết quả là JSON array đường dẫn đầy đủ.", "path=C:\\data\npattern=*.csv\nrecursive=false\n→ {{fileList}}, {{fileCount}}\nDùng Loop count={{fileCount}}"),
		[StepType.FileExists] = ("Kiểm tra file có tồn tại không. Kết quả true/false lưu vào biến chỉ định.", "path={{filePath}}\noutputVariable=fileExists\n→ IF: {{fileExists}} == 'true'"),
		[StepType.FolderExists] = ("Kiểm tra thư mục có tồn tại không. Kết quả true/false lưu vào biến chỉ định.", "path=C:\\output\\{{date}}\noutputVariable=folderExists\n→ IF: {{folderExists}} == 'true'"),
		[StepType.GetFileInfo] = ("Lấy thông tin chi tiết về file: tên, đuôi, kích thước, ngày tạo/sửa.", "path=C:\\data\\report.xlsx\nprefix=file\n→ {{fileName}}, {{fileSizeMB}}, {{fileModified}}"),
		[StepType.HttpRequest] = ("Gọi REST API và các dịch vụ AI (OpenAI, Claude, Ollama) với đầy đủ tùy chọn:\n\n1. Thiết lập nhanh qua CURL:\n   Dán lệnh curl (từ Postman hoặc Swagger). Hệ thống tự động phân tích URL, Headers, Body, API Key. Có sẵn template 'Standard Chat' và 'Advanced Chat' cho yêu cầu có thêm ngữ cảnh.\n\n2. Đồng bộ nội dung đầu vào (input_value):\n   Nhập trực tiếp câu lệnh prompt hoặc biến RPA {{GetData1_Data1}} / {{GetData1_Table1}}. Giá trị tự động đồng bộ 2 chiều vào CURL và Request Body.\n\n3. Bóc tách phản hồi (Response Parsing):\n   • AutoExtract (Khuyên dùng): Tự động trích xuất nội dung trả lời (hỗ trợ OpenAI, Claude, Ollama, generic results.message.text).\n   • JsonPaths / FieldNames / Regex / Python: Cho phép bóc tách tùy biến linh hoạt.\n\n4. Real-time AI Streaming & Dán định dạng gốc (PasteRichFormat):\n   • PasteRichFormat (Mặc định): Tự động chuyển Markdown thành Bảng kẻ ô chuẩn Word/Excel, gạch đầu dòng, in đậm và xuống dòng khi dán vào Word, Teams, Excel, Web.\n   • TypeText: Gõ từng ký tự theo thời gian thực (đã hỗ trợ phím Enter xuống dòng).\n   • \ud83c\udfaf Teach Target: Chọn vị trí ô nhập liệu. Quả cầu AI Processing sẽ tự động hiển thị ở giữa màn hình nơi bạn đã Teach và tự động đặt con trỏ vào ô để nhả kết quả.\n\n5. Các biến trả về sau khi chạy:\n   • {{apiResult}}: Chứa nội dung câu trả lời đã bóc tách hoàn chỉnh.\n   • {{responseBody}}: Toàn bộ chuỗi JSON phản hồi gốc từ API.\n   • {{responseStatus}}: Mã trạng thái HTTP (200 = thành công, 400/401/500 = lỗi).\n   • Lấy trường con: {{responseBody.session_id}} hoặc kiểm tra IF: {{responseStatus}} == '200'.", "── Ví dụ gọi AI service ──\nurl=https://api.example.com/v1/chat\nmethod=POST\nauthType=ApiKey\nauthHeader=x-api-key\nauthValue={{apiKey}}\nstreamMode=PasteRichFormat\n\n→ {{apiResult}}        = Nội dung phân tích đã định dạng\n→ {{responseStatus}}  = 200\n→ {{responseBody}}    = Full JSON"),
		[StepType.ParseApiResponse] = ("Lọc và định dạng response API bằng AutoExtract, nhiều JSON Path dự phòng, tên field, Regex hoặc giữ nguyên dữ liệu.", "input={{responseBody}}\nparseMode=AutoExtract\noutputVariable=apiResult"),
		[StepType.GetTriggerVariable] = ("Đọc trigger và tự động dán (Ctrl+V) vào cửa sổ đích (Zalo, Teams, Excel...). Lưu giá trị vào biến {{triggerContent}} / {{triggerOutput}}.", "windowTitle=Zalo\nautoPaste=true\ndelayMs=200\ntableFormat=Auto\n\n→ Tự động format bảng chuẩn hoặc text để dán vào cửa sổ đích."),
		[StepType.PasteToWindow] = ("Paste dữ liệu vào cửa sổ ứng dụng khác qua Ctrl+V. (Đã gộp vào Get Trigger Content)", "windowTitle=Zalo\ndelayMs=300\n\nTableTrigger → paste bảng qua Excel (căn cột chuẩn)\nTrigger JSON thường → paste text"),
		[StepType.RunCommand] = ("Chạy lệnh terminal (cmd/powershell/bash) ẩn — không mở cửa sổ. Capture stdout, stderr và exit code vào biến.\n\nTham số:\n  shell            = cmd | powershell | bash\n  command          = lệnh cần chạy (hỗ trợ {{variable}})\n  workingDirectory = thư mục làm việc (để trống = thư mục hiện tại)\n  outputVariable   = tên biến nhận stdout\n  errorVariable    = tên biến nhận stderr (để trống = bỏ qua)\n  exitCodeVariable = tên biến nhận exit code\n  failOnError      = true → dừng nếu exit code ≠ 0", "── CMD ──\nshell=cmd\ncommand=dir C:\\data\\*.xlsx /b\noutputVariable=fileList\n\n── PowerShell ──\nshell=powershell\ncommand=Get-Date -Format 'yyyy-MM-dd'\noutputVariable=today\n\n── Dùng biến ──\ncommand=copy \"{{sourceFile}}\" \"{{destFolder}}\"\n\n── Ping kiểm tra mạng ──\ncommand=ping -n 1 google.com\nexitCodeVariable=pingResult\nfailOnError=false\n→ IF {{pingResult}} == '0' thì có mạng"),
		[StepType.RunScript] = ("Chạy đoạn code C# ngay trong luồng RPA. Dùng để xử lý chuỗi, tính toán, định dạng dữ liệu.\n\nAPI có sẵn trong script:\n  Get(\"varName\")        → đọc biến RPA\n  Set(\"varName\", value) → ghi biến RPA\n  Variables             → Dictionary<string,object?> snapshot\n\nThư viện sẵn có: System, Linq, Text, IO, Regex, Math\nGiá trị return (biểu thức cuối) → outputVariable", "── Ghép họ tên ──\nvar ho = Get(\"ho\");\nvar ten = Get(\"ten\");\nreturn $\"{ho} {ten}\".Trim();\n\n── Định dạng số ──\nvar n = int.Parse(Get(\"amount\"));\nreturn n.ToString(\"N0\");  // → 1,234,567\n\n── Tách email domain ──\nvar email = Get(\"email\");\nreturn email.Split('@').Last();\n\n── Tính ngày ──\nvar d = DateTime.Parse(Get(\"ngay\"));\nreturn d.AddDays(30).ToString(\"dd/MM/yyyy\");\n\n── Ghi nhiều biến ──\nSet(\"upper\", Get(\"name\").ToUpper());\nSet(\"len\", Get(\"name\").Length);\nreturn \"done\";"),
		[StepType.CallJob] = ("Gọi một Job đã lưu trong thư viện như một bước con. Job con thừa kế toàn bộ biến từ job cha và chạy đồng bộ (chờ xong mới tiếp).\n\nTham số:\n  jobName = tên job trong thư viện (không cần .json)\n\nLưu ý:\n  • Biến Set() trong job con có hiệu lực ở job cha\n  • Nếu job con thất bại → bước này fail (trừ khi ContinueOnError=true)\n  • Tránh vòng lặp: job A gọi B, B gọi lại A", "── Gọi job xử lý data ──\njobName=XuLyBaoCao\n→ chạy xong job 'XuLyBaoCao.json' rồi tiếp tục\n\n── Dùng biến để chọn job động ──\njobName={{loaiJob}}\n→ nếu {{loaiJob}}='BaoCaoThang' thì gọi job đó\n\n── Workflow phân tầng ──\nJob Chính:\n  Step 1: Get Trigger Content\n  Step 2: Call Job → 'XacThucDuLieu'\n  Step 3: Call Job → 'PasteVaoZalo'"),
		[StepType.ShowPopup] = ("Hiển thị popup thông báo hoặc hỏi người dùng. Hỗ trợ nội dung tĩnh, chạy ngang kiểu LED hoặc chạy từ dưới lên.", "message={{apiResult}}\nscrollMode=HorizontalLed\nscrollSpeed=60\nscrollLoop=true"),
		[StepType.ScrollingPopup] = ("Popup chuyên chạy chữ mượt, nhẹ và không dùng nền mạng động. Hỗ trợ bảng LED ngang và cuộn nội dung từ dưới lên.", "message={{apiResult}}\ndirection=VerticalUp\nspeed=60\nfontSize=28\nloop=true")
	};

	private static readonly Dictionary<string, (string Desc, string Example)> _paramHelp;

	private static readonly Dictionary<string, string> _paramHelpEn;

	private readonly List<(string Key, string Label)> _helpFields = new List<(string, string)>();

	private Window? _paramHelpWin;

	private StepType? _paramHelpStep;





































	public double StepCardWidth
	{
		get
		{
			return (double)GetValue(StepCardWidthProperty);
		}
		set
		{
			SetValue(StepCardWidthProperty, value);
		}
	}

	public double StepCardScale
	{
		get
		{
			return (double)GetValue(StepCardScaleProperty);
		}
		set
		{
			SetValue(StepCardScaleProperty, value);
		}
	}

	private static LocalizationService Loc => LocalizationService.Instance;

	public WorkflowEditorView()
	{
		InitializeComponent();
		ListViewPanel.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler(ListPanel_MouseDown), handledEventsToo: true);
		ListViewPanel.AddHandler(UIElement.MouseMoveEvent, new System.Windows.Input.MouseEventHandler(ListPanel_MouseMove), handledEventsToo: true);
		ListViewPanel.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler(ListPanel_MouseUp), handledEventsToo: true);
		base.Loaded += OnLoaded;
		base.DataContextChanged += OnDataContextChanged;
		Loc.LanguageChanged += delegate
		{
			CloseParamHelp();
			if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
			{
				FilterToolbox(ToolboxSearch?.Text ?? "");
				UpdatePropertiesPanel(workflowEditorViewModel.SelectedNode);
			}
		};
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (base.DataContext is WorkflowEditorViewModel vm)
		{
			PopulateToolbox(vm);
		}
		UpdateStepColumnLayout();
	}

	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		object dataContext = base.DataContext;
		WorkflowEditorViewModel vm = dataContext as WorkflowEditorViewModel;
		if (vm == null)
		{
			return;
		}
		vm.PropertyChanged += delegate(object? _, PropertyChangedEventArgs args)
		{
			if (args.PropertyName == "SelectedNode")
			{
				UpdatePropertiesPanel(vm.SelectedNode);
			}
		};
		vm.Nodes.CollectionChanged += delegate
		{
			UpdateStepColumnLayout();
		};
		vm.StepExecutionFinished += delegate(object? _, StepNodeViewModel node)
		{
			if (vm.SelectedNode == node)
			{
				UpdatePropertiesPanel(node);
			}
		};
	}

	private void PopulateToolbox(WorkflowEditorViewModel vm)
	{
		_toolboxGroups = new(string, (StepType, string)[])[11]
		{
			("\ud83d\uddb1 Mouse & Click", new(StepType, string)[7]
			{
				(StepType.Click, "Click"),
				(StepType.ClickContinues, "Click continues"),
				(StepType.DoubleClick, "Double Click"),
				(StepType.RightClick, "Right Click"),
				(StepType.MouseMove, "Mouse Move"),
				(StepType.MouseScroll, "Mouse Scroll"),
				(StepType.DragDrop, "Drag & Drop")
			}),
			("⌨ Keyboard", new(StepType, string)[4]
			{
				(StepType.TypeText, "Type Text"),
				(StepType.KeyPress, "Key Press"),
				(StepType.HotKey, "Hotkey"),
				(StepType.PasteToWindow, "Paste To Window")
			}),
			("\ud83e\ude9f Window & App", new(StepType, string)[8]
			{
				(StepType.OpenApp, "Open App"),
				(StepType.FocusWindow, "Focus Window"),
				(StepType.CloseWindow, "Close Window"),
				(StepType.CloseApp, "Close App"),
				(StepType.ShutdownPC, "Shutdown PC"),
				(StepType.MinimizeWindow, "Minimize Window"),
				(StepType.MaximizeWindow, "Maximize Window"),
				(StepType.Delay, "Delay")
			}),
			("\ud83d\uddbc Screen & Vision", new(StepType, string)[25]
			{
				(StepType.Screenshot, "Screenshot"),
				(StepType.RecordScreen, "Record Screen Video"),
				(StepType.ImageClick, "Image Click"),
				(StepType.WaitForImage, "Wait For Image"),
				(StepType.FindElement, "Find Element"),
				(StepType.GetUiValue, "Get UI Value"),
				(StepType.SetUiValue, "Set UI Value"),
				(StepType.SelectUiOption, "Select UI Option"),
				(StepType.SetUiChecked, "Set UI Checked"),
				(StepType.WaitForUiElementDisappear, "Wait UI Element Disappear"),
				(StepType.InvokeUiElement, "Invoke UI Element"),
				(StepType.FocusUiElement, "Focus UI Element"),
				(StepType.ExpandCollapseUiElement, "Expand / Collapse UI"),
				(StepType.ScrollUiElement, "Scroll UI Element"),
				(StepType.SetUiWindowState, "Set UI Window State"),
				(StepType.WaitForUiElement, "Wait For UI Element"),
				(StepType.ScrollUiElementIntoView, "Scroll UI Into View"),
				(StepType.SetUiRangeValue, "Set UI Range Value"),
				(StepType.SelectUiItem, "Select UI List Item"),
				(StepType.CloseUiWindow, "Close UI Window"),
				(StepType.TransformUiElement, "Move / Resize UI Element"),
				(StepType.GetUiProperties, "Get UI Properties"),
				(StepType.ReadScreenText, "GetData"),
				(StepType.SetData, "SetData"),
				(StepType.ReadBarcode, "Read Barcode / QR Code")
			}),
			("⚙ Logic & Control", new(StepType, string)[24]
			{
				(StepType.If, "If"),
				(StepType.Else, "Else"),
				(StepType.EndIf, "End If"),
				(StepType.Switch, "Switch"),
				(StepType.Case, "Case"),
				(StepType.Default, "Default"),
				(StepType.EndSwitch, "End Switch"),
				(StepType.Loop, "Loop"),
				(StepType.MonitorUntil, "Monitor Until"),
				(StepType.EndLoop, "End Loop"),
				(StepType.ForEach, "For Each"),
				(StepType.EndForEach, "End For Each"),
				(StepType.RetryBlock, "Retry Block"),
				(StepType.EndRetry, "End Retry"),
				(StepType.Break, "Break (exit Loop)"),
				(StepType.TryCatchFinally, "Try / Catch / Finally"),
				(StepType.WaitUntil, "Wait Until"),
				(StepType.SetVariable, "Set Variable"),
				(StepType.GetVariable, "Get Variable"),
				(StepType.DateTime, "Date Time"),
				(StepType.Math, "Math"),
				(StepType.Text, "Text"),
				(StepType.Log, "Log Message"),
				(StepType.Comment, "Comment")
			}),
			("\ud83d\udcc4 Data & File", new(StepType, string)[16]
			{
				(StepType.ReadFile, "Read File"),
				(StepType.WriteFile, "Write File"),
				(StepType.AppendFile, "Append File"),
				(StepType.ReadExcel, "Read Excel"),
				(StepType.WriteExcel, "Write Excel"),
				(StepType.AppendExcelRow, "Append Excel Row"),
				(StepType.ExecuteMacro, "Execute Macro"),
				(StepType.ReadCsv, "Read CSV"),
				(StepType.WriteCsv, "Write CSV"),
				(StepType.DatabaseQuery, "Database Query"),
				(StepType.SerialPort, "Serial / COM Port"),
				(StepType.TcpCommunication, "TCP/IP Communication"),
				(StepType.PlcPanasonic, "PLC Panasonic (MEWTOCOL)"),
				(StepType.SetClipboard, "Set Clipboard"),
				(StepType.GetClipboard, "Get Clipboard"),
				(StepType.SendEmail, "Send Email")
			}),
			("\ud83d\udcc1 File & Folder", new(StepType, string)[9]
			{
				(StepType.DeleteFile, "Delete File"),
				(StepType.CopyFile, "Copy File"),
				(StepType.MoveFile, "Move / Rename File"),
				(StepType.CreateFolder, "Create Folder"),
				(StepType.DeleteFolder, "Delete Folder"),
				(StepType.ListFiles, "List Files"),
				(StepType.FileExists, "File Exists?"),
				(StepType.FolderExists, "Folder Exists?"),
				(StepType.GetFileInfo, "Get File Info")
			}),
			("⚡ HTTP / API", new(StepType, string)[2]
			{
				(StepType.HttpRequest, "HTTP Request"),
				(StepType.ParseApiResponse, "Parse API Response")
			}),
			("\ud83d\udcbb Script", new(StepType, string)[3]
			{
				(StepType.RunCommand, "Run Command"),
				(StepType.RunScript, "Run Script (C#)"),
				(StepType.CallJob, "Call Job")
			}),
			("\ud83c\udf10 Browser", new(StepType, string)[32]
			{
				(StepType.OpenBrowser, "Open Browser"),
				(StepType.NavigateTo, "Navigate To URL"),
				(StepType.CloseBrowser, "Close Browser"),
				(StepType.WebClick, "Web Click"),
				(StepType.WebDoubleClick, "Web Double Click"),
				(StepType.WebRightClick, "Web Right Click"),
				(StepType.WebHover, "Web Hover"),
				(StepType.WebType, "Web Type Text"),
				(StepType.WebPressKey, "Web Press Key"),
				(StepType.WebSelectOption, "Web Select Option"),
				(StepType.WebSetChecked, "Web Check / Uncheck"),
				(StepType.WebUploadFile, "Web Upload File"),
				(StepType.WebDownload, "Web Download File"),
				(StepType.WebGetText, "Web Get Text"),
				(StepType.WebGetAttribute, "Web Get Attribute"),
				(StepType.WebGetPageInfo, "Get Page URL / Title"),
				(StepType.WebWaitForElement, "Wait For Web Element"),
				(StepType.WebWaitForUrl, "Wait For URL"),
				(StepType.WebSwitchFrame, "Switch Web Frame"),
				(StepType.WebSwitchTab, "Switch Browser Tab"),
				(StepType.WebDismissPopup, "Dismiss Web Popup"),
				(StepType.WebRunScript, "Run JavaScript"),
				(StepType.WebTakeScreenshot, "Web Screenshot"),
				(StepType.WebScroll, "Web Scroll"),
				(StepType.WebDragDrop, "Web Drag & Drop"),
				(StepType.WebExtractTable, "Extract Web Table"),
				(StepType.WebGetElementCount, "Count Web Elements"),
				(StepType.StartNetworkCapture, "Start Network Capture"),
				(StepType.StopNetworkCapture, "Stop Network Capture"),
				(StepType.ReadNetworkCapture, "Read Network Capture"),
				(StepType.OpenEdge, "Open Edge"),
				(StepType.MinimizeEdge, "Minimize Edge")
			}),
			("⚡ Trigger & Misc", new(StepType, string)[3]
			{
				(StepType.GetTriggerVariable, "Get Trigger Content"),
				(StepType.ShowPopup, "Show Popup"),
				(StepType.ScrollingPopup, "Scrolling Text Popup")
			})
		};
		FilterToolbox("");
	}

	private void FilterToolbox(string query)
	{
		ToolboxPanel.Children.Clear();
		string value = query.Trim();
		int value2 = _toolboxGroups.Sum(((string groupName, (StepType stepType, string label)[] items) g) => g.items.Length);
		(string, (StepType, string)[])[] toolboxGroups;
		if (string.IsNullOrEmpty(value))
		{
			AddToolboxSummary($"{value2} actions  •  {_toolboxGroups.Length} groups");
			int num = 0;
			toolboxGroups = _toolboxGroups;
			for (int num2 = 0; num2 < toolboxGroups.Length; num2++)
			{
				var (groupName, array) = toolboxGroups[num2];
				var (hex, hex2) = GroupHeaderColor(groupName);
				ToolboxPanel.Children.Add(new Border
				{
					Background = Brush(hex),
					Margin = new Thickness(4.0, 8.0, 4.0, 3.0),
					Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
					Child = new TextBlock
					{
						Text = $"{HelpLocalization.GroupLabel(groupName, Loc.Language)} ({array.Length})",
						Foreground = Brush(hex2),
						FontSize = 10.0,
						FontWeight = FontWeights.Bold
					}
				});
				(StepType, string)[] array2 = array;
				for (int num3 = 0; num3 < array2.Length; num3++)
				{
					(StepType, string) tuple3 = array2[num3];
					StepType item = tuple3.Item1;
					string item2 = tuple3.Item2;
					string value3 = HelpLocalization.ActionLabel(item, item2, Loc.Language);
					ToolboxPanel.Children.Add(CreateToolboxItem(item, $"{++num}. {value3}"));
				}
			}
			return;
		}
		int num4 = 0;
		int num5 = 0;
		toolboxGroups = _toolboxGroups;
		for (int num2 = 0; num2 < toolboxGroups.Length; num2++)
		{
			(StepType, string)[] array2 = toolboxGroups[num2].Item2;
			for (int num3 = 0; num3 < array2.Length; num3++)
			{
				(StepType, string) tuple4 = array2[num3];
				StepType item3 = tuple4.Item1;
				string item4 = tuple4.Item2;
				num5++;
				if (item4.Contains(value, StringComparison.OrdinalIgnoreCase) || item3.ToString().Contains(value, StringComparison.OrdinalIgnoreCase))
				{
					string value4 = HelpLocalization.ActionLabel(item3, item4, Loc.Language);
					ToolboxPanel.Children.Add(CreateToolboxItem(item3, $"{num5}. {value4}"));
					num4++;
				}
			}
		}
		if (num4 == 0)
		{
			ToolboxPanel.Children.Add(new TextBlock
			{
				Text = "No actions found",
				Foreground = Brush("#455A64"),
				FontSize = 11.0,
				FontStyle = FontStyles.Italic,
				Margin = new Thickness(8.0, 12.0, 0.0, 0.0)
			});
		}
		else
		{
			ToolboxPanel.Children.Insert(0, BuildToolboxSummaryBorder($"{num4} / {value2} actions"));
		}
	}

	private void AddToolboxSummary(string text)
	{
		ToolboxPanel.Children.Add(BuildToolboxSummaryBorder(text));
	}

	private static Border BuildToolboxSummaryBorder(string text)
	{
		return new Border
		{
			Background = Brush("#0D1B2E"),
			BorderBrush = Brush("#24405F"),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(4.0, 6.0, 4.0, 2.0),
			Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
			Child = new TextBlock
			{
				Text = text,
				Foreground = Brush("#7FA8D0"),
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold
			}
		};
	}

	private static (string bg, string fg) GroupHeaderColor(string groupName)
	{
		if (groupName.StartsWith("\ud83d\uddb1"))
		{
			return (bg: "#1A3A5C", fg: "#64B5F6");
		}
		if (groupName.StartsWith("⌨"))
		{
			return (bg: "#0D2137", fg: "#81D4FA");
		}
		if (groupName.StartsWith("\ud83e\ude9f"))
		{
			return (bg: "#1B3A2D", fg: "#69F0AE");
		}
		if (groupName.StartsWith("\ud83d\uddbc"))
		{
			return (bg: "#3E2723", fg: "#FFAB91");
		}
		if (groupName.StartsWith("⚙"))
		{
			return (bg: "#311B92", fg: "#CE93D8");
		}
		if (groupName.StartsWith("\ud83c\udf10") && groupName.Contains("Web"))
		{
			return (bg: "#1A237E", fg: "#90CAF9");
		}
		if (groupName.StartsWith("\ud83c\udf10"))
		{
			return (bg: "#0D47A1", fg: "#82B1FF");
		}
		if (groupName.StartsWith("\ud83d\udcc4"))
		{
			return (bg: "#1B5E20", fg: "#A5D6A7");
		}
		if (groupName.StartsWith("\ud83d\udcc1"))
		{
			return (bg: "#33691E", fg: "#C5E1A5");
		}
		if (groupName.StartsWith("⚡") && groupName.Contains("HTTP"))
		{
			return (bg: "#BF360C", fg: "#FFCCBC");
		}
		if (groupName.StartsWith("⚡"))
		{
			return (bg: "#004D40", fg: "#80CBC4");
		}
		if (groupName.StartsWith("\ud83d\udcbb"))
		{
			return (bg: "#212121", fg: "#EEEEEE");
		}
		return (bg: "#263238", fg: "#B0BEC5");
	}

	private void ToolboxSearch_TextChanged(object sender, TextChangedEventArgs e)
	{
		string text = ToolboxSearch.Text;
		FilterToolbox(text);
	}

	private void ToolboxSearchClear_Click(object sender, RoutedEventArgs e)
	{
		ToolboxSearch.Clear();
		ToolboxSearch.Focus();
	}

	private Border CreateToolboxItem(StepType stepType, string label)
	{
		System.Windows.Media.Color color = StepTypeToColorConverter.GetColor(stepType);
		SolidColorBrush background = Brush("#16213E");
		SolidColorBrush hoverBackground = Brush("#22354F");
		SolidColorBrush selectedBackground = Brush("#224E7A");
		SolidColorBrush borderBrush = Brush("#527196");
		System.Windows.Media.Color color2 = color;
		if (color.R == 25 && color.G == 118 && color.B == 210)
		{
			color2 = System.Windows.Media.Color.FromRgb(66, 165, 245);
		}
		else if (color.R == 0 && color.G == 172 && color.B == 193)
		{
			color2 = System.Windows.Media.Color.FromRgb(0, 229, byte.MaxValue);
		}
		else if (color.R == 67 && color.G == 160 && color.B == 71)
		{
			color2 = System.Windows.Media.Color.FromRgb(129, 199, 132);
		}
		else if (color.R == 244 && color.G == 81 && color.B == 30)
		{
			color2 = System.Windows.Media.Color.FromRgb(byte.MaxValue, 112, 67);
		}
		else if (color.R == 142 && color.G == 36 && color.B == 170)
		{
			color2 = System.Windows.Media.Color.FromRgb(234, 128, 252);
		}
		else if (color.R == 57 && color.G == 73 && color.B == 171)
		{
			color2 = System.Windows.Media.Color.FromRgb(130, 177, byte.MaxValue);
		}
		else if (color.R == 0 && color.G == 137 && color.B == 123)
		{
			color2 = System.Windows.Media.Color.FromRgb(38, 166, 154);
		}
		else if (color.R == 124 && color.G == 179 && color.B == 66)
		{
			color2 = System.Windows.Media.Color.FromRgb(156, 204, 101);
		}
		else if (color.R == 229 && color.G == 57 && color.B == 53)
		{
			color2 = System.Windows.Media.Color.FromRgb(byte.MaxValue, 82, 82);
		}
		else if (color.R == 84 && color.G == 110 && color.B == 122)
		{
			color2 = System.Windows.Media.Color.FromRgb(144, 164, 174);
		}
		else if (color.R == 0 && color.G == 120 && color.B == 212)
		{
			color2 = System.Windows.Media.Color.FromRgb(64, 196, byte.MaxValue);
		}
		else if (color.R == 109 && color.G == 76 && color.B == 65)
		{
			color2 = System.Windows.Media.Color.FromRgb(215, 204, 200);
		}
		SolidColorBrush iconBrush = new SolidColorBrush(color2);
		Border border = new Border
		{
			Margin = new Thickness(2.0),
			Background = background,
			BorderBrush = borderBrush,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(10.0, 7.0, 10.0, 7.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			Tag = stepType
		};
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(34.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.Children.Add(new PackIcon
		{
			Kind = StepTypeToIconConverter.GetIcon(stepType),
			Width = 22.0,
			Height = 22.0,
			Foreground = iconBrush,
			VerticalAlignment = VerticalAlignment.Center
		});
		TextBlock labelText = new TextBlock
		{
			Text = label,
			Foreground = Brush("#ECEFF1"),
			FontSize = 12.0,
			FontWeight = FontWeights.Medium,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(labelText, 1);
		grid.Children.Add(labelText);
		border.Child = grid;
		if (_descriptions.TryGetValue(stepType, out (string, string) value))
		{
			string desc = HelpLocalization.ActionDescription(label, value.Item1, Loc.Language);
			border.ToolTip = BuildActionTooltip(label, desc, value.Item2);
			ToolTipService.SetInitialShowDelay(border, 500);
			ToolTipService.SetPlacement(border, PlacementMode.Right);
		}
		UpdateSelectionStyle();
		border.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (s is Border { Tag: var tag } border2 && tag is StepType stepType2)
			{
				if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.None)
				{
					if (!_selectedToolboxSteps.Remove(stepType2))
					{
						_selectedToolboxSteps.Add(stepType2);
					}
					_toolboxSelectionActive = true;
					UpdateSelectionStyle();
					Focus();
					e.Handled = true;
				}
				else
				{
					StepType[] array = (_selectedToolboxSteps.Contains(stepType2) ? _selectedToolboxSteps.ToArray() : new StepType[1] { stepType2 });
					System.Windows.DataObject dataObject = new System.Windows.DataObject();
					dataObject.SetData("StepTypes", array);
					dataObject.SetData(System.Windows.DataFormats.UnicodeText, "rpa-steps:" + string.Join(",", array));
					DragDrop.DoDragDrop(border2, dataObject, System.Windows.DragDropEffects.Copy);
				}
			}
		};
		border.MouseEnter += delegate
		{
			UpdateSelectionStyle(isHovered: true);
		};
		border.MouseLeave += delegate
		{
			UpdateSelectionStyle();
		};
		return border;
		void UpdateSelectionStyle(bool isHovered = false)
		{
			bool flag = _selectedToolboxSteps.Contains(stepType);
			border.Background = (flag ? selectedBackground : (isHovered ? hoverBackground : background));
			border.BorderBrush = ((flag || isHovered) ? iconBrush : borderBrush);
			border.BorderThickness = ((flag || isHovered) ? new Thickness(2.0) : new Thickness(1.0));
			labelText.Foreground = ((flag || isHovered) ? Brush("White") : Brush("#ECEFF1"));
		}
	}

	public void FocusRunningStep(string stepId)
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		StepNodeViewModel runningNode = workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel node) => node.Id == stepId);
		if (runningNode == null)
		{
			return;
		}
		foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
		{
			node.IsSelected = node == runningNode;
			node.IsCurrent = node == runningNode;
			node.IsExecuting = node == runningNode;
		}
		workflowEditorViewModel.SelectedNode = runningNode;
		base.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
		{
			StepList.UpdateLayout();
			if (StepList.ItemContainerGenerator.ContainerFromItem(runningNode) is FrameworkElement frameworkElement)
			{
				frameworkElement.BringIntoView();
			}
		});
	}

	private void StepListScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		UpdateStepColumnLayout();
	}

	private void StepListScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
	{
		if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
		{
			double value = StepCardScale + ((e.Delta > 0) ? 0.05 : (-0.05));
			StepCardScale = Math.Clamp(value, 0.4, 2.5);
			e.Handled = true;
		}
		else
		{
			StepListScrollViewer.ScrollToHorizontalOffset(StepListScrollViewer.HorizontalOffset - (double)e.Delta);
			e.Handled = true;
		}
	}


	private void UpdateStepColumnLayout()
	{
		if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
		{
			double num = 56.0 * StepCardScale + 8.0 + 1.0;
			double num2 = Math.Max(num, StepListScrollViewer.ActualHeight - 32.0);
			int num3 = Math.Max(1, (int)(num2 / num));
			int num4 = (int)Math.Ceiling((double)workflowEditorViewModel.Nodes.Count / (double)num3);
			int num5 = Math.Max(1, num4 + 1);
			StepCardWidth = 340.0;
			double num6 = (StepCardWidth + 8.0) * (double)num5 + 24.0;
			if (num6 > StepListScrollViewer.ActualWidth)
			{
				StepList.Width = num6;
			}
			else
			{
				StepList.Width = double.NaN;
			}
		}
	}

	private static System.Windows.Controls.ToolTip BuildActionTooltip(string title, string desc, string example)
	{
		StackPanel stackPanel = new StackPanel
		{
			MaxWidth = 300.0,
			Margin = new Thickness(2.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = title,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#42A5F5"),
			FontSize = 12.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = desc,
			Foreground = Brush("#B0BEC5"),
			FontSize = 11.0,
			TextWrapping = TextWrapping.Wrap
		});
		if (!string.IsNullOrWhiteSpace(example))
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = Loc.T("Ví dụ:", "Example:", "예시:"),
				Foreground = Brush("#607D8B"),
				FontSize = 10.0,
				Margin = new Thickness(0.0, 8.0, 0.0, 3.0)
			});
			stackPanel.Children.Add(new Border
			{
				Background = Brush("#0A1526"),
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
				Child = new TextBlock
				{
					Text = example,
					Foreground = Brush("#80CBC4"),
					FontSize = 10.0,
					FontFamily = new System.Windows.Media.FontFamily("Consolas"),
					TextWrapping = TextWrapping.Wrap
				}
			});
		}
		return new System.Windows.Controls.ToolTip
		{
			Content = stackPanel,
			Background = Brush("#1A2535"),
			BorderBrush = Brush("#2A3F5F"),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(10.0, 8.0, 10.0, 10.0)
		};
	}

	private void StepList_DragOver(object sender, System.Windows.DragEventArgs e)
	{
		e.Effects = (e.Data.GetDataPresent("StepTypes") ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.None);
		e.Handled = true;
	}

	private void StepList_Drop(object sender, System.Windows.DragEventArgs e)
	{
		if (base.DataContext is WorkflowEditorViewModel viewModel && e.Data.GetData("StepTypes") is StepType[] stepTypes)
		{
			StepNodeViewModel fallbackDropTarget = null;
			if (e.OriginalSource is DependencyObject element)
			{
				fallbackDropTarget = FindAncestorNode(element);
			}
			AddToolboxSteps(viewModel, stepTypes, fallbackDropTarget);
			ClearToolboxSelection();
		}
	}

	private void ClearToolboxSelection()
	{
		_selectedToolboxSteps.Clear();
		_toolboxSelectionActive = false;
		FilterToolbox(ToolboxSearch.Text);
	}

	private void AddToolboxSteps(WorkflowEditorViewModel viewModel, IEnumerable<StepType> stepTypes, StepNodeViewModel? fallbackDropTarget = null)
	{
		StepNodeViewModel stepNodeViewModel = viewModel.Nodes.Where((StepNodeViewModel node) => node.IsSelected).ToList().LastOrDefault() ?? viewModel.SelectedNode ?? fallbackDropTarget;
		int num = ((stepNodeViewModel != null) ? (viewModel.Nodes.IndexOf(stepNodeViewModel) + 1) : (-1));
		StepNodeViewModel lastInserted = null;
		if (num < 0 || num > viewModel.Nodes.Count)
		{
			foreach (StepType stepType in stepTypes)
			{
				viewModel.AddStep(stepType, new System.Windows.Point(300.0, 100 + viewModel.Nodes.Count * 160));
				lastInserted = viewModel.SelectedNode;
			}
		}
		else
		{
			foreach (StepType stepType2 in stepTypes)
			{
				int count = viewModel.Nodes.Count;
				viewModel.InsertStep(stepType2, num);
				int val = viewModel.Nodes.Count - count;
				num += Math.Max(1, val);
				lastInserted = viewModel.SelectedNode;
			}
		}
		if (lastInserted == null)
		{
			return;
		}
		SetCurrentNode(viewModel, lastInserted);
		base.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
		{
			StepList.UpdateLayout();
			if (StepList.ItemContainerGenerator.ContainerFromItem(lastInserted) is FrameworkElement frameworkElement)
			{
				frameworkElement.BringIntoView();
			}
		});
	}

	private static StepNodeViewModel? FindAncestorNode(DependencyObject? element)
	{
		while (element != null)
		{
			if (element is FrameworkElement { Tag: StepNodeViewModel tag })
			{
				return tag;
			}
			if (element is FrameworkElement { DataContext: StepNodeViewModel dataContext })
			{
				return dataContext;
			}
			element = VisualTreeHelper.GetParent(element);
		}
		return null;
	}

	private void StepItem_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (!(sender is Border { Tag: StepNodeViewModel tag }) || !(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			Focus();
			return;
		}
		if (tag.HasError)
		{
			tag.HasError = false;
			tag.ErrorMessage = null;
		}
		_toolboxSelectionActive = false;
		SetCurrentNode(workflowEditorViewModel, tag);
		if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.None)
		{
			tag.IsSelected = !tag.IsSelected;
			workflowEditorViewModel.SelectedNode = (tag.IsSelected ? tag : workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel n) => n.IsSelected));
			_stepWasClicked = true;
			e.Handled = true;
			Focus();
			return;
		}
		if ((Keyboard.Modifiers & ModifierKeys.Shift) != ModifierKeys.None && workflowEditorViewModel.SelectedNode != null)
		{
			int num = workflowEditorViewModel.Nodes.IndexOf(workflowEditorViewModel.SelectedNode);
			int num2 = workflowEditorViewModel.Nodes.IndexOf(tag);
			if (num >= 0 && num2 >= 0)
			{
				foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
				{
					node.IsSelected = false;
				}
				int num3 = Math.Min(num, num2);
				int num4 = Math.Max(num, num2);
				for (int num5 = num3; num5 <= num4; num5++)
				{
					workflowEditorViewModel.Nodes[num5].IsSelected = true;
				}
				workflowEditorViewModel.SelectedNode = tag;
			}
			_stepWasClicked = true;
			e.Handled = true;
			Focus();
			return;
		}
		if (e.ClickCount == 2)
		{
			if (!tag.IsSelected)
			{
				foreach (StepNodeViewModel node2 in workflowEditorViewModel.Nodes)
				{
					node2.IsSelected = false;
				}
				tag.IsSelected = true;
				workflowEditorViewModel.SelectedNode = tag;
			}
			StartInlineRename(tag);
			_stepWasClicked = true;
			e.Handled = true;
			return;
		}
		foreach (StepNodeViewModel node3 in workflowEditorViewModel.Nodes)
		{
			node3.IsSelected = false;
		}
		tag.IsSelected = true;
		workflowEditorViewModel.SelectedNode = tag;
		_potentialDragNode = tag;
		_dragStartScreen = e.GetPosition(null);
		_stepWasClicked = true;
		Focus();
	}

	private void StepItem_RightClick(object sender, MouseButtonEventArgs e)
	{
		if (!(sender is Border { Tag: StepNodeViewModel tag }) || !(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		SetCurrentNode(workflowEditorViewModel, tag);
		if (!tag.IsSelected)
		{
			foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
			{
				node.IsSelected = false;
			}
			tag.IsSelected = true;
			workflowEditorViewModel.SelectedNode = tag;
		}
		e.Handled = true;
	}

	private static void SetCurrentNode(WorkflowEditorViewModel viewModel, StepNodeViewModel currentNode)
	{
		foreach (StepNodeViewModel node in viewModel.Nodes)
		{
			node.IsCurrent = node == currentNode;
		}
	}

	private void SelectPreviousStep_Click(object sender, RoutedEventArgs e)
	{
		SelectAdjacentStep(-1);
	}

	private void SelectNextStep_Click(object sender, RoutedEventArgs e)
	{
		SelectAdjacentStep(1);
	}

	private void SelectAdjacentStep(int offset)
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel) || workflowEditorViewModel.Nodes.Count == 0)
		{
			return;
		}
		StepNodeViewModel stepNodeViewModel = workflowEditorViewModel.SelectedNode ?? workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel node) => node.IsCurrent);
		int index = Math.Clamp(((stepNodeViewModel != null) ? workflowEditorViewModel.Nodes.IndexOf(stepNodeViewModel) : ((offset > 0) ? (-1) : workflowEditorViewModel.Nodes.Count)) + offset, 0, workflowEditorViewModel.Nodes.Count - 1);
		StepNodeViewModel stepNodeViewModel2 = workflowEditorViewModel.Nodes[index];
		foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
		{
			node.IsSelected = false;
		}
		stepNodeViewModel2.IsSelected = true;
		SetCurrentNode(workflowEditorViewModel, stepNodeViewModel2);
		workflowEditorViewModel.SelectedNode = stepNodeViewModel2;
		if (StepList.ItemContainerGenerator.ContainerFromItem(stepNodeViewModel2) is FrameworkElement frameworkElement)
		{
			frameworkElement.BringIntoView();
		}
		Focus();
	}

	private void StepContextMenu_Opened(object sender, RoutedEventArgs e)
	{
		if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
		{
			int num = workflowEditorViewModel.Nodes.Count((StepNodeViewModel n) => n.IsSelected);
			string text = ((num > 1) ? $" ({num} items)" : "");
			StepNodeViewModel stepNodeViewModel = workflowEditorViewModel.SelectedNode ?? workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel n) => n.IsSelected);
			bool flag = stepNodeViewModel != null;
			int value = (flag ? (workflowEditorViewModel.Nodes.IndexOf(stepNodeViewModel) + 1) : 0);
			MenuRunThisStep.IsEnabled = flag;
			MenuRunToEnd.IsEnabled = flag;
			MenuRunToStep.IsEnabled = flag;
			MenuRunToStep.Header = (flag ? $"Run to Step No({value})" : "Run to Step No");
			MenuToggleDisable.Header = "Toggle Disable" + text;
			MenuDelete.Header = "Delete" + text;
		}
	}

	private async void MenuRunThisStep_Click(object sender, RoutedEventArgs e)
	{
		await RunSelectedStepRangeAsync(RunStepRangeMode.ThisStep);
	}

	private async void MenuRunToEnd_Click(object sender, RoutedEventArgs e)
	{
		await RunSelectedStepRangeAsync(RunStepRangeMode.ToEnd);
	}

	private async void MenuRunToStep_Click(object sender, RoutedEventArgs e)
	{
		await RunSelectedStepRangeAsync(RunStepRangeMode.ToStep);
	}

	private async Task RunSelectedStepRangeAsync(RunStepRangeMode mode)
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		StepNodeViewModel stepNodeViewModel = workflowEditorViewModel.SelectedNode ?? workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel n) => n.IsSelected);
		if (stepNodeViewModel != null)
		{
			int num = workflowEditorViewModel.Nodes.IndexOf(stepNodeViewModel);
			if (num >= 0 && Window.GetWindow(this)?.DataContext is MainViewModel mainViewModel)
			{
				var (startIndex, endIndex, runName) = mode switch
				{
					RunStepRangeMode.ThisStep => (num, num, $"Run This Step No({num + 1})"), 
					RunStepRangeMode.ToEnd => (num, workflowEditorViewModel.Nodes.Count - 1, $"Run from Step No({num + 1}) to End"), 
					_ => (0, num, $"Run to Step No({num + 1})"), 
				};
				await mainViewModel.RunWorkflowRangeAsync(startIndex, endIndex, runName);
			}
		}
	}

	private void DragHandle_MouseDown(object sender, MouseButtonEventArgs e)
	{
		if (!((sender as FrameworkElement)?.DataContext is StepNodeViewModel stepNodeViewModel) || !(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		if (!stepNodeViewModel.IsSelected)
		{
			foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
			{
				node.IsSelected = false;
			}
			stepNodeViewModel.IsSelected = true;
			workflowEditorViewModel.SelectedNode = stepNodeViewModel;
		}
		_potentialDragNode = stepNodeViewModel;
		_dragStartScreen = e.GetPosition(null);
		_stepWasClicked = true;
		e.Handled = true;
		Focus();
	}

	private void ListPanel_MouseDown(object sender, MouseButtonEventArgs e)
	{
		if (IsInsideScrollBar(e.OriginalSource as DependencyObject))
		{
			return;
		}
		if (IsInsideStepCard(e.OriginalSource as DependencyObject))
		{
			_stepWasClicked = false;
		}
		else if (_stepWasClicked)
		{
			_stepWasClicked = false;
		}
		else
		{
			if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
			{
				return;
			}
			if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
			{
				foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
				{
					node.IsSelected = false;
				}
				workflowEditorViewModel.SelectedNode = null;
			}
			_isRubberBand = true;
			_rubberBandOrigin = e.GetPosition(ListViewPanel);
			Canvas.SetLeft(SelectionRect, _rubberBandOrigin.X);
			Canvas.SetTop(SelectionRect, _rubberBandOrigin.Y);
			SelectionRect.Width = 0.0;
			SelectionRect.Height = 0.0;
			Mouse.Capture(ListViewPanel);
			Focus();
		}
	}

	private static bool IsInsideScrollBar(DependencyObject? element)
	{
		while (element != null)
		{
			if (element is System.Windows.Controls.Primitives.ScrollBar)
			{
				return true;
			}
			element = VisualTreeHelper.GetParent(element);
		}
		return false;
	}

	private static bool IsInsideStepCard(DependencyObject? element)
	{
		while (element != null)
		{
			if (element is Border border && border.Tag is StepNodeViewModel)
			{
				return true;
			}
			element = VisualTreeHelper.GetParent(element);
		}
		return false;
	}

	private void StartInlineRename(StepNodeViewModel node)
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		SetCurrentNode(workflowEditorViewModel, node);
		foreach (StepNodeViewModel node2 in workflowEditorViewModel.Nodes)
		{
			node2.IsRenaming = node2 == node;
		}
		base.Dispatcher.InvokeAsync(delegate
		{
			DependencyObject dependencyObject = StepList.ItemContainerGenerator.ContainerFromItem(node);
			if (dependencyObject != null)
			{
				System.Windows.Controls.TextBox? textBox = FindVisualChildByName<System.Windows.Controls.TextBox>(dependencyObject, "StepNameEditor");
				textBox?.Focus();
				textBox?.SelectAll();
			}
		}, DispatcherPriority.Input);
	}

	private void FocusFirstParameter(StepNodeViewModel node)
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		foreach (StepNodeViewModel node2 in workflowEditorViewModel.Nodes)
		{
			node2.IsSelected = node2 == node;
		}
		SetCurrentNode(workflowEditorViewModel, node);
		workflowEditorViewModel.SelectedNode = node;
		UpdatePropertiesPanel(node);
		base.Dispatcher.InvokeAsync(delegate
		{
			System.Windows.Controls.Control? control = FindInputs(ParamsPanel).ToList().Skip(1).FirstOrDefault();
			control?.Focus();
			if (control is System.Windows.Controls.TextBox textBox)
			{
				textBox.SelectAll();
			}
		}, DispatcherPriority.Input);
	}

	private static IEnumerable<System.Windows.Controls.Control> FindInputs(DependencyObject parent)
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, index);
			if ((child is System.Windows.Controls.TextBox || child is System.Windows.Controls.ComboBox || child is ToggleButton) ? true : false)
			{
				yield return (System.Windows.Controls.Control)child;
				continue;
			}
			foreach (System.Windows.Controls.Control item in FindInputs(child))
			{
				yield return item;
			}
		}
	}

	private static T? FindVisualChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);
			if (child is T val && val.Name == name)
			{
				return val;
			}
			T val2 = FindVisualChildByName<T>(child, name);
			if (val2 != null)
			{
				return val2;
			}
		}
		return null;
	}

	private void StepNameEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (sender is System.Windows.Controls.TextBox { DataContext: StepNodeViewModel dataContext } textBox)
		{
			if (e.Key == Key.Return)
			{
				CommitInlineRename(dataContext, textBox.Text);
				e.Handled = true;
			}
			else if (e.Key == Key.Escape)
			{
				CancelInlineRename(dataContext);
				e.Handled = true;
			}
		}
	}

	private void StepNameEditor_LostFocus(object sender, RoutedEventArgs e)
	{
		if (!_finishingInlineRename && sender is System.Windows.Controls.TextBox { DataContext: StepNodeViewModel { IsRenaming: not false } dataContext } textBox)
		{
			CommitInlineRename(dataContext, textBox.Text);
		}
	}

	private void CommitInlineRename(StepNodeViewModel node, string name)
	{
		if (!_finishingInlineRename)
		{
			_finishingInlineRename = true;
			string text = name.Trim();
			if (!string.IsNullOrEmpty(text))
			{
				node.Name = text;
			}
			node.IsRenaming = false;
			if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
			{
				workflowEditorViewModel.IsDirty = true;
				workflowEditorViewModel.SyncToWorkflow();
			}
			UpdatePropertiesPanel(node);
			Focus();
			_finishingInlineRename = false;
		}
	}

	private void CancelInlineRename(StepNodeViewModel node)
	{
		_finishingInlineRename = true;
		node.IsRenaming = false;
		node.IsSelected = false;
		if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
		{
			SetCurrentNode(workflowEditorViewModel, node);
			workflowEditorViewModel.SelectedNode = workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel item) => item.IsSelected);
			UpdatePropertiesPanel(workflowEditorViewModel.SelectedNode);
		}
		Focus();
		_finishingInlineRename = false;
	}

	private void ListPanel_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			if (_isDragging)
			{
				CancelDrag();
			}
			if (_isRubberBand)
			{
				ResetRubberBand();
			}
			_potentialDragNode = null;
		}
		else if (_isRubberBand)
		{
			System.Windows.Point position = e.GetPosition(ListViewPanel);
			double num = Math.Min(_rubberBandOrigin.X, position.X);
			double num2 = Math.Min(_rubberBandOrigin.Y, position.Y);
			double num3 = Math.Abs(position.X - _rubberBandOrigin.X);
			double num4 = Math.Abs(position.Y - _rubberBandOrigin.Y);
			if (!(num3 > 6.0) && !(num4 > 6.0))
			{
				return;
			}
			if (SelectionCanvas.Visibility != Visibility.Visible)
			{
				SelectionCanvas.Visibility = Visibility.Visible;
			}
			Canvas.SetLeft(SelectionRect, num);
			Canvas.SetTop(SelectionRect, num2);
			SelectionRect.Width = num3;
			SelectionRect.Height = num4;
			bool flag = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
			Rect rect = new Rect(num, num2, num3, num4);
			int count = StepList.Items.Count;
			StepNodeViewModel stepNodeViewModel = null;
			for (int i = 0; i < count; i++)
			{
				if (!(StepList.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement frameworkElement))
				{
					continue;
				}
				System.Windows.Point location = frameworkElement.TranslatePoint(new System.Windows.Point(0.0, 0.0), ListViewPanel);
				Rect rect2 = new Rect(location, new System.Windows.Size(frameworkElement.ActualWidth, frameworkElement.ActualHeight));
				StepNodeViewModel stepNodeViewModel2 = (StepNodeViewModel)StepList.Items[i];
				bool flag2 = rect.IntersectsWith(rect2);
				if (flag)
				{
					if (flag2)
					{
						stepNodeViewModel2.IsSelected = true;
						stepNodeViewModel = stepNodeViewModel2;
					}
				}
				else
				{
					stepNodeViewModel2.IsSelected = flag2;
					if (flag2)
					{
						stepNodeViewModel = stepNodeViewModel2;
					}
				}
			}
			if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
			{
				workflowEditorViewModel.SelectedNode = stepNodeViewModel ?? workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel n) => n.IsSelected);
			}
		}
		else
		{
			if (_potentialDragNode == null)
			{
				return;
			}
			if (!_isDragging)
			{
				System.Windows.Point position2 = e.GetPosition(null);
				if (Math.Abs(position2.X - _dragStartScreen.X) < 5.0 && Math.Abs(position2.Y - _dragStartScreen.Y) < 5.0)
				{
					return;
				}
				BeginDrag(_potentialDragNode, e.GetPosition(DragGhostCanvas));
			}
			if (!_isDragging || _ghost == null)
			{
				return;
			}
			System.Windows.Point position3 = e.GetPosition(DragGhostCanvas);
			MoveGhostTo(Math.Clamp(position3.X - _ghost.Width / 2.0, 0.0, Math.Max(0.0, DragGhostCanvas.ActualWidth - _ghost.Width)), Math.Clamp(position3.Y - _ghost.Height / 2.0, 0.0, Math.Max(0.0, DragGhostCanvas.ActualHeight - _ghost.Height)));
			System.Windows.Point position4 = e.GetPosition(StepListScrollViewer);
			if (position4.X < 80.0)
			{
				StepListScrollViewer.ScrollToHorizontalOffset(StepListScrollViewer.HorizontalOffset - 25.0);
			}
			else if (position4.X > StepListScrollViewer.ActualWidth - 80.0)
			{
				StepListScrollViewer.ScrollToHorizontalOffset(StepListScrollViewer.HorizontalOffset + 25.0);
			}
			int dropIndexFromPoint = GetDropIndexFromPoint(e.GetPosition(ListViewPanel));
			if (dropIndexFromPoint >= 0)
			{
				if (_dropTargetIndex != dropIndexFromPoint)
				{
					_dropTargetIndex = dropIndexFromPoint;
					UpdateDropTarget(dropIndexFromPoint);
				}
			}
			else
			{
				_dropTargetIndex = -1;
				DropIndicatorCanvas.Visibility = Visibility.Collapsed;
			}
		}
	}

	private void ListPanel_MouseUp(object sender, MouseButtonEventArgs e)
	{
		if (_isRubberBand)
		{
			ResetRubberBand();
		}
		else if (_isDragging)
		{
			CommitDrag();
		}
		else
		{
			_potentialDragNode = null;
		}
	}

	private void ListPanel_LostCapture(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (_isRubberBand)
		{
			ResetRubberBand();
		}
		else
		{
			CancelDrag();
		}
	}

	private void BeginDrag(StepNodeViewModel node, System.Windows.Point mouseInCanvas)
	{
		_isDragging = true;
		_ghost = BuildGhost(node);
		_ghostTransform = new TranslateTransform();
		_ghost.RenderTransform = _ghostTransform;
		MoveGhostTo(Math.Max(0.0, mouseInCanvas.X - _ghost.Width / 2.0), Math.Max(0.0, mouseInCanvas.Y - _ghost.Height / 2.0));
		DragGhostCanvas.Children.Clear();
		DragGhostCanvas.Children.Add(_ghost);
		DragGhostCanvas.Visibility = Visibility.Visible;
		DropIndicatorCanvas.Visibility = Visibility.Collapsed;
		ListViewPanel.Cursor = System.Windows.Input.Cursors.SizeAll;
		Mouse.Capture(ListViewPanel);
	}

	private void CommitDrag()
	{
		StepNodeViewModel potentialDragNode = _potentialDragNode;
		int num = _dropTargetIndex;
		ResetDragState();
		if (potentialDragNode == null || !(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		int num2 = workflowEditorViewModel.Nodes.IndexOf(potentialDragNode);
		if (num2 >= 0)
		{
			if (num < 0)
			{
				num = workflowEditorViewModel.Nodes.Count;
			}
			num = Math.Clamp(num, 0, workflowEditorViewModel.Nodes.Count - 1);
			if (num2 != num)
			{
				workflowEditorViewModel.Nodes.Move(num2, num);
				workflowEditorViewModel.IsDirty = true;
				workflowEditorViewModel.SyncToWorkflow();
			}
		}
	}

	private void CancelDrag()
	{
		ResetDragState();
	}

	private void ResetRubberBand()
	{
		_isRubberBand = false;
		SelectionCanvas.Visibility = Visibility.Collapsed;
		SelectionRect.Width = 0.0;
		SelectionRect.Height = 0.0;
		if (Mouse.Captured == ListViewPanel)
		{
			Mouse.Capture(null);
		}
	}

	private void ResetDragState()
	{
		_isDragging = false;
		_potentialDragNode = null;
		_dropTargetIndex = -1;
		_ghost = null;
		_ghostTransform = null;
		DragGhostCanvas.Visibility = Visibility.Collapsed;
		DragGhostCanvas.Children.Clear();
		DropIndicatorCanvas.Visibility = Visibility.Collapsed;
		ListViewPanel.Cursor = null;
		if (Mouse.Captured == ListViewPanel)
		{
			Mouse.Capture(null);
		}
	}

	private void MoveGhostTo(double left, double top)
	{
		if (_ghostTransform != null)
		{
			_ghostTransform.X = left;
			_ghostTransform.Y = top;
		}
	}

	private Border BuildGhost(StepNodeViewModel node)
	{
		FrameworkElement frameworkElement = StepList.ItemContainerGenerator.ContainerFromItem(node) as FrameworkElement;
		double width = ((frameworkElement != null && frameworkElement.ActualWidth > 0.0) ? frameworkElement.ActualWidth : StepCardWidth);
		double height = ((frameworkElement != null && frameworkElement.ActualHeight > 0.0) ? frameworkElement.ActualHeight : 64.0);
		System.Windows.Media.Brush background = ((frameworkElement == null) ? ((System.Windows.Media.Brush)Brush("#25355B")) : ((System.Windows.Media.Brush)new VisualBrush(frameworkElement)
		{
			Stretch = Stretch.Fill
		}));
		return new Border
		{
			Width = width,
			Height = height,
			Background = background,
			BorderBrush = Brush("#2196F3"),
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(8.0),
			Opacity = 0.92,
			IsHitTestVisible = false,
			CacheMode = new BitmapCache()
		};
	}

	private int GetDropIndexFromPoint(System.Windows.Point point)
	{
		for (int i = 0; i < StepList.Items.Count; i++)
		{
			if (StepList.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement frameworkElement)
			{
				System.Windows.Point location = frameworkElement.TranslatePoint(default(System.Windows.Point), ListViewPanel);
				if (new Rect(location, new System.Windows.Size(frameworkElement.ActualWidth, frameworkElement.ActualHeight)).Contains(point))
				{
					return i;
				}
			}
		}
		return -1;
	}

	private void UpdateDropTarget(int targetIndex)
	{
		if (StepList.ItemContainerGenerator.ContainerFromIndex(targetIndex) is FrameworkElement frameworkElement)
		{
			System.Windows.Point point = frameworkElement.TranslatePoint(default(System.Windows.Point), DropIndicatorCanvas);
			Canvas.SetLeft(DropTargetOutline, point.X);
			Canvas.SetTop(DropTargetOutline, point.Y);
			DropTargetOutline.Width = frameworkElement.ActualWidth;
			DropTargetOutline.Height = frameworkElement.ActualHeight;
			DropIndicatorCanvas.Visibility = Visibility.Visible;
		}
	}

	private void OnEditorKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		bool flag = e.Key == Key.Escape;
		IInputElement focusedElement;
		if (flag)
		{
			focusedElement = Keyboard.FocusedElement;
			bool flag2 = ((focusedElement is System.Windows.Controls.Primitives.TextBoxBase || focusedElement is System.Windows.Controls.ComboBox || focusedElement is PasswordBox) ? true : false);
			flag = flag2;
		}
		if (flag && !(e.OriginalSource is System.Windows.Controls.TextBox { Name: "StepNameEditor" }))
		{
			ExitSettingsToCurrentStep(workflowEditorViewModel);
			e.Handled = true;
			return;
		}
		focusedElement = Keyboard.FocusedElement;
		if ((focusedElement is System.Windows.Controls.Primitives.TextBoxBase || focusedElement is System.Windows.Controls.ComboBox || focusedElement is PasswordBox) ? true : false)
		{
			return;
		}
		if (e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.Z)
		{
			if (e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Shift))
			{
				workflowEditorViewModel.RedoCommand.Execute(null);
			}
			else
			{
				workflowEditorViewModel.UndoCommand.Execute(null);
			}
			e.Handled = true;
			return;
		}
		if (e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.Y)
		{
			workflowEditorViewModel.RedoCommand.Execute(null);
			e.Handled = true;
			return;
		}
		bool flag3 = workflowEditorViewModel.Nodes.Any((StepNodeViewModel n) => n.IsSelected);
		switch (e.Key)
		{
		case Key.Escape:
			if (flag3)
			{
				ExitSettingsToCurrentStep(workflowEditorViewModel);
				e.Handled = true;
			}
			break;
		case Key.Return:
		{
			StepNodeViewModel stepNodeViewModel = workflowEditorViewModel.SelectedNode ?? workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel node) => node.IsCurrent);
			if (stepNodeViewModel != null)
			{
				FocusFirstParameter(stepNodeViewModel);
				e.Handled = true;
			}
			break;
		}
		case Key.F2:
		{
			StepNodeViewModel stepNodeViewModel2 = workflowEditorViewModel.SelectedNode ?? workflowEditorViewModel.Nodes.FirstOrDefault((StepNodeViewModel node) => node.IsCurrent);
			if (stepNodeViewModel2 != null)
			{
				StartInlineRename(stepNodeViewModel2);
				e.Handled = true;
			}
			break;
		}
		case Key.Delete:
			if (flag3)
			{
				workflowEditorViewModel.DeleteSelectedNodesCommand.Execute(null);
				e.Handled = true;
			}
			break;
		case Key.Space:
			if (flag3)
			{
				workflowEditorViewModel.ToggleDisableSelectedCommand.Execute(null);
				e.Handled = true;
			}
			break;
		case Key.Up:
			SelectAdjacentStep(-1);
			e.Handled = true;
			break;
		case Key.Down:
			SelectAdjacentStep(1);
			e.Handled = true;
			break;
		case Key.A:
			if (e.KeyboardDevice.Modifiers != ModifierKeys.Control)
			{
				break;
			}
			foreach (StepNodeViewModel node in workflowEditorViewModel.Nodes)
			{
				node.IsSelected = true;
			}
			workflowEditorViewModel.SelectedNode = workflowEditorViewModel.Nodes.LastOrDefault();
			e.Handled = true;
			break;
		case Key.C:
			if (e.KeyboardDevice.Modifiers == ModifierKeys.Control)
			{
				if (_toolboxSelectionActive && _selectedToolboxSteps.Count > 0)
				{
					_toolboxClipboard = _selectedToolboxSteps.ToList();
				}
				else if (workflowEditorViewModel.SelectedNode != null)
				{
					_toolboxClipboard.Clear();
					workflowEditorViewModel.CopySelectedNodeCommand.Execute(null);
				}
				e.Handled = true;
			}
			break;
		case Key.V:
			if (e.KeyboardDevice.Modifiers == ModifierKeys.Control)
			{
				if (_toolboxClipboard.Count > 0)
				{
					AddToolboxSteps(workflowEditorViewModel, _toolboxClipboard);
				}
				else
				{
					workflowEditorViewModel.PasteNodeCommand.Execute(null);
				}
				e.Handled = true;
			}
			break;
		}
	}

	private void UpdatePropertiesPanel(StepNodeViewModel? node)
	{
		if (ParamsPanel == null)
		{
			return;
		}
		ParamsPanel.Children.Clear();
		if (node == null)
		{
			return;
		}
		try
		{
			UpdatePropertiesPanelCore(node);
		}
		catch (Exception ex)
		{
			ParamsPanel.Children.Add(new TextBlock
			{
				Text = $"[Lỗi hiển thị tham số]\n{ex.GetType().Name}: {ex.Message}\n\n{ex.StackTrace}",
				Foreground = Brush("#EF5350"),
				FontSize = 10.0,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(4.0)
			});
		}
	}

	[DllImport("user32.dll")]
	private static extern nint MonitorFromPoint(System.Drawing.Point pt, uint flags);

	[DllImport("shcore.dll")]
	private static extern int GetDpiForMonitor(nint hmonitor, uint dpiType, out uint dpiX, out uint dpiY);

	private static string CaptureAndZoomOutRegionToBase64(double cx, double cy, double screenW = 360.0, double screenH = 180.0, int targetW = 240, int targetH = 120)
	{
		try
		{
			double num = 1.0;
			try
			{
				nint num2 = MonitorFromPoint(new System.Drawing.Point((int)cx, (int)cy), 2u);
				if (num2 != IntPtr.Zero && GetDpiForMonitor(num2, 0u, out var dpiX, out var _) == 0)
				{
					num = (double)dpiX / 96.0;
				}
			}
			catch
			{
			}
			double num3 = cx / num;
			double num4 = cy / num;
			int sourceX = (int)num3 - (int)screenW / 2;
			int sourceY = (int)num4 - (int)screenH / 2;
			int num5 = (int)screenW;
			int num6 = (int)screenH;
			if (num5 <= 0 || num6 <= 0)
			{
				return string.Empty;
			}
			int num7 = (int)((double)num5 * num);
			int num8 = (int)((double)num6 * num);
			using Bitmap bitmap = new Bitmap(num7, num8, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(sourceX, sourceY, 0, 0, new System.Drawing.Size(num5, num6), CopyPixelOperation.SourceCopy);
				using System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.Red, 2f * (float)num);
				int num9 = num7 / 2;
				int num10 = num8 / 2;
				int num11 = (int)(12.0 * num);
				graphics.DrawLine(pen, num9 - num11, num10, num9 + num11, num10);
				graphics.DrawLine(pen, num9, num10 - num11, num9, num10 + num11);
			}
			using MemoryStream memoryStream = new MemoryStream();
			ImageCodecInfo imageCodecInfo = ImageCodecInfo.GetImageEncoders().FirstOrDefault((ImageCodecInfo c) => c.FormatID == ImageFormat.Jpeg.Guid);
			if (imageCodecInfo != null)
			{
				using EncoderParameters encoderParameters = new EncoderParameters(1);
				encoderParameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
				bitmap.Save(memoryStream, imageCodecInfo, encoderParameters);
			}
			else
			{
				bitmap.Save(memoryStream, ImageFormat.Png);
			}
			return Convert.ToBase64String(memoryStream.ToArray());
		}
		catch
		{
			return string.Empty;
		}
	}

	private void InsertScreenshotPreview(StepNodeViewModel node)
	{
		StepType stepType = node.StepType;
		bool flag = (uint)(stepType - 21) <= 1u;
		if (flag || !node.Parameters.TryGetValue("screenshotData", out object value))
		{
			return;
		}
		string text = value?.ToString();
		if (text == null || string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			byte[] buffer = Convert.FromBase64String(text);
			BitmapImage bi = new BitmapImage();
			using (MemoryStream streamSource = new MemoryStream(buffer))
			{
				bi.BeginInit();
				bi.CacheOption = BitmapCacheOption.OnLoad;
				bi.StreamSource = streamSource;
				bi.EndInit();
			}
			bi.Freeze();
			System.Windows.Controls.Image image = new System.Windows.Controls.Image
			{
				Source = bi,
				Stretch = Stretch.Uniform,
				MaxWidth = 240.0,
				MaxHeight = 120.0,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			image.UseLayoutRounding = true;
			image.SnapsToDevicePixels = true;
			Border border = new Border
			{
				Background = Brush("#101525"),
				BorderBrush = Brush("#1E4976"),
				BorderThickness = new Thickness(1.5),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(4.0),
				Margin = new Thickness(0.0, 4.0, 0.0, 8.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Child = image,
				ToolTip = Loc.T("Ảnh chụp mục tiêu khi dạy (Teach Target)", "Taught target element screenshot", "티칭 대상 화면 캡처")
			};
			border.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs args)
			{
				if (args.ClickCount == 2)
				{
					Window previewWin = new Window
					{
						Title = Loc.T("Ảnh chụp mục tiêu phóng lớn (Double Click to Close)", "Target Image Preview (Double Click to Close)", "대상 이미지 미리보기"),
						Width = Math.Min(800, bi.PixelWidth + 40),
						Height = Math.Min(600, bi.PixelHeight + 60),
						WindowStartupLocation = WindowStartupLocation.CenterScreen,
						Background = Brush("#25355B"),
						Content = new ScrollViewer
						{
							VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
							HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
							Content = new System.Windows.Controls.Image
							{
								Source = bi,
								Stretch = Stretch.None,
								Margin = new Thickness(10.0)
							}
						}
					};
					previewWin.PreviewMouseLeftButtonDown += delegate(object senderWin, MouseButtonEventArgs mouseArgs)
					{
						if (mouseArgs.ClickCount == 2)
						{
							previewWin.Close();
						}
					};
					previewWin.ShowDialog();
				}
			};
			int num = Math.Min(3, ParamsPanel.Children.Count);
			for (int num2 = 0; num2 < ParamsPanel.Children.Count; num2++)
			{
				if (ParamsPanel.Children[num2] is System.Windows.Controls.Button { Content: TextBlock content } && (content.Text.Contains("use") || content.Text.Contains("dẫn") || content.Text.Contains("How to")))
				{
					num = num2 + 1;
					break;
				}
			}
			if (num > ParamsPanel.Children.Count)
			{
				num = ParamsPanel.Children.Count;
			}
			ParamsPanel.Children.Insert(num, new TextBlock
			{
				Text = Loc.T("Ảnh chụp mục tiêu (Click đúp để phóng to):", "Target Screenshot (Double Click to Enlarge):", "티칭 대상 이미지 (더블클릭하여 확대):"),
				Foreground = Brush("#90A4AE"),
				FontSize = 10.0,
				FontWeight = FontWeights.SemiBold,
				Margin = new Thickness(0.0, 6.0, 0.0, 2.0)
			});
			ParamsPanel.Children.Insert(num + 1, border);
		}
		catch
		{
		}
	}

	private void UpdatePropertiesPanelCore(StepNodeViewModel node)
	{
		CloseParamHelp();
		_helpFields.Clear();
		AddLabel("Step name");
		System.Windows.Controls.TextBox textBox = new System.Windows.Controls.TextBox
		{
			Text = node.Name,
			Foreground = Brush("#E0E0E0"),
			Background = Brush("#0D1117"),
			BorderBrush = Brush("#A0AAB5"),
			CaretBrush = Brush("#00E5FF"),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontSize = 12.0,
			BorderThickness = new Thickness(1.0)
		};
		textBox.GotFocus += delegate(object s, RoutedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox textBox2)
			{
				textBox2.BorderBrush = Brush("#00E5FF");
			}
		};
		textBox.LostFocus += delegate(object s, RoutedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox textBox2)
			{
				textBox2.BorderBrush = Brush("#A0AAB5");
			}
		};
		textBox.TextChanged += delegate(object s, TextChangedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox textBox2)
			{
				node.Name = textBox2.Text;
			}
		};
		ParamsPanel.Children.Add(textBox);
		BuildSep();
		Border detectBadge;
		TextBlock detectText;
		System.Windows.Controls.ComboBox parseModeCombo;
		StackPanel jsonPathPanel;
		StackPanel fieldNamePanel;
		StackPanel regexPanel;
		StackPanel pythonPanel;
		switch (node.StepType)
		{
		case StepType.Click:
		case StepType.DoubleClick:
		case StepType.RightClick:
		case StepType.ClickContinues:
			BuildTargetForm(node);
			break;
		case StepType.MouseMove:
			BuildTargetForm(node);
			break;
		case StepType.TypeText:
			BuildTypeTextForm(node);
			break;
		case StepType.KeyPress:
			BuildField(node, "key", "Key Name");
			BuildInfo("Examples: Return, Escape, F5, Tab, Space, Delete, Back, Up, Down, Left, Right");
			break;
		case StepType.HotKey:
			BuildField(node, "modifiers", "Modifier Keys");
			BuildInfo("Examples: Ctrl, Alt, Shift, Win  |  Combine: Ctrl+Shift");
			BuildField(node, "key", "Key");
			break;
		case StepType.ForEach:
			BuildField(node, "collection", "Collection, JSON array or {{variable}}", multiline: true);
			BuildCombo(node, "delimiter", "Text delimiter", new string[3] { "NewLine", "Comma", "Semicolon" });
			BuildField(node, "itemVariable", "Current item variable");
			BuildField(node, "indexVariable", "Current index variable (zero-based)");
			BuildField(node, "countVariable", "Item count variable");
			BuildInfo("Runs actions until End For Each once per item. Break exits this block.");
			break;
		case StepType.EndForEach:
			BuildInfo("Closes the nearest For Each block.");
			break;
		case StepType.RetryBlock:
			BuildField(node, "maxAttempts", "Maximum attempts");
			BuildField(node, "delayMs", "Delay between attempts (ms)");
			BuildField(node, "attemptVariable", "Current attempt variable");
			BuildField(node, "successVariable", "Success result variable");
			BuildField(node, "errorVariable", "Last error variable");
			BuildInfo("Retries actions until End Retry and succeeds only when every nested action succeeds.");
			break;
		case StepType.EndRetry:
			BuildInfo("Closes the nearest Retry Block.");
			break;
		case StepType.Delay:
			BuildField(node, "milliseconds", "Wait time (ms)");
			break;
		case StepType.OpenApp:
			BuildBrowseField(node, "path", Loc.T("Đường dẫn ứng dụng (.exe, .bat, .cmd)", "Application path (.exe, .bat, .cmd)", "애플리케이션 경로 (.exe, .bat, .cmd)"), open: true, "Applications and scripts (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All Files (*.*)|*.*");
			BuildField(node, "arguments", Loc.T("Tham số dòng lệnh (tùy chọn)", "Arguments (optional)", "명령줄 인수 (선택 사항)"));
			BuildEditableVariableCombo(node, "outputPidVariable", Loc.T("Biến lưu PID tiến trình (Process ID Variable)", "Save Process ID to variable (PID Variable)", "프로세스 ID(PID) 저장 변수"), "appPid", new string[2] { "appPid", "processId" });
			AddHint(Loc.T("PID của ứng dụng sau khi mở sẽ được lưu vào biến (mặc định {{appPid}}). Bạn có thể dùng biến này trong action Close App để đóng đúng tiến trình này.", "The application Process ID (PID) will be saved to a variable (default {{appPid}}). You can use this variable in Close App to terminate this specific process.", "애플리케이션 실행 후 Process ID(PID)가 변수(기본값: {{appPid}})에 저장됩니다. Close App 액션에서 이 변수를 사용하여 해당 프로세스를 종료할 수 있습니다."));
			BuildInfo(Loc.T("Mở ứng dụng hoặc script thực thi.\n  • Tự động chống mở trùng lặp nếu ứng dụng đã đang chạy.\n  • Biến lưu PID (mặc định appPid) lưu ID tiến trình để dùng cho các bước tiếp theo.", "Opens an application or script.\n  • Duplicate-launch prevention is automatic if the app is already open.\n  • PID variable (default appPid) stores the process ID for subsequent steps.", "애플리케이션 또는 실행 파일을 엽니다.\n  • 앱이 이미 실행 중인 경우 중복 실행 방지가 적용됩니다.\n  • PID 변수(기본값 appPid)에 프로세스 ID가 저장되어 후속 단계에서 활용할 수 있습니다."));
			break;
		case StepType.CloseApp:
			BuildField(node, "ProcessName", Loc.T("Tên tiến trình / Process Name (vd: chrome, excel, notepad)", "Process Name (e.g., chrome, excel, notepad)", "프로세스 이름 (예: chrome, excel, notepad)"));
			BuildEditableVariableCombo(node, "ProcessId", Loc.T("Process ID / PID (Tùy chọn, vd: {{appPid}} hoặc số PID)", "Process ID / PID (Optional, e.g. {{appPid}} or PID number)", "프로세스 ID / PID (선택 사항, 예: {{appPid}} 또는 PID 번호)"), "", new string[2] { "appPid", "processId" });
			BuildToggleField(node, "ForceKill", Loc.T("Bắt buộc đóng ngay (Force Kill — không chờ thoát êm)", "Force Kill (kill without graceful exit)", "강제 종료 (Force Kill)"));
			BuildToggleField(node, "KillProcessTree", Loc.T("Đóng toàn bộ tiến trình con (Kill Process Tree)", "Kill Process Tree (kill child processes)", "하위 프로세스 트리까지 전체 종료"));
			BuildField(node, "Timeout", Loc.T("Thời gian chờ tối đa (ms)", "Timeout (ms)", "최대 대기 시간 (ms)"));
			AddHint(Loc.T("Có thể đóng theo ProcessName (tên ứng dụng) hoặc theo ProcessId / PID (ví dụ biến {{appPid}} nhận từ Open App).", "You can terminate by ProcessName or by ProcessId / PID (e.g. {{appPid}} variable captured from Open App).", "ProcessName(앱 이름) 또는 ProcessId / PID(Open App에서 저장한 {{appPid}} 변수 등)로 종료할 수 있습니다."));
			BuildInfo(Loc.T("Đóng tiến trình ứng dụng đang chạy.\n  • Nếu điền ProcessId / PID (hoặc {{appPid}}): sẽ đóng chính xác tiến trình có PID đó.\n  • Nếu điền ProcessName: sẽ đóng tất cả các tiến trình có tên tương ứng.", "Closes a running application process.\n  • If ProcessId / PID (or {{appPid}}) is specified: terminates that exact process instance.\n  • If ProcessName is specified: terminates all matching processes by name.", "실행 중인 애플리케이션 프로세스를 종료합니다.\n  • ProcessId / PID (또는 {{appPid}}) 입력 시: 해당 PID의 특정 프로세스를 정확히 종료합니다.\n  • ProcessName 입력 시: 해당 이름을 가진 모든 프로세스를 종료합니다."));
			break;
		case StepType.ShutdownPC:
			EnsureParam(node, "action", "Shutdown");
			BuildCombo(node, "action", Loc.T("Hành động", "Action", "동작"), new string[4] { "Shutdown", "Restart", "Sleep", "SignOut" });
			BuildField(node, "delaySeconds", Loc.T("Thời gian đếm ngược (giây)", "Delay Countdown (seconds)", "지연 시간 (초)"));
			BuildToggleField(node, "force", Loc.T("Bắt buộc đóng các app đang mở (Force)", "Force close running apps", "강제 종료"));
			BuildField(node, "message", Loc.T("Thông báo hiển thị", "Warning Message", "경고 메시지"));
			break;
		case StepType.FocusWindow:
		case StepType.CloseWindow:
		case StepType.MinimizeWindow:
		case StepType.MaximizeWindow:
			BuildField(node, "windowTitle", "Window title (partial match)");
			break;
		case StepType.MouseScroll:
		{
			BuildInfo("Click Teach, move the cursor to the target area, use the mouse wheel or drag a scrollbar, then press Stop. The full position, timing, and motion are captured automatically.");
			System.Windows.Controls.Button button2 = MakeButton("Teach", "#1E4E91", "#2196F3");
			button2.Click += async delegate
			{
				await TeachMouseScrollAsync(node);
			};
			ParamsPanel.Children.Add(button2);
			break;
		}
		case StepType.DragDrop:
		{
			object value3;
			string text4 = ((!node.Parameters.TryGetValue("sourceX", out value3)) ? "0" : (value3?.ToString() ?? "0"));
			object value4;
			string text5 = ((!node.Parameters.TryGetValue("sourceY", out value4)) ? "0" : (value4?.ToString() ?? "0"));
			object value5;
			string text6 = ((!node.Parameters.TryGetValue("destinationX", out value5)) ? "0" : (value5?.ToString() ?? "0"));
			object value6;
			string text7 = ((!node.Parameters.TryGetValue("destinationY", out value6)) ? "0" : (value6?.ToString() ?? "0"));
			bool flag2 = !(text4 == "0") || !(text5 == "0") || !(text6 == "0") || !(text7 == "0");
			ParamsPanel.Children.Add(new TextBlock
			{
				Text = (flag2 ? $"Drag: ({text4}, {text5})  →  ({text6}, {text7})" : "No points taught — click Teach Drag"),
				Foreground = Brush(flag2 ? "#66BB6A" : "#546E7A"),
				FontSize = 10.0,
				FontStyle = FontStyles.Italic,
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
			});
			System.Windows.Controls.Button button = MakeButton("Teach", "#1E4E91", "#AB47BC");
			button.Click += async delegate
			{
				await TeachDragPointsAsync(node);
			};
			ParamsPanel.Children.Add(button);
			AddLabel("Or enter coordinates manually");
			BuildField(node, "sourceX", "Start point X");
			BuildField(node, "sourceY", "Start point Y");
			BuildField(node, "destinationX", "Drop point X");
			BuildField(node, "destinationY", "Drop point Y");
			BuildQuickField(node, "durationMs", "Drag duration", new string[3] { "200", "500", "1000" }, "ms");
			BuildSep();
			BuildField(node, "excelRange", "Excel Range (Optional, e.g. B2:E15)");
			BuildInfo("Hold the left button at the start point, move smoothly to the destination, then release. Supports {{variables}} for coordinates.\nExcel: Bạn có thể nhập Vùng Excel (Ví dụ: B2:E15) để kéo thả chọn vùng Excel chính xác tuyệt đối mà không cần dùng Teach Drag.");
			break;
		}
		case StepType.FindElement:
			BuildCombo(node, "selectorType", "Search method", new string[1] { "UIAutomation" });
			BuildField(node, "automationId", "AutomationId");
			BuildField(node, "elementName", "Element Name (partial match)");
			BuildField(node, "controlType", "ControlType (Button, Edit, ...)");
			BuildField(node, "className", "ClassName");
			BuildSep();
			BuildField(node, "outputVariable", "Save result to variable (default: foundElement)");
			BuildField(node, "foundVariable", "Result bool variable (default: elementFound)");
			BuildInfo("After this step:\n  {{elementFound}} = true/false\n  {{foundElement.x}}, {{foundElement.y}} = found coordinates");
			break;
		case StepType.GetUiValue:
			BuildUiControlTargetForm(node);
			BuildField(node, "outputVariable", "Variable to store the read value");
			BuildInfo("Reads ValuePattern, TextPattern, Toggle state or the control Name into a variable.");
			break;
		case StepType.SetUiValue:
			BuildUiControlTargetForm(node);
			BuildField(node, "value", "Value to set (supports {{variables}})");
			BuildInfo("For TextBox/Edit controls that support UI Automation ValuePattern.");
			break;
		case StepType.SelectUiOption:
			BuildUiControlTargetForm(node);
			BuildField(node, "option", "Option name to select");
			BuildInfo("Opens the ComboBox and selects the ListItem whose Name matches exactly.");
			break;
		case StepType.SetUiChecked:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "state", "State", new string[3] { "Checked", "Unchecked", "Toggle" });
			BuildInfo("For CheckBox, RadioButton or controls that support TogglePattern.");
			break;
		case StepType.WaitForUiElementDisappear:
			BuildUiControlTargetForm(node);
			BuildQuickField(node, "pollingInterval", "Polling interval", new string[4] { "100", "300", "500", "1000" }, "ms");
			BuildInfo("Waits until the element no longer appears. Timeout is set in the action's General settings.");
			break;
		case StepType.InvokeUiElement:
			BuildUiControlTargetForm(node);
			BuildInfo("Uses Invoke, SelectionItem, Toggle or ExpandCollapse pattern. No physical mouse input is sent.");
			break;
		case StepType.FocusUiElement:
			BuildUiControlTargetForm(node);
			BuildInfo("Moves keyboard focus directly to the UI Automation element.");
			break;
		case StepType.ExpandCollapseUiElement:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "state", "State", new string[3] { "Toggle", "Expanded", "Collapsed" });
			BuildInfo("Uses ExpandCollapsePattern for combo boxes, tree items and menus.");
			break;
		case StepType.ScrollUiElement:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "horizontalAmount", "Horizontal", new string[5] { "NoAmount", "SmallIncrement", "LargeIncrement", "SmallDecrement", "LargeDecrement" });
			BuildCombo(node, "verticalAmount", "Vertical", new string[5] { "LargeIncrement", "SmallIncrement", "NoAmount", "SmallDecrement", "LargeDecrement" });
			BuildInfo("Uses ScrollPattern and does not depend on the mouse pointer.");
			break;
		case StepType.SetUiWindowState:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "windowState", "Window state", new string[3] { "Normal", "Maximized", "Minimized" });
			BuildInfo("Uses WindowPattern on the target window or its nearest window ancestor.");
			break;
		case StepType.WaitForUiElement:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "requiredState", "Required state", new string[3] { "Exists", "Enabled", "Visible" });
			BuildInfo("Waits for the target through FlaUI. Set the maximum wait in General timeout settings.");
			break;
		case StepType.ScrollUiElementIntoView:
			BuildUiControlTargetForm(node);
			BuildInfo("Uses ScrollItemPattern to reveal an item inside a list, grid or tree.");
			break;
		case StepType.SetUiRangeValue:
			BuildUiControlTargetForm(node);
			BuildField(node, "value", "Range value");
			BuildInfo("Uses RangeValuePattern and clamps the value to the supported range.");
			break;
		case StepType.SelectUiItem:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "operation", "Selection operation", new string[3] { "Select", "Add", "Remove" });
			BuildInfo("Add and Remove require a control that supports multiple selection.");
			break;
		case StepType.CloseUiWindow:
			BuildUiControlTargetForm(node);
			BuildInfo("Closes the target or its nearest window ancestor through WindowPattern.");
			break;
		case StepType.TransformUiElement:
			BuildUiControlTargetForm(node);
			BuildCombo(node, "operation", "Transform operation", new string[2] { "Move", "Resize" });
			BuildField(node, "x", "Screen X (Move)");
			BuildField(node, "y", "Screen Y (Move)");
			BuildField(node, "width", "Width (Resize)");
			BuildField(node, "height", "Height (Resize)");
			BuildInfo("Uses TransformPattern and reports when move or resize is unsupported.");
			break;
		case StepType.GetUiProperties:
			BuildUiControlTargetForm(node);
			BuildField(node, "outputVariable", "JSON output variable");
			BuildInfo("Reads identity, state, framework, process and bounding rectangle properties through FlaUI.");
			break;
		case StepType.Screenshot:
		{
			BuildBrowseFolderField(node, "savePath", "Save folder");
			BuildInfo("Leave empty → automatically saved to the output/ folder");
			System.Windows.Controls.ComboBox ssCaptureMode = BuildCombo(node, "captureMode", "Capture area", new string[2] { "FullScreen", "Region" });
			int count6 = ParamsPanel.Children.Count;
			BuildScanRegionForm(node, "screenshot");
			StackPanel ssRegionPanel = new StackPanel
			{
				Visibility = ((!(ssCaptureMode.SelectedItem?.ToString() == "Region")) ? Visibility.Collapsed : Visibility.Visible),
				Margin = new Thickness(12.0, 4.0, 0.0, 0.0)
			};
			while (ParamsPanel.Children.Count > count6)
			{
				UIElement element2 = ParamsPanel.Children[count6];
				ParamsPanel.Children.RemoveAt(count6);
				ssRegionPanel.Children.Add(element2);
			}
			ParamsPanel.Children.Add(ssRegionPanel);
			ssCaptureMode.SelectionChanged += delegate
			{
				ssRegionPanel.Visibility = ((!(ssCaptureMode.SelectedItem?.ToString() == "Region")) ? Visibility.Collapsed : Visibility.Visible);
			};
			break;
		}
		case StepType.RecordScreen:
		{
			BuildBrowseFolderField(node, "saveFolder", "Video save folder");
			System.Windows.Controls.ComboBox captureMode = BuildCombo(node, "captureMode", "Capture area", new string[2] { "FullScreen", "Region" });
			int count5 = ParamsPanel.Children.Count;
			BuildScanRegionForm(node, "video");
			StackPanel regionPanel = new StackPanel
			{
				Visibility = ((!(captureMode.SelectedItem?.ToString() == "Region")) ? Visibility.Collapsed : Visibility.Visible),
				Margin = new Thickness(12.0, 4.0, 0.0, 0.0)
			};
			while (ParamsPanel.Children.Count > count5)
			{
				UIElement element = ParamsPanel.Children[count5];
				ParamsPanel.Children.RemoveAt(count5);
				regionPanel.Children.Add(element);
			}
			ParamsPanel.Children.Add(regionPanel);
			captureMode.SelectionChanged += delegate
			{
				regionPanel.Visibility = ((!(captureMode.SelectedItem?.ToString() == "Region")) ? Visibility.Collapsed : Visibility.Visible);
			};
			BuildCombo(node, "stopMode", "Stop condition", new string[2] { "Duration", "StepCount" });
			BuildField(node, "durationSeconds", "Recording length (seconds) — used with Duration");
			BuildField(node, "stepCount", "Number of following steps — used with StepCount");
			BuildField(node, "framesPerSecond", "Frames per second (5–30, default 12)");
			BuildInfo("FullScreen: records the whole primary screen. Region: drag to select the area to record.\nDuration: stops after the set number of seconds.\nStepCount: the recording action itself is not counted; the video stops after the next N steps complete.\nThe file name is generated from the timestamp. If the job ends early, the video is closed and saved immediately.\nResult path: {{recordingPath}}.");
			break;
		}
		case StepType.If:
			BuildField(node, "condition", "Condition");
			BuildInfo(Loc.T("Các bước nằm GIỮA If và End If chỉ chạy khi điều kiện là true.\nToán tử hỗ trợ: ==  !=  >  <  >=  <=  && (AND)  || (OR)\n\nVí dụ biểu thức so sánh thông dụng:\n  • Kiểm tra ảnh (WaitImage/WaitUntil): {{imageFound}} == 'true'\n  • So sánh số giờ (Date Time):         {{dtHour}} >= 8 && {{dtHour}} < 17\n  • So sánh chuỗi giờ (Date Time):      {{dtTime}} >= '08:00:00'\n  • Kiểm tra ngày cuối tuần:            {{dtIsWeekend}} == 'true'\n  • Biến số học:                        {{count}} > 0\n  • Biến chuỗi văn bản:                 {{status}} == 'active'", "Steps BETWEEN If and End If only run when the condition is true.\nOperators: ==  !=  >  <  >=  <=  && (AND)  || (OR)\n\nCommon condition examples:\n  • Image check (WaitImage):   {{imageFound}} == 'true'\n  • Work hours (Date Time):    {{dtHour}} >= 8 && {{dtHour}} < 17\n  • Time string comparison:    {{dtTime}} >= '08:00:00'\n  • Weekend check:             {{dtIsWeekend}} == 'true'\n  • Numeric comparison:        {{count}} > 0\n  • String comparison:         {{status}} == 'active'", "조건식 단계입니다."));
			break;
		case StepType.Else:
			BuildInfo("Place between If and End If.\nSteps after Else (until End If) run when the If condition is FALSE.");
			break;
		case StepType.EndIf:
			BuildInfo("Closes the nearest If block. Steps after End If run normally.");
			break;
		case StepType.Switch:
			BuildField(node, "expression", Loc.T("Biểu thức / Biến kiểm tra", "Expression / Variable", "검사할 표현식 / 변수"));
			BuildInfo(Loc.T("Đánh giá biến hoặc biểu thức để rẽ nhánh theo các Case tương ứng.\n\nVí dụ biến thông dụng để đưa vào Switch:\n  • {{imageFound}}    → Nhánh Case true / false (từ WaitImage / WaitUntil)\n  • {{dtHour}}        → Nhánh Case 8, 12, 17 (theo ca làm việc trong ngày)\n  • {{dtIsWeekend}}   → Nhánh Case true (cuối tuần) hoặc false (ngày thường)\n  • {{dtDayOfWeek}}   → Nhánh Case 'Thứ Hai', 'Thứ Sáu'\n  • {{screenState}}   → Nhánh Case 'LOGIN', 'DASHBOARD', 'ERROR'\n\nHệ thống sẽ chạy nhánh Case có giá trị khớp, hoặc Default nếu không có Case nào khớp.", "Evaluates a variable or expression to branch into matching Cases.\n\nCommon Switch variables:\n  • {{imageFound}}    → Case true / false (from WaitImage / WaitUntil)\n  • {{dtHour}}        → Case 8, 12, 17 (work shifts during the day)\n  • {{dtIsWeekend}}   → Case true (weekend) or false (workday)\n  • {{dtDayOfWeek}}   → Case 'Monday', 'Friday'\n  • {{screenState}}   → Case 'LOGIN', 'DASHBOARD', 'ERROR'\n\nExecutes the matching Case branch, or Default if no Case matches.", "변수 또는 표현식을 평가하여 일치하는 Case로 분기합니다."));
			break;
		case StepType.Case:
			BuildField(node, "caseValue", Loc.T("Giá trị so khớp (Case Value)", "Match Value (Case Value)", "일치 값 (Case Value)"));
			BuildInfo(Loc.T("Giá trị cần so khớp với biểu thức của Switch (không phân biệt hoa/thường).\n\nVí dụ giá trị Case tương ứng:\n  • true / false     (kết quả WaitImage {{imageFound}}, WaitUntil, {{dtIsWeekend}})\n  • 8, 12, 17        (theo số giờ {{dtHour}})\n  • Thứ Hai, Thứ Sáu (theo ngày {{dtDayOfWeek}})\n  • OK, ERROR, LOGIN (theo trạng thái màn hình)", "Value to match against the Switch expression (case-insensitive).\n\nCommon Case values:\n  • true / false     (results from WaitImage {{imageFound}}, WaitUntil, {{dtIsWeekend}})\n  • 8, 12, 17        (hours from {{dtHour}})\n  • Monday, Friday   (days from {{dtDayOfWeek}})\n  • OK, ERROR, LOGIN (screen status)", "Switch 표현식과 일치시킬 값입니다."));
			break;
		case StepType.Default:
			BuildInfo(Loc.T("Nhánh mặc định của Switch.\nChạy khi không có nhánh Case nào khớp với giá trị của Switch.", "Default branch of the Switch block.\nRuns when no Case branch matches the Switch value.", "일치하는 Case가 없을 때 실행되는 기본 분기입니다."));
			break;
		case StepType.EndSwitch:
			BuildInfo(Loc.T("Đóng khối Switch gần nhất. Các bước sau End Switch sẽ chạy bình thường.", "Closes the nearest Switch block. Steps after End Switch run normally.", "가장 가까운 Switch 블록을 닫습니다. 이후 단계는 정상 실행됩니다."));
			break;
		case StepType.Loop:
			BuildCombo(node, "loopType", "Loop type", new string[2] { "Count", "WhileCondition" });
			BuildField(node, "count", "Iteration count (Count mode)");
			BuildField(node, "condition", "Condition (WhileCondition mode)");
			BuildField(node, "iterationVariable", "Counter variable");
			BuildInfo(Loc.T("Các bước nằm GIỮA Loop và End Loop là thân vòng lặp.\n• Chế độ Count: lặp số lần cố định (biến đếm: {{i}} từ 0).\n• Chế độ WhileCondition: lặp khi điều kiện đúng (kiểm tra đầu mỗi vòng).\n\nVí dụ điều kiện While:\n  true                     → Lặp vô hạn (thoát bằng action Break)\n  {{imageFound}} != 'true'  → Lặp kiểm tra cho đến khi ảnh xuất hiện\n  {{dtHour}} < 17          → Lặp chạy trong giờ hành chính\n  {{count}} < 10           → Lặp theo biến đếm", "Steps BETWEEN Loop and End Loop form the loop body.\n• Count mode: fixed iterations (counter: {{i}} from 0).\n• WhileCondition mode: loops while condition is true.\n\nExamples for While condition:\n  true                     → Infinite loop (exit via Break)\n  {{imageFound}} != 'true'  → Loop until image appears\n  {{dtHour}} < 17          → Loop until end of working hours\n  {{count}} < 10           → Loop by counter variable", "루프 단계입니다."));
			break;
		case StepType.MonitorUntil:
			BuildField(node, "condition", "Stop condition");
			BuildQuickField(node, "pollingInterval", "Polling interval (ms)", new string[4] { "200", "300", "500", "1000" });
			BuildQuickField(node, "maxIterations", "Max iterations", new string[4] { "10", "50", "100", "10000" });
			BuildField(node, "iterationVariable", "Counter variable");
			BuildInfo("Runs the steps BETWEEN Monitor Until and End Loop repeatedly.\nAfter each round, it checks the stop condition. When the condition is true, the workflow continues after End Loop.\nTimeout is set in General settings → Timeout (ms).");
			break;
		case StepType.EndLoop:
			BuildInfo("Closes the nearest Loop. Steps after End Loop run when the loop has finished.");
			break;
		case StepType.Break:
			BuildInfo("Exits the nearest Loop containing this step immediately (remaining steps in the loop are skipped).\nUsually placed inside If: condition met → Break.\nOutside any Loop: stops the remaining steps of the job.");
			break;
		case StepType.TryCatchFinally:
			BuildTryCatchFinallyForm(node);
			break;
		case StepType.WaitUntil:
			BuildImageCaptureForm(node);
			BuildField(node, "condition", "Expression condition (leave empty to use an image)");
			BuildImageNotFoundBehaviorForm(node);
			BuildWaitImageVariablesAndOptions(node, "pollingInterval", "Polling interval (ms, default 500)");
			BuildInfo(Loc.T("Thoát ngay khi tìm thấy ảnh HOẶC điều kiện biểu thức là true.", "Exits as soon as the image matches OR the expression is true.", "이미지가 일치하거나 표현식이 true인 즉시 종료됩니다."));
			break;
		case StepType.SetVariable:
			BuildField(node, "variableName", "Variable name");
			BuildField(node, "value", "Value (supports {{expressions}})");
			break;
		case StepType.Math:
			BuildField(node, "expression", "Expression (supports {{variables}})", multiline: true);
			BuildQuickField(node, "decimals", "Round (decimal places, empty = none)", new string[4] { "", "0", "1", "2" });
			BuildField(node, "outputVariable", "Output variable (default: mathResult)");
			BuildInfo("Operators: +  -  *  /  % (modulo), parentheses ( ).\nDecimals use a dot: 1.5\n\nExamples:\n  {{a}} + {{b}}\n  ({{price}} * {{qty}}) * 1.1\n  {{total}} / {{count}}   (round 2)\n  {{stt}} % 2   → 0 = even, 1 = odd");
			break;
		case StepType.Text:
		{
			BuildCombo(node, "operation", "Operation", new string[9] { "Substring", "Replace", "Split", "Trim", "Case", "Length", "Find", "Pad", "RegexExtract" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			object value11;
			string text10 = ((!node.Parameters.TryGetValue("operation", out value11)) ? "Substring" : (value11?.ToString() ?? "Substring"));
			BuildField(node, "input", "Source text (supports {{variables}})", multiline: true);
			BuildSep();
			switch (text10)
			{
			case "Replace":
				BuildField(node, "search", "Search for");
				BuildField(node, "replaceWith", "Replace with (empty = delete)");
				BuildToggleField(node, "ignoreCase", "Ignore case");
				break;
			case "Split":
				BuildField(node, "delimiter", "Delimiter (\\t = tab)");
				BuildField(node, "index", "Take part number (1 = first; -1 = last)");
				BuildInfo("Number of parts is stored in {{textPartsCount}}.\nExample: split 'C:\\report\\file.xlsx' by '\\' take part -1 → file.xlsx");
				break;
			case "Trim":
				BuildCombo(node, "trimMode", "Trim at", new string[3] { "Both", "Start", "End" });
				BuildField(node, "trimChars", "Characters to trim (empty = whitespace)");
				break;
			case "Case":
				BuildCombo(node, "caseMode", "Case style", new string[3] { "UPPER", "lower", "Capitalize" });
				break;
			case "Length":
				BuildInfo("Counts the characters of the source text → stored in the output variable.");
				break;
			case "Find":
				BuildField(node, "search", "Search for");
				BuildToggleField(node, "ignoreCase", "Ignore case");
				BuildInfo("Result = start position (1 = first character; 0 = not found).\n{{textFound}} = true/false — use with If.");
				break;
			case "Pad":
				BuildCombo(node, "padSide", "Pad side", new string[2] { "Left", "Right" });
				BuildField(node, "totalLength", "Total length after padding");
				BuildField(node, "padChar", "Pad character (default 0)");
				BuildInfo("Example: '42' padded left with 0 to length 6 → 000042");
				break;
			case "RegexExtract":
				BuildField(node, "pattern", "Regex pattern");
				BuildField(node, "regexGroup", "Group (number/name — empty = whole match)");
				BuildInfo("Takes the FIRST match.\n{{textFound}} = true/false; {{textMatchCount}} = number of matches.\nExample: \\d{6} → first 6-digit sequence in OCR text.");
				break;
			default:
				BuildField(node, "startIndex", "Start at character (1 = first; -4 = last 4)");
				BuildField(node, "length", "Length (empty = to end)");
				BuildInfo("Positions beyond the text length are clamped automatically — no error.");
				break;
			}
			BuildField(node, "outputVariable", "Output variable (default: textResult)");
			break;
		}
		case StepType.DateTime:
		{
			BuildCombo(node, "operation", "Operation", new string[6] { "Get", "Add", "Diff", "WaitUntil", "StopwatchStart", "StopwatchStop" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			object value8;
			string text9 = ((!node.Parameters.TryGetValue("operation", out value8)) ? "Get" : (value8?.ToString() ?? "Get"));
			BuildSep();
			switch (text9)
			{
			case "Add":
				BuildField(node, "value", "Base date/time (empty = now)");
				BuildField(node, "years", "± Years (negative = subtract)");
				BuildField(node, "months", "± Months");
				BuildField(node, "days", "± Days");
				BuildField(node, "hours", "± Hours");
				BuildField(node, "minutes", "± Minutes");
				BuildField(node, "seconds", "± Seconds");
				BuildQuickField(node, "format", "Result format", new string[4] { "yyyy-MM-dd HH:mm:ss", "dd/MM/yyyy", "HH:mm:ss", "yyyyMMdd_HHmmss" });
				BuildField(node, "outputVariable", "Output variable (default: dateTime)");
				break;
			case "Diff":
				BuildField(node, "fromValue", "From (empty = now)");
				BuildField(node, "toValue", "To (empty = now)");
				BuildCombo(node, "unit", "Unit", new string[4] { "Seconds", "Minutes", "Hours", "Days" });
				BuildField(node, "outputVariable", "Output variable (default: timeDiff)");
				BuildInfo("Result: distance in the selected unit (negative when 'To' is before 'From').\n{{timeDiffText}} — text form d.hh:mm:ss");
				break;
			case "WaitUntil":
				BuildField(node, "targetTime", "Wait until (HH:mm or yyyy-MM-dd HH:mm:ss)");
				BuildToggleField(node, "waitTomorrow", "If today's time has passed → wait until tomorrow");
				BuildInfo("Waits until the exact moment, then continues.\nStop the job to cancel the wait.");
				break;
			case "StopwatchStart":
				BuildField(node, "timerName", "Timer name (default: timer)");
				BuildInfo("Starts timing. Place a StopwatchStop operation after the steps to measure.");
				break;
			case "StopwatchStop":
				BuildField(node, "timerName", "Timer name (default: timer)");
				BuildCombo(node, "unit", "Unit", new string[2] { "Seconds", "Milliseconds" });
				BuildField(node, "outputVariable", "Output variable (default: elapsed)");
				BuildInfo("Measures the time since the StopwatchStart with the same name.");
				break;
			default:
				BuildField(node, "value", "Date/time value (empty = now; e.g. 25/12/2026 08:30)");
				BuildQuickField(node, "format", "Result format", new string[4] { "yyyy-MM-dd HH:mm:ss", "dd/MM/yyyy", "HH:mm:ss", "yyyyMMdd_HHmmss" });
				BuildField(node, "outputVariable", "Output variable (default: dateTime)");
				BuildInfo(Loc.T("Các biến thời gian tự động sinh ra sau khi chạy (sử dụng ngay trong IF / Switch):\n  • {{dtHour}}      : Số giờ nguyên (0–23) → Dùng trong IF: {{dtHour}} >= 8 && {{dtHour}} < 17  |  Switch: {{dtHour}}\n  • {{dtTime}}      : Chuỗi giờ:phút:giây (HH:mm:ss) → Dùng trong IF: {{dtTime}} >= '08:00:00'\n  • {{dtDate}}      : Chuỗi ngày (yyyy-MM-dd, vd: 2026-10-21) → Dùng trong IF: {{dtDate}} >= '2026-10-01'\n  • {{dtDayOfWeek}} : Tên thứ (vd: Thứ Hai) → Dùng trong Switch: {{dtDayOfWeek}}\n  • {{dtIsWeekend}} : true (Thứ 7 / CN) hoặc false (ngày thường) → Dùng trong IF: {{dtIsWeekend}} == 'true'\n  • {{dtTimestamp}} : Chuỗi yyyyMMdd_HHmmss (đặt tên file báo cáo/ảnh)\n  • {{timeDiff}}    : Khoảng cách thời gian (khi dùng Operation = Diff)", "Variables automatically extracted (ready for IF / Switch):\n  • {{dtHour}}      : Hour number (0–23) → Use in IF: {{dtHour}} >= 8 && {{dtHour}} < 17  |  Switch: {{dtHour}}\n  • {{dtTime}}      : Time string (HH:mm:ss) → Use in IF: {{dtTime}} >= '08:00:00'\n  • {{dtDate}}      : Date string (yyyy-MM-dd, e.g. 2026-10-21) → Use in IF: {{dtDate}} >= '2026-10-01'\n  • {{dtDayOfWeek}} : Day name (e.g. Monday) → Use in Switch: {{dtDayOfWeek}}\n  • {{dtIsWeekend}} : true (weekend) or false (workday) → Use in IF: {{dtIsWeekend}} == 'true'\n  • {{dtTimestamp}} : yyyyMMdd_HHmmss (for file naming)\n  • {{timeDiff}}    : Elapsed time (when using Operation = Diff)", "날짜 및 시간 변수"));
				break;
			}
			break;
		}
		case StepType.GetVariable:
			BuildField(node, "variableName", "Variable name to read");
			BuildField(node, "outputVariable", "Save to variable (leave empty = keep as is)");
			break;
		case StepType.Log:
			BuildField(node, "message", "Log content (supports {{variables}})", multiline: true);
			BuildCombo(node, "level", "Level", new string[5] { "Info", "Warn", "Error", "Debug", "Success" });
			AddSectionHeader("Export to file (optional)");
			BuildBrowseFolderField(node, "logFolder", "Save folder");
			BuildField(node, "logFileName", "File name  (e.g. report  or  log_{{date}}) — extension added automatically per format");
			AddHint("Leave both fields above empty → only shows in Run History, no file created");
			BuildCombo(node, "logFormat", "Format", new string[3] { "txt", "csv", "xlsx" });
			BuildToggleField(node, "tableMode", "Export as table (auto-detect columns from content)");
			AddHint("Enable when the message contains tabular data (from OCR, JSON variables, etc.)");
			BuildToggleField(node, "appendMode", "Append to end of file (off = overwrite entirely)");
			break;
		case StepType.Comment:
			BuildField(node, "text", "Comment", multiline: true);
			break;
		case StepType.OpenBrowser:
			AddHint("Tự động bám vào Chrome/Edge đang mở sẵn nếu có (cần trình duyệt được khởi động kèm cờ --remote-debugging-port=9222); không có thì tự mở trình duyệt mới.");
			BuildField(node, "url", "Initial URL");
			BuildCombo(node, "browserType", "Browser (khi cần tự mở mới)", new string[3] { "Chrome", "Firefox", "Edge" });
			BuildToggleField(node, "headless", "Run hidden (Headless) — khi cần tự mở mới");
			break;
		case StepType.NavigateTo:
			BuildField(node, "url", "Target URL");
			break;
		case StepType.CloseBrowser:
			BuildInfo("Closes the browser opened in this job.");
			break;
		case StepType.WebClick:
		case StepType.WebDoubleClick:
		case StepType.WebRightClick:
		case StepType.WebWaitForElement:
			BuildWebSelectorForm(node);
			break;
		case StepType.WebTakeScreenshot:
			BuildBrowseField(node, "path", "Save screenshot to (empty = temp file)", open: false);
			break;
		case StepType.WebType:
			BuildWebSelectorForm(node);
			BuildSep();
			BuildField(node, "text", "Text to enter");
			BuildToggleField(node, "clearFirst", "Clear before typing");
			BuildToggleField(node, "pressEnterAfter", "Press Enter after typing");
			break;
		case StepType.WebGetText:
			BuildWebSelectorForm(node);
			BuildSep();
			BuildField(node, "variableName", "Save text to variable");
			break;
		case StepType.WebGetAttribute:
			BuildWebSelectorForm(node);
			BuildSep();
			BuildField(node, "attribute", "Attribute name (e.g. href, value, class)");
			BuildField(node, "variableName", "Save result to variable");
			break;
		case StepType.WebRunScript:
			BuildField(node, "script", "JavaScript", multiline: true);
			BuildField(node, "variableName", "Save result to variable (optional)");
			break;
		case StepType.WebSwitchFrame:
			BuildField(node, "selector", "iframe selector");
			break;
		case StepType.WebSwitchTab:
			BuildField(node, "index", "Tab index (0 = first)");
			break;
		case StepType.WebDismissPopup:
			BuildToggleField(node, "handleDialogs", "Auto-accept alert/confirm/prompt");
			BuildToggleField(node, "closeNewTabs", "Auto-close new popup tabs/windows");
			BuildToggleField(node, "closeOverlay", "Auto-close cookie/ad overlay hiện tại");
			BuildField(node, "extraCloseTexts", "Extra close button text (phân tách bằng dấu phẩy)");
			break;
		case StepType.WebHover:
			BuildWebSelectorForm(node);
			break;
		case StepType.WebSelectOption:
			BuildWebSelectorForm(node);
			BuildField(node, "option", "Option value or label");
			break;
		case StepType.WebSetChecked:
			BuildWebSelectorForm(node);
			BuildToggleField(node, "checked", "Checked state");
			break;
		case StepType.WebPressKey:
			BuildWebSelectorForm(node);
			BuildField(node, "key", "Key or shortcut (e.g. Enter, Control+A)");
			break;
		case StepType.WebUploadFile:
			BuildWebSelectorForm(node);
			BuildBrowseField(node, "path", "File to upload", open: true);
			break;
		case StepType.WebDownload:
			BuildWebSelectorForm(node);
			BuildBrowseFolderField(node, "folder", "Download folder");
			BuildField(node, "variableName", "Save downloaded path to variable");
			break;
		case StepType.WebGetPageInfo:
			BuildField(node, "urlVariable", "URL output variable");
			BuildField(node, "titleVariable", "Title output variable");
			break;
		case StepType.WebWaitForUrl:
			BuildField(node, "url", "URL or glob pattern (e.g. **/dashboard)");
			break;
		case StepType.WebScroll:
			BuildWebSelectorForm(node);
			BuildField(node, "deltaX", "Horizontal scroll pixels (without selector)");
			BuildField(node, "deltaY", "Vertical scroll pixels (without selector)");
			BuildInfo("With a selector, scrolls that element into view. Without one, scrolls the page by pixels.");
			break;
		case StepType.WebDragDrop:
			BuildWebSelectorForm(node);
			BuildField(node, "targetSelector", "Drop target selector");
			break;
		case StepType.WebExtractTable:
			BuildWebSelectorForm(node);
			BuildField(node, "rowSelector", "Row selector relative to table");
			BuildField(node, "cellSelector", "Cell selector relative to row");
			BuildField(node, "variableName", "Output TSV variable");
			break;
		case StepType.WebGetElementCount:
			BuildWebSelectorForm(node);
			BuildField(node, "variableName", "Output count variable");
			break;
		case StepType.StartNetworkCapture:
			BuildInfo("Records all requests in this browser context, including headers and login cookies. Output is encrypted for this Windows user.");
			BuildBrowseField(node, "path", "Encrypted capture file (.amcapture; empty = automatic)", open: false);
			BuildField(node, "maxBodyBytes", "Max bytes per request/response body");
			BuildField(node, "maxEntries", "Maximum number of requests");
			break;
		case StepType.StopNetworkCapture:
			BuildInfo("Saves the encrypted history and current browser cookies. Close Browser also saves an active capture.");
			BuildField(node, "variableName", "Output file path variable");
			break;
		case StepType.ReadNetworkCapture:
			BuildInfo("Decrypts a capture saved by this Windows user into a workflow variable. The JSON includes login cookies and headers; handle it as a secret.");
			BuildBrowseField(node, "path", "Encrypted capture file", open: true);
			BuildField(node, "variableName", "Output JSON variable");
			break;
		case StepType.SetClipboard:
			BuildField(node, "text", "Text (supports {{expressions}})");
			break;
		case StepType.GetClipboard:
			BuildField(node, "variableName", "Save to variable");
			break;
		case StepType.ReadFile:
			BuildBrowseField(node, "path", "File path", open: true);
			BuildField(node, "variableName", "Save content to variable");
			BuildCombo(node, "encoding", "Encoding", new string[3] { "UTF-8", "UTF-16", "ASCII" });
			break;
		case StepType.WriteFile:
		case StepType.AppendFile:
			BuildBrowseField(node, "path", "File path", open: false);
			BuildField(node, "content", "Content (supports {{expressions}})", multiline: true);
			BuildCombo(node, "encoding", "Encoding", new string[3] { "UTF-8", "UTF-16", "ASCII" });
			break;
		case StepType.SendEmail:
			BuildEmailRecipientsField(node, "to", "Recipients (email, separated by ;)");
			BuildField(node, "subject", "Subject");
			BuildEmailBodyField(node);
			BuildMultiFileBrowseField(node, "attachments", "Attachments (separated by ;)");
			BuildSep();
			AddHint("Leave SMTP settings below blank to use global settings in App Settings — only fill in if this step needs to send through a different SMTP account.");
			BuildField(node, "smtpHost", "SMTP Host (override)");
			BuildField(node, "smtpPort", "SMTP Port (override)");
			BuildToggleField(node, "smtpUseSsl", "Use SSL/TLS (override)");
			BuildField(node, "smtpUsername", "SMTP Username (override)");
			BuildSecurePasswordField(node, "Smtp", "smtpPassword", "SMTP Password (override)");
			BuildField(node, "fromEmail", "From address (override)");
			BuildField(node, "fromName", "From name (override)");
			break;
		case StepType.ShowPopup:
			BuildField(node, "title", "Popup title");
			BuildField(node, "message", "Display content (supports {{expressions}})", multiline: true);
			BuildCombo(node, "contentType", "Content type", new string[4] { "Auto", "Text", "Table", "Image" });
			AddHint("Text: message={{ocrText}} or {{excelTable}}. Table: choose Table to display the latest Read Excel table, or use {{excelTable}} as TSV text. Image: choose Image and use {{ocrFile}}.");
			BuildSep();
			AddSectionHeader("\ud83c\udf9b  Display options");
			BuildCombo(node, "theme", "Theme", new string[6] { "cyber", "dark", "info", "success", "warning", "error" });
			BuildToggleField(node, "showCloseButton", "Show close button (✕) top-right");
			BuildField(node, "durationSeconds", "Auto-close after (seconds) — 0 = wait for user");
			BuildCombo(node, "scrollMode", "Content scroll mode", new string[3] { "Static", "HorizontalLed", "VerticalUp" });
			BuildField(node, "scrollSpeed", "Scroll speed (pixels/second, 10–500)");
			BuildToggleField(node, "scrollLoop", "Loop content continuously");
			AddHint("HorizontalLed: scrolls right to left like an LED sign. VerticalUp: scrolls from bottom to top.");
			BuildSep();
			AddSectionHeader("\ud83d\uddf3  Choice Mode");
			BuildField(node, "choices", "Choices — separated by  |  (e.g. Yes|No|Cancel)");
			BuildField(node, "resultVariable", "Save choice to variable");
			BuildInfo("When choices are set: the workflow waits until the user clicks a button.\nThe result (button text) is saved to {{popupResult}} (or a custom variable).\nUse with IF:  {{popupResult}} == 'Yes'");
			break;
		case StepType.ScrollingPopup:
			BuildField(node, "title", "Popup title");
			BuildField(node, "message", "Scrolling content (supports {{variables}})", multiline: true);
			BuildCombo(node, "direction", "Scroll direction", new string[3] { "HorizontalLed", "VerticalUp", "Story" });
			BuildStoryLinesEditor(node);
			BuildField(node, "storyIntervalSeconds", "Interval between story lines (seconds, 0.5–30)");
			BuildField(node, "speed", "Speed (pixels/second, 10–500)");
			BuildField(node, "fontSize", "Font size (12–72)");
			BuildToggleField(node, "loop", "Loop content continuously");
			BuildField(node, "durationSeconds", "Auto-close after (seconds) — 0 = do not auto-close");
			BuildToggleField(node, "showCloseButton", "Show close button (✕)");
			BuildInfo("HorizontalLed: LED sign scrolling right to left.\nVerticalUp: content scrolls from bottom to top.\nStory: shows the added lines one by one; unchecked lines are skipped.\nUse message={{apiResult}} to present API results.");
			break;
		case StepType.GetTriggerVariable:
		case StepType.PasteToWindow:
		{
			BuildInfo(Loc.T("Đọc trigger & tự động dán (Ctrl+V) vào cửa sổ đích hoặc active window.", "Reads trigger & pastes (Ctrl+V) into target or active window.", "트리거를 읽고 대상 창 또는 활성 창에 자동 붙여넣기(Ctrl+V)합니다."));
			BuildToggleField(node, "autoPaste", Loc.T("Tự động dán (Ctrl+V)", "Auto paste (Ctrl+V)", "자동 붙여넣기 (Ctrl+V)"));
			BuildToggleField(node, "pressEnter", Loc.T("Nhấn Enter sau khi dán", "Press Enter After Typing", "입력 후 Enter"));
			BuildCombo(node, "contentMode", Loc.T("Nội dung gửi", "Content to send", "전송 내용"), new string[4] { "Both", "TableOnly", "ChatOnly", "Auto" });
			BuildField(node, "windowTitle", Loc.T("Cửa sổ đích (để trống = active)", "Target window (empty = active)", "대상 창 (비워둘 시 활성 창)"));
			BuildField(node, "delayMs", Loc.T("Delay trước paste (ms, mặc định 200)", "Delay before paste (ms, default 200)", "붙여넣기 전 지연(ms, 기본 200)"));
			BuildCombo(node, "tableFormat", Loc.T("Định dạng bảng", "Table format", "표 서식"), new string[6] { "Auto", "TextArt", "MarkdownTable", "FixedWidth", "PlainText", "TSV" });
			AddLabel(Loc.T("Font chữ", "Font", "글꼴"));
			if (!node.Parameters.ContainsKey("fontName"))
			{
				node.Parameters["fontName"] = "";
			}
			System.Windows.Controls.ComboBox comboBox2 = new System.Windows.Controls.ComboBox();
			comboBox2.IsEditable = true;
			comboBox2.ItemsSource = new string[14]
			{
				"", "Calibri", "Arial", "Times New Roman", "Courier New", "Verdana", "Tahoma", "Georgia", "Trebuchet MS", "Segoe UI",
				"Century Gothic", "Garamond", "Book Antiqua", "Palatino Linotype"
			};
			comboBox2.Text = node.Parameters["fontName"]?.ToString() ?? "";
			comboBox2.Foreground = Brush("#FFFFFF");
			comboBox2.Background = Brush("#0D1117");
			comboBox2.BorderBrush = Brush("#334155");
			comboBox2.Padding = new Thickness(8.0, 6.0, 8.0, 6.0);
			System.Windows.Controls.ComboBox comboBox3 = comboBox2;
			comboBox3.SelectionChanged += delegate(object s, SelectionChangedEventArgs _)
			{
				if (s is System.Windows.Controls.ComboBox comboBox4)
				{
					node.Parameters["fontName"] = comboBox4.SelectedItem?.ToString() ?? "";
				}
			};
			comboBox3.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, (TextChangedEventHandler)delegate(object s, TextChangedEventArgs _)
			{
				if (s is System.Windows.Controls.ComboBox comboBox4)
				{
					node.Parameters["fontName"] = comboBox4.Text;
				}
			});
			comboBox3.LostFocus += delegate(object s, RoutedEventArgs _)
			{
				if (s is System.Windows.Controls.ComboBox comboBox4)
				{
					node.Parameters["fontName"] = comboBox4.Text;
				}
			};
			ParamsPanel.Children.Add(comboBox3);
			BuildField(node, "fontSize", Loc.T("Cỡ chữ pt (mặc định 12)", "Font size pt (default 12)", "글꼴 크기 pt (기본 12)"));
			BuildSep();
			AddLabel(Loc.T("Dữ liệu gửi / Biến GetData (Tự động nhận diện Table / Text)", "Content / Variable (Auto-detects Table or Text)", "전송할 데이터 / 변수 (표 또는 텍스트 자동 감지)"));
			string text11 = node.Parameters.GetValueOrDefault("inputContent")?.ToString();
			if (string.IsNullOrWhiteSpace(text11))
			{
				string text12 = node.Parameters.GetValueOrDefault("triggerKey")?.ToString();
				string text13 = node.Parameters.GetValueOrDefault("text")?.ToString();
				if (!string.IsNullOrWhiteSpace(text12) && !text12.Equals("triggerContent", StringComparison.OrdinalIgnoreCase))
				{
					text11 = text12;
				}
				else if (!string.IsNullOrWhiteSpace(text13) && !text13.Equals("{{triggerContent}}", StringComparison.OrdinalIgnoreCase))
				{
					text11 = text13;
				}
			}
			if (!node.Parameters.ContainsKey("inputContent"))
			{
				node.Parameters["inputContent"] = text11 ?? "";
			}
			detectBadge = new Border
			{
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
				Margin = new Thickness(0.0, 4.0, 0.0, 8.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left
			};
			detectText = new TextBlock
			{
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold
			};
			detectBadge.Child = detectText;
			System.Windows.Controls.TextBox unifiedTb = new System.Windows.Controls.TextBox
			{
				Text = (text11 ?? ""),
				Background = Brush("#0D1117"),
				Foreground = Brush("#FFFFFF"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
				FontSize = 12.0
			};
			unifiedTb.TextChanged += delegate
			{
				string text14 = unifiedTb.Text;
				node.Parameters["inputContent"] = text14;
				node.Parameters["triggerKey"] = text14;
				node.Parameters["text"] = text14;
				UpdateDetectionBadge(text14);
			};
			ParamsPanel.Children.Add(unifiedTb);
			UpdateDetectionBadge(text11 ?? "");
			ParamsPanel.Children.Add(detectBadge);
			BuildField(node, "outputVariable", Loc.T("Lưu vào biến (mặc định: triggerOutput)", "Save to variable (default: triggerOutput)", "저장할 변수 (기본: triggerOutput)"));
			BuildField(node, "defaultValue", Loc.T("Giá trị mặc định (khi biến trống)", "Default value (if variable empty)", "기본값 (변수가 비었을 시)"));
			break;
		}
		case StepType.SetData:
			BuildSetDataForm(node);
			break;
		case StepType.DeleteFile:
			BuildBrowseFileOrFolderField(node, "path", "File or folder path to delete/empty");
			BuildToggleField(node, "ignoreNotFound", "Ignore if target does not exist");
			break;
		case StepType.CopyFile:
			BuildBrowseField(node, "source", "Source file", open: true);
			BuildBrowseField(node, "destination", "Destination file", open: false);
			BuildToggleField(node, "overwrite", "Overwrite if destination file exists");
			break;
		case StepType.MoveFile:
			BuildBrowseFileOrFolderField(node, "source", "Source file or folder");
			BuildBrowseFolderField(node, "destination", "Destination folder");
			BuildToggleField(node, "overwrite", "Overwrite if destination file/folder exists");
			BuildInfo("Rename: To rename a file during move, manually append the new filename to the 'Destination folder' path (e.g., D:\\Backup\\newname.txt). If it is a directory or ends with a slash, the original name is kept.");
			break;
		case StepType.CreateFolder:
			BuildBrowseField(node, "path", "Folder path to create", open: false);
			BuildInfo("Automatically creates parent folders if they do not exist.");
			break;
		case StepType.DeleteFolder:
			BuildBrowseField(node, "path", "Folder path to delete", open: false);
			BuildToggleField(node, "recursive", "Delete all contents inside (recursive)");
			BuildToggleField(node, "ignoreNotFound", "Ignore if folder does not exist");
			BuildInfo("Warning: Recursive=true permanently deletes every file/folder inside.");
			break;
		case StepType.ListFiles:
			BuildBrowseField(node, "path", "Folder to list", open: false);
			BuildField(node, "pattern", "File filter (e.g. *.txt, *.csv, report_*.xlsx)");
			BuildToggleField(node, "recursive", "Include subfolders (recursive)");
			BuildSep();
			BuildField(node, "outputVariable", "Save list (JSON array) to variable");
			BuildField(node, "countVariable", "Save file count to variable");
			BuildInfo("Result:\n  {{fileList}}  = JSON array of full paths\n  {{fileCount}} = number of files found\n\nUse with Loop → loopType=Count → count={{fileCount}}");
			break;
		case StepType.FileExists:
			BuildBrowseField(node, "path", "File path to check", open: true);
			BuildField(node, "outputVariable", "Save result (true/false) to variable");
			BuildInfo("Use with IF:\n  Condition: {{fileExists}} == 'true'");
			break;
		case StepType.FolderExists:
			BuildBrowseField(node, "path", "Folder path to check", open: false);
			BuildField(node, "outputVariable", "Save result (true/false) to variable");
			BuildInfo("Use with IF:\n  Condition: {{folderExists}} == 'true'");
			break;
		case StepType.GetFileInfo:
			BuildBrowseField(node, "path", "File path", open: true);
			BuildField(node, "prefix", "Output variable prefix (default: file)");
			BuildInfo("Variables created:\n  {{fileName}}       — file name\n  {{fileExtension}}  — extension (.txt, .csv...)\n  {{fileDirectory}}  — containing folder\n  {{fileSizeBytes}}  — size (bytes)\n  {{fileSizeKB}}     — size (KB)\n  {{fileSizeMB}}     — size (MB)\n  {{fileCreated}}    — created date (yyyy-MM-dd HH:mm:ss)\n  {{fileModified}}   — modified date (yyyy-MM-dd HH:mm:ss)");
			break;
		case StepType.ReadScreenText:
		{
			EnsureParam(node, "captureMode", "MultiData");
			if ((node.Parameters["captureMode"]?.ToString() ?? "MultiData").Equals("MultiData", StringComparison.OrdinalIgnoreCase))
			{
				BuildCombo(node, "captureMode", "Teach source", new string[3] { "MultiData", "Region", "Element" }).SelectionChanged += delegate
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						UpdatePropertiesPanel(node);
					});
				};
				EnsureParam(node, "resultType", "Text");
				BuildCombo(node, "resultType", "Capture result", new string[2] { "Text", "Image" }).SelectionChanged += delegate
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						UpdatePropertiesPanel(node);
					});
				};
				BuildMultiDataViewer(node);
				BuildField(node, "outputVariable", "Master Variable for all data (Dictionary/JSON)");
				if (string.Equals(node.Parameters["resultType"]?.ToString(), "Image", StringComparison.OrdinalIgnoreCase))
				{
					BuildBrowseFolderField(node, "filePath", "Folder to save Region image files (.png)");
				}
				else
				{
					BuildOcrExportForm(node);
				}
				BuildInfo("MultiData reads all collected elements and regions in 1 single step. If Result Type is 'Image', region screenshots are saved directly as PNG files. If 'Text', text is extracted from each target.");
				break;
			}
			if (!node.Parameters.ContainsKey("resultType"))
			{
				node.Parameters["resultType"] = ((node.Parameters.GetValueOrDefault("tableOutput")?.ToString() == "true") ? "Table" : "Text");
			}
			System.Windows.Controls.ComboBox comboBox = BuildCombo(node, "captureMode", "Teach source", new string[3] { "Region", "Element", "MultiData" });
			comboBox.SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			BuildScanRegionForm(node, "text, table, or image", comboBox);
			System.Windows.Controls.ComboBox resultTypeCombo = BuildCombo(node, "resultType", "Capture result", new string[3] { "Text", "Table", "Image" });
			resultTypeCombo.SelectionChanged += delegate
			{
				string text14 = resultTypeCombo.SelectedItem?.ToString() ?? "Text";
				node.Parameters["tableOutput"] = ((text14 == "Table") ? "true" : "false");
				Dictionary<string, object> parameters = node.Parameters;
				string value14 = ((text14 == "Image") ? "png" : ((!(text14 == "Table")) ? "xlsx" : "xlsx"));
				parameters["fileFormat"] = value14;
				if (text14 == "Image")
				{
					node.Parameters["exportToFile"] = "true";
				}
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			string text2 = node.Parameters.GetValueOrDefault("resultType")?.ToString() ?? "Text";
			if (!text2.Equals("Table", StringComparison.OrdinalIgnoreCase))
			{
				node.Parameters["captureMethod"] = "OCR";
			}
			EnsureParam(node, "captureMethod", "OCR");
			string text3 = node.Parameters["captureMethod"]?.ToString() ?? "OCR";
			if (text3.Equals("ClipboardTable", StringComparison.OrdinalIgnoreCase))
			{
				node.Parameters["captureMethod"] = "Clipboard Table";
				text3 = "Clipboard Table";
			}
			string[] options = ((!text2.Equals("Table", StringComparison.OrdinalIgnoreCase)) ? new string[1] { "OCR" } : new string[2] { "OCR", "Clipboard Table" });
			BuildCombo(node, "captureMethod", "Capture method", options).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			if (text2.Equals("Table", StringComparison.OrdinalIgnoreCase) && text3.Equals("Clipboard Table", StringComparison.OrdinalIgnoreCase))
			{
				BuildToggleField(node, "clipboardSelectAll", "Select entire taught Grid region before copying");
				BuildToggleField(node, "clipboardClickTarget", "Click the selected element before copying");
				AddHint("Grid Table first reads visible cells directly through UI Automation, then falls back to Clipboard only if Nexacro does not expose the cells. It avoids OCR and renders the header with the captured rows.");
			}
			AddHint("Region: drag a rectangle. Element: hover to highlight a UI element and click it; its bounding box becomes the capture region.");
			BuildField(node, "outputVariable", "Variable for text or image path (default: ocrText)");
			BuildOcrExportForm(node);
			BuildInfo("Text -> variable. Table -> tab-separated variable and optional Excel. Image -> PNG file path in the output variable.");
			break;
		}
		case StepType.ReadBarcode:
			BuildScanRegionForm(node, "barcode or QR code");
			BuildField(node, "outputVariable", "Variable to store code content (default: barcodeText)");
			BuildField(node, "formatVariable", "Variable to store code type (default: barcodeFormat)");
			BuildResultExportForm(node, "barcode/QR", "barcodeFile");
			BuildInfo("Output variables:\n  {{barcodeText}}   — barcode/QR content\n  {{barcodeFormat}} — QR_CODE, CODE_128, EAN_13, ...\n  {{barcodeFile}}   — exported file path\n  {{barcodeError}}  — most recent error\n\nTip: select tightly around the code, with a clear, unobstructed image.");
			break;
		case StepType.ImageClick:
			BuildImageCaptureForm(node);
			BuildCombo(node, "clickType", "Click type", new string[3] { "Left", "Right", "Double" });
			BuildField(node, "threshold", "Match threshold (0.0–1.0, default 0.85)");
			BuildField(node, "offsetX", "Offset X (pixels from center)");
			BuildField(node, "offsetY", "Offset Y (pixels from center)");
			BuildInfo("After click:\n  {{imageMatchX}} — found X coordinate\n  {{imageMatchY}} — found Y coordinate\n  {{imageMatchScore}} — match score (0.0–1.0)");
			break;
		case StepType.WaitForImage:
			BuildImageCaptureForm(node);
			BuildImageNotFoundBehaviorForm(node);
			BuildWaitImageVariablesAndOptions(node, "pollingMs", "Check every ... ms (default 500)");
			BuildInfo(Loc.T("Chờ đến khi ảnh xuất hiện trong thời gian Timeout.\n{{imageFound}} == 'true' nếu tìm thấy ảnh, 'false' nếu hết thời gian chờ.", "Waits for the image to appear within the Timeout.\n{{imageFound}} == 'true' if matched, 'false' if timed out.", "Timeout 시간 내에 이미지가 나타날 때까지 대기합니다.\n일치 시 {{imageFound}} == 'true', 시간 초과 시 'false'."));
			break;
		case StepType.ReadExcel:
		{
			BuildBrowseField(node, "filePath", "Excel file path (.xlsx)", open: true);
			BuildExcelSelectButton(node);
			BuildField(node, "sheetName", "Sheet name (leave empty = first sheet)");
			BuildCombo(node, "readMode", "Mode", new string[2] { "Table", "Cell" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			if (node.Parameters.TryGetValue("readMode", out object value13) && value13?.ToString() == "Cell")
			{
				BuildField(node, "cell", "Cell address (e.g. A1, C5)");
				BuildField(node, "outputVariable", "Variable to store the cell value");
				BuildInfo("Reads a single cell. The formatted value is stored by default into {{excelCellValue}}.");
				break;
			}
			BuildToggleField(node, "hasHeader", "First row is column headers");
			BuildField(node, "range", "Range (e.g. A1:E20 — leave empty = whole sheet)");
			BuildEditableVariableCombo(node, "rowCountVariable", "Output Variable — row count", "excelRowCount", new string[2] { "excelRowCount", "myRowCount" });
			BuildEditableVariableCombo(node, "colCountVariable", "Output Variable — column count", "excelColCount", new string[1] { "excelColCount" });
			BuildEditableVariableCombo(node, "tableVariable", "Output Variable — table", "excelTable", new string[1] { "excelTable" });
			BuildEditableVariableCombo(node, "sheetNameVariable", "Output Variable — sheet name", "excelSheetName", new string[1] { "excelSheetName" });
			AddHint("Choose an output variable or type a custom variable name.");
			BuildInfo("Reads the whole table/range.\n  Table data is ready for Paste To Window\n  {{excelRowCount}}  — number of data rows\n  {{excelColCount}}  — number of columns\n  {{excelSheetName}} — actual sheet name\n  {{excelTable}} — full table as TSV text for Show Popup or Log\n  myRowCount — example custom row-count variable (use {{myRowCount}})");
			break;
		}
		case StepType.WriteExcel:
		{
			BuildBrowseField(node, "filePath", "Output Excel file path (.xlsx)", open: false, "Excel Workbook (*.xlsx)|*.xlsx", ".xlsx");
			BuildField(node, "sheetName", "Sheet name");
			BuildCombo(node, "writeMode", "Mode", new string[2] { "Table", "Cell" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			if (node.Parameters.TryGetValue("writeMode", out object value12) && value12?.ToString() == "Cell")
			{
				BuildField(node, "cell", "Cell address (e.g. A1, C5)");
				BuildField(node, "value", "Value to write (supports {{variables}})");
				BuildInfo("Writes one value into the cell. Creates the file/sheet if missing; other cells stay intact.");
			}
			else
			{
				BuildField(node, "tableInput", "Content to write (TSV / {{variable}})", multiline: true);
				AddHint("Leave blank to use the latest Read Excel/GetData table. For manual input, use the first line as headers and tab-separated rows.");
				BuildToggleField(node, "includeHeader", "Write column headers");
				BuildToggleField(node, "overwrite", "Overwrite if file exists");
				BuildInfo("Writes the table from the most recent Read Excel action.\nAfter writing:\n  {{excelOutputPath}} — created file path\n  {{excelWrittenRows}} — number of rows written");
			}
			break;
		}
		case StepType.AppendExcelRow:
			BuildBrowseField(node, "filePath", "Excel file path (.xlsx)", open: false, "Excel Workbook (*.xlsx)|*.xlsx", ".xlsx");
			BuildField(node, "sheetName", "Sheet name");
			BuildField(node, "values", "Single-row data");
			BuildField(node, "delimiter", "Delimiter (default |)");
			BuildInfo("Example: {{name}}|{{email}}|{{status}}. The new row is added after the current last row.");
			break;
		case StepType.ExecuteMacro:
			BuildBrowseField(node, "filePath", Loc.T("Đường dẫn file Excel (.xlsm, .xlsb, .xls, .xlsx) — tùy chọn", "Excel file path (.xlsm, .xlsb, .xls, .xlsx) — optional", "Excel 파일 경로 (.xlsm, .xlsb, .xls, .xlsx) — 선택 사항"), open: true, "Excel Macro-Enabled Files (*.xlsm;*.xlsb;*.xls;*.xlsx)|*.xlsm;*.xlsb;*.xls;*.xlsx|All Files (*.*)|*.*", ".xlsm");
			BuildField(node, "macroName", Loc.T("MacroName (Tên Macro cần chạy)", "MacroName (Macro name to run)", "MacroName (실행할 매크로 이름)"));
			BuildField(node, "arguments", Loc.T("Arguments (Tham số truyền vào Macro, phân tách bởi dấu phẩy — tùy chọn)", "Arguments (Comma-separated macro parameters — optional)", "Arguments (쉼표로 구분된 매크로 매개변수 — 선택 사항)"));
			BuildEditableVariableCombo(node, "outputVariable", Loc.T("Output Variable — kết quả trả về của Macro", "Output Variable — Macro return value", "Output Variable — 매크로 반환 값"), "macroResult", new string[1] { "macroResult" });
			AddHint(Loc.T("Tên Macro (MacroName) là tên Sub hoặc Function trong file Excel đang mở ở cửa sổ hiện tại (ví dụ: MyMacro hoặc Module1.MyMacro).", "MacroName is the Sub or Function name in the currently open Excel workbook (e.g., MyMacro or Module1.MyMacro).", "MacroName은 현재 열려 있는 Excel 통합 문서의 Sub 또는 Function 이름입니다 (예: MyMacro 또는 Module1.MyMacro)."));
			BuildInfo(Loc.T("Thực thi Macro VBA trong file Excel đang mở ở cửa sổ hiện tại.\n  • MacroName: Điền tên Macro trong file Excel để chạy.\n  • Arguments: (Tùy chọn) các tham số truyền vào Macro cách nhau bằng dấu phẩy.\n  • Kết quả trả về (nếu Macro là Function) sẽ lưu vào biến {{macroResult}}.", "Executes a VBA macro in the currently open Excel workbook.\n  • MacroName: Enter the Macro name to run in the open Excel file.\n  • Arguments: (Optional) comma-separated parameters passed to the macro.\n  • Return value (if the macro is a Function) will be saved in {{macroResult}}.", "현재 열려 있는 Excel 통합 문서에서 VBA 매크로를 실행합니다.\n  • MacroName: 실행할 열려 있는 Excel 파일의 매크로 이름을 입력합니다.\n  • Arguments: (선택 사항) 매크로에 전달할 쉼표로 구분된 인수입니다.\n  • 반환 값(매크로가 Function인 경우)은 {{macroResult}} 변수에 저장됩니다."));
			break;
		case StepType.ReadCsv:
			BuildBrowseField(node, "filePath", "CSV file path", open: true, "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*", ".csv");
			BuildField(node, "delimiter", "Delimiter (, ; or \\t)");
			BuildToggleField(node, "hasHeader", "First row is column headers");
			BuildInfo("Data is loaded into the current table for use with Write Excel, Write CSV or Paste To Window.");
			break;
		case StepType.WriteCsv:
			BuildBrowseField(node, "filePath", "Output CSV file path", open: false, "CSV Files (*.csv)|*.csv", ".csv");
			BuildField(node, "delimiter", "Delimiter (, ; or \\t)");
			BuildToggleField(node, "includeHeader", "Write column headers");
			BuildToggleField(node, "overwrite", "Overwrite if file exists");
			BuildInfo("Writes the current table from Read Excel or Read CSV. Automatically handles quotes, delimiters and line breaks.");
			break;
		case StepType.DatabaseQuery:
			BuildDatabaseQueryForm(node);
			break;
		case StepType.SerialPort:
		{
			BuildComPortField(node, "COM Port");
			BuildQuickField(node, "baudRate", "Baud rate", new string[4] { "9600", "19200", "38400", "115200" });
			BuildCombo(node, "parity", "Parity", new string[5] { "None", "Odd", "Even", "Mark", "Space" });
			BuildCombo(node, "dataBits", "Data bits", new string[4] { "8", "7", "6", "5" });
			BuildCombo(node, "stopBits", "Stop bits", new string[3] { "One", "Two", "OnePointFive" });
			BuildSep();
			BuildCombo(node, "mode", "Mode", new string[2] { "Send", "Listen" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			if (node.Parameters.TryGetValue("mode", out object value9) && value9?.ToString() == "Listen")
			{
				BuildCombo(node, "terminator", "Terminator (end of message)", new string[4] { "None", "LF", "CR", "CRLF" });
				BuildQuickField(node, "listenTimeoutMs", "Listen timeout (0 = wait forever)", new string[4] { "0", "5000", "30000", "60000" }, "ms");
				BuildField(node, "outputVariable", "Output variable (default: serialData)");
				BuildInfo("Opens the port once and WAITS for incoming data (scale, measuring device…).\nExits when: terminator received / 150ms silence after data / timeout reached.\nTimeout = 0: wait forever — cancel with the Stop button.\nData is stored in {{serialData}}.\nTo wait repeatedly: wrap in a Loop (WhileCondition), exit with Break.");
				break;
			}
			BuildCombo(node, "source", "Source", new string[2] { "Text", "TableRows" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			if (node.Parameters.TryGetValue("source", out object value10) && value10?.ToString() == "TableRows")
			{
				BuildBrowseField(node, "filePath", "Data file", open: true, "Excel & CSV (*.xlsx;*.xls;*.csv)|*.xlsx;*.xls;*.csv|All Files (*.*)|*.*");
				BuildField(node, "sheetName", "Sheet name");
				BuildToggleField(node, "hasHeader", "Has header");
				BuildField(node, "rowRange", "Row range (A2:B7 or 60 or 2-7)");
				BuildField(node, "csvDelimiter", "CSV delimiter");
				BuildField(node, "sendColumn", "Send column");
				BuildTableFilePreviewButton(node);
				BuildField(node, "rowDelimiter", "Row delimiter");
				BuildQuickField(node, "delayBetweenMs", "Delay between rows", new string[4] { "0", "100", "200", "500" }, "ms");
			}
			else
			{
				BuildField(node, "sendData", "Send data", multiline: true);
			}
			BuildSep();
			BuildCombo(node, "lineEnding", "Line ending", new string[4] { "None", "LF", "CR", "CRLF" });
			BuildToggleField(node, "readResponse", "Read response");
			BuildQuickField(node, "readTimeoutMs", "Read timeout", new string[4] { "500", "1000", "2000", "5000" }, "ms");
			BuildField(node, "outputVariable", "Output variable");
			BuildToggleField(node, "showProgressPopup", "Show progress popup");
			break;
		}
		case StepType.TcpCommunication:
		{
			BuildField(node, "connectionName", "Connection name");
			BuildCombo(node, "protocol", "Protocol", new string[1] { "Raw" });
			BuildCombo(node, "operation", "Operation", new string[5] { "Connect", "Disconnect", "Send", "Receive", "SendAndReceive" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			object value7;
			string text8 = ((!node.Parameters.TryGetValue("operation", out value7)) ? "Connect" : (value7?.ToString() ?? "Connect"));
			BuildSep();
			if (text8 == "Connect")
			{
				BuildField(node, "host", "Host / IP");
				BuildField(node, "port", "Port");
				BuildQuickField(node, "timeoutMs", "Connect timeout (ms)", new string[4] { "1000", "3000", "5000", "10000" }, "ms");
			}
			bool flag;
			switch (text8)
			{
			case "Send":
			case "Receive":
			case "SendAndReceive":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				BuildField(node, "host", "Host / IP — auto-connect if not connected (empty = require a Connect step)");
				BuildField(node, "port", "Port");
				BuildQuickField(node, "timeoutMs", "Connect timeout (ms)", new string[4] { "1000", "3000", "5000", "10000" }, "ms");
				BuildSep();
			}
			if ((text8 == "Send" || text8 == "SendAndReceive") ? true : false)
			{
				BuildField(node, "data", "Data to send (supports {{variables}})", multiline: true);
				BuildCombo(node, "dataFormat", "Data format", new string[2] { "Text", "Hex" });
				BuildCombo(node, "lineEnding", "Line ending (Text mode)", new string[4] { "None", "LF", "CR", "CRLF" });
			}
			if ((text8 == "Receive" || text8 == "SendAndReceive") ? true : false)
			{
				BuildField(node, "terminator", "Terminator (\\r \\n… — empty = read by idle gap)");
				BuildQuickField(node, "readTimeoutMs", "Read timeout (ms)", new string[4] { "500", "1000", "2000", "5000" }, "ms");
				BuildQuickField(node, "readIdleMs", "Idle gap (ms)", new string[3] { "50", "100", "200" }, "ms");
				BuildCombo(node, "responseFormat", "Response format", new string[2] { "Text", "Hex" });
				BuildField(node, "outputVariable", "Output variable");
			}
			BuildInfo("Connection is kept open by name across steps.\nBest: Connect once → Send/Receive many → Disconnect. Or just fill Host/Port on Send/Receive to auto-connect (only if not already open; reused afterwards — no reconnect).\nProtocol = Raw (Text/Hex) now; MEWTOCOL, MC Protocol, Modbus TCP can be added later.");
			break;
		}
		case StepType.PlcPanasonic:
		{
			BuildCombo(node, "transport", "Transport", new string[2] { "TCP", "Serial" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			if (((!node.Parameters.TryGetValue("transport", out object value)) ? "TCP" : (value?.ToString() ?? "TCP")).Equals("Serial", StringComparison.OrdinalIgnoreCase))
			{
				BuildComPortField(node, "COM Port");
				BuildQuickField(node, "baudRate", "Baud rate", new string[4] { "9600", "19200", "38400", "115200" });
				BuildCombo(node, "parity", "Parity", new string[3] { "Odd", "Even", "None" });
				BuildCombo(node, "dataBits", "Data bits", new string[2] { "8", "7" });
				BuildCombo(node, "stopBits", "Stop bits", new string[2] { "One", "Two" });
			}
			else
			{
				BuildField(node, "host", "PLC IP address");
				BuildQuickField(node, "port", "Port", new string[3] { "9094", "9095", "32769" });
			}
			BuildCombo(node, "operation", "Operation", new string[10] { "ReadWord", "WriteWord", "ReadWordBits", "FillWords", "ReadBit", "WriteBit", "SetBit", "ResetBit", "ToggleBit", "RawCommand" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			object value2;
			string text = ((!node.Parameters.TryGetValue("operation", out value2)) ? "ReadWord" : (value2?.ToString() ?? "ReadWord"));
			BuildSep();
			if (text == "RawCommand")
			{
				BuildField(node, "command", "MEWTOCOL command — you type it (station & BCC added automatically)", multiline: true);
				BuildField(node, "outputVariable", "Store raw response (default: plcRawResponse)");
				BuildInfo("Type the command body after the station, e.g.\n  #RCSX0000   (read contact X0)\n  #RDD0010000100   (read DT100)\n  #RT   (read PLC status)\nThe app adds %station + BCC + CR. Full raw reply → {{plcRawResponse}}.");
				break;
			}
			StepNodeViewModel node2 = node;
			bool flag;
			switch (text)
			{
			case "ReadBit":
			case "WriteBit":
			case "SetBit":
			case "ResetBit":
			case "ToggleBit":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			BuildField(node2, "device", flag ? "Bit device (e.g. R10, X1A, Y0, L5)" : "Word device (e.g. DT100, LD10, FL0)");
			switch (text)
			{
			case "WriteWord":
				BuildCombo(node, "wordFormat", "Value format", new string[4] { "Unsigned16", "Signed16", "Int32", "Hex" });
				BuildField(node, "value", "Value(s) to write — comma-separated (supports {{variables}})");
				break;
			case "FillWords":
				BuildCombo(node, "wordFormat", "Value format", new string[3] { "Unsigned16", "Signed16", "Hex" });
				BuildField(node, "count", "Number of words to fill (default 1)");
				BuildField(node, "value", "Fill value written to every word in the range");
				BuildInfo("Writes the same value to DT[start]…DT[start+count-1] in one command (init/clear a block).");
				break;
			case "ReadWordBits":
				BuildField(node, "outputVariable", "Output variable — the word value (default: plcValue)");
				BuildInfo("Reads one word and splits it into 16 bits:\n  {{plcBit0}} … {{plcBit15}} = true/false\n  {{plcValue}} = the word value\nUse each bit as a status flag with If.");
				break;
			case "ReadBit":
				BuildField(node, "outputVariable", "Output variable (default: plcValue)");
				BuildInfo("Reads one contact → true/false.\nUse with If: {{plcValue}} == 'true'.");
				break;
			case "WriteBit":
				BuildField(node, "value", "Bit value: 0/1 or true/false");
				break;
			case "SetBit":
				BuildInfo("Turns the contact ON (SET).");
				break;
			case "ResetBit":
				BuildInfo("Turns the contact OFF (RESET).");
				break;
			case "ToggleBit":
				BuildField(node, "outputVariable", "Output variable — new state after toggle (default: plcValue)");
				BuildInfo("Reads the contact then writes the opposite state.\n{{plcValue}} = true/false (new state).");
				break;
			default:
				BuildCombo(node, "wordFormat", "Value format", new string[4] { "Unsigned16", "Signed16", "Int32", "Hex" });
				BuildField(node, "count", "Number of words (default 1)");
				BuildField(node, "outputVariable", "Output variable (default: plcValue)");
				BuildInfo("Result: single value or comma-joined list.\n{{plcValuesJson}} = JSON array.\nInt32 combines each pair of words (low word first).");
				break;
			}
			BuildSep();
			BuildField(node, "station", "Station no (default 1)");
			BuildQuickField(node, "timeoutMs", "Timeout (ms)", new string[3] { "1000", "3000", "5000" }, "ms");
			BuildInfo("MEWTOCOL-COM for Panasonic FP PLC, over Serial or Ethernet (TCP).\nWord devices: DT/LD/FL (decimal address). Bit: X/Y/R/L — last hex digit = bit, rest = word (R10 = word 1 bit 0).\nSerial default for FP: 9600, Odd parity, 8 data, 1 stop.\nTo poll: wrap Read + If in a Loop, exit with Break.");
			break;
		}
		case StepType.HttpRequest:
			BuildHttpRequestForm(node);
			break;
		case StepType.ParseApiResponse:
		{
			BuildField(node, "input", "Data to parse (default {{responseBody}})", multiline: true);
			BuildField(node, "outputVariable", "Variable to store the result");
			parseModeCombo = BuildCombo(node, "parseMode", "Parse mode", new string[6] { "AutoExtract", "Python", "JsonPaths", "FieldNames", "Regex", "RawResponse" });
			int count = ParamsPanel.Children.Count;
			BuildField(node, "jsonPaths", "Fallback JSON Paths — one path per line", multiline: true);
			AddHint("Tried top to bottom; the first path found is used.");
			jsonPathPanel = MovePropertyControlsToPanel(count);
			int count2 = ParamsPanel.Children.Count;
			BuildField(node, "fieldNames", "Preferred field names — comma separated");
			AddHint("Example: text, answer, message, content, result");
			fieldNamePanel = MovePropertyControlsToPanel(count2);
			int count3 = ParamsPanel.Children.Count;
			BuildField(node, "regexPattern", "Regex pattern", multiline: true);
			BuildField(node, "regexGroup", "Result group to take (0 = whole match)");
			regexPanel = MovePropertyControlsToPanel(count3);
			EnsureParam(node, "pythonCode", "# input_text = raw response\n# data = JSON parsed into dict/list\n# Assign the final result to the variable result\nresult = data[\"outputs\"][0][\"outputs\"][0][\"results\"][\"message\"][\"text\"]");
			EnsureParam(node, "pythonExecutable", "python");
			EnsureParam(node, "pythonTimeoutSeconds", "30");
			int count4 = ParamsPanel.Children.Count;
			BuildField(node, "pythonCode", "Python code — assign the final result to 'result'", multiline: true);
			BuildField(node, "pythonExecutable", "Python command or path");
			BuildField(node, "pythonTimeoutSeconds", "Python timeout (seconds)");
			AddHint("input_text and data are available. The machine must have Python 3 installed.");
			pythonPanel = MovePropertyControlsToPanel(count4);
			parseModeCombo.SelectionChanged += delegate
			{
				UpdateParseModePanels();
			};
			UpdateParseModePanels();
			BuildInfo("AutoExtract: easiest, automatically finds the final content.\nPython: edit the sample code and assign the data you want to result.\nJsonPaths: most precise, supports multiple fallback paths.\nFieldNames: finds a field anywhere in the JSON.\nRegex: for JSON, XML or non-fixed text.\nRawResponse: keeps the entire input as is.");
			System.Windows.Controls.TextBox sampleResponse = new System.Windows.Controls.TextBox
			{
				AcceptsReturn = true,
				TextWrapping = TextWrapping.Wrap,
				Foreground = System.Windows.Media.Brushes.White,
				CaretBrush = System.Windows.Media.Brushes.White,
				Background = Brush("#0D1117"),
				MinLines = 4,
				MaxLines = 10,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
				ToolTip = "Paste a sample responseBody here"
			};
			System.Windows.Controls.TextBox testResult = new System.Windows.Controls.TextBox
			{
				IsReadOnly = true,
				AcceptsReturn = true,
				TextWrapping = TextWrapping.Wrap,
				Foreground = System.Windows.Media.Brushes.White,
				CaretBrush = System.Windows.Media.Brushes.White,
				Background = Brush("#0D1117"),
				MaxHeight = 180.0,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
			};
			System.Windows.Controls.Button testParseButton = MakeButton("Test Parse", "#1E4E91", "#2196F3");
			testParseButton.Click += async delegate
			{
				int result;
				int regexGroup = ((!int.TryParse(node.Parameters["regexGroup"]?.ToString(), out result)) ? 1 : result);
				string text14 = node.Parameters["parseMode"]?.ToString() ?? "AutoExtract";
				if (text14 == "Python")
				{
					testParseButton.IsEnabled = false;
					try
					{
						int result2;
						(bool, string, string) tuple = await PythonResponseParser.ExecuteAsync(sampleResponse.Text, node.Parameters["pythonCode"]?.ToString() ?? "", node.Parameters["pythonExecutable"]?.ToString() ?? "python", int.TryParse(node.Parameters["pythonTimeoutSeconds"]?.ToString(), out result2) ? result2 : 30);
						testResult.Text = (tuple.Item1 ? tuple.Item2 : ("Error: " + tuple.Item3));
						return;
					}
					finally
					{
						testParseButton.IsEnabled = true;
					}
				}
				string result3;
				string error;
				bool flag3 = ApiResponseParser.TryParse(sampleResponse.Text, text14, node.Parameters["jsonPaths"]?.ToString() ?? "", node.Parameters["fieldNames"]?.ToString() ?? "", node.Parameters["regexPattern"]?.ToString() ?? "", regexGroup, out result3, out error);
				testResult.Text = (flag3 ? result3 : ("Error: " + error));
			};
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(8.0)
			};
			stackPanel.Children.Add(new TextBlock
			{
				Text = "Paste sample response",
				Foreground = System.Windows.Media.Brushes.White,
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			});
			stackPanel.Children.Add(sampleResponse);
			stackPanel.Children.Add(testParseButton);
			stackPanel.Children.Add(testResult);
			ParamsPanel.Children.Add(new Expander
			{
				Header = new TextBlock
				{
					Text = "Test Parse before running",
					Foreground = System.Windows.Media.Brushes.White
				},
				IsExpanded = false,
				Content = stackPanel,
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
			});
			break;
		}
		case StepType.RunCommand:
			BuildRunCommandForm(node);
			break;
		case StepType.RunScript:
			BuildRunScriptForm(node);
			break;
		case StepType.CallJob:
			BuildCallJobForm(node);
			break;
		case StepType.OpenEdge:
			BuildOpenEdgeForm(node);
			break;
		case StepType.MinimizeEdge:
			BuildInfo("Minimizes all open Edge windows to the taskbar.\nDoes not kill the process — Edge keeps running in the background.");
			break;
		default:
			BuildGenericParams(node);
			break;
		}
		BuildSep();
		BuildCommonSettings(node);
		InsertHelpButton(node.StepType);
		InsertScreenshotPreview(node);
		void UpdateDetectionBadge(string input)
		{
			string text14 = (input ?? "").Trim();
			if (string.IsNullOrWhiteSpace(text14))
			{
				detectBadge.Background = Brush("#1E293B");
				detectText.Foreground = Brush("#94A3B8");
				detectText.Text = "⚡ Mặc định: Đọc nội dung từ file trigger.json";
			}
			else if (text14.Contains("Table", StringComparison.OrdinalIgnoreCase) || text14.Contains("\t") || (text14.StartsWith("{") && text14.Contains("\"columns\"")))
			{
				detectBadge.Background = Brush("#064E3B");
				detectText.Foreground = Brush("#34D399");
				detectText.Text = "\ud83d\udcca Nhận diện: Table Data (Tự động định dạng Bảng HTML & Excel, không dùng trigger.json)";
			}
			else
			{
				detectBadge.Background = Brush("#3B2806");
				detectText.Foreground = Brush("#FBBF24");
				detectText.Text = "\ud83d\udcac Nhận diện: Text Message (Tự động gửi Văn bản / Chat, không dùng trigger.json)";
			}
		}
		void UpdateParseModePanels()
		{
			string text14 = parseModeCombo.SelectedItem?.ToString();
			jsonPathPanel.Visibility = ((!(text14 == "JsonPaths")) ? Visibility.Collapsed : Visibility.Visible);
			fieldNamePanel.Visibility = ((!(text14 == "FieldNames")) ? Visibility.Collapsed : Visibility.Visible);
			regexPanel.Visibility = ((!(text14 == "Regex")) ? Visibility.Collapsed : Visibility.Visible);
			pythonPanel.Visibility = ((!(text14 == "Python")) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private void BuildTargetForm(StepNodeViewModel node)
	{
		BuildCombo(node, "selectorType", "Element search method", new string[3] { "Coordinate", "UIAutomation", "CssSelector" });
		AddLabel("Coordinates (X / Y)");
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(8.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		EnsureParam(node, "x", "0");
		EnsureParam(node, "y", "0");
		TrackHelpField("x", "X coordinate");
		TrackHelpField("y", "Y coordinate");
		System.Windows.Controls.TextBox element = MakeTextBox(node, "x");
		System.Windows.Controls.TextBox element2 = MakeTextBox(node, "y");
		Grid.SetColumn(element, 0);
		Grid.SetColumn(element2, 2);
		grid.Children.Add(element);
		grid.Children.Add(element2);
		ParamsPanel.Children.Add(grid);
		System.Windows.Controls.Button button = MakeButton("Teach", "#1E4E91", "#2196F3");
		if (node.StepType == StepType.ClickContinues)
		{
			button.Click += async delegate
			{
				await TeachClickContinuesAsync(node);
			};
		}
		else
		{
			button.Click += async delegate
			{
				await TeachTargetAsync(node);
			};
		}
		ParamsPanel.Children.Add(button);
		BuildSep();
		AddLabel("UIAutomation (fill in when using UIAutomation mode)");
		BuildField(node, "automationId", "AutomationId");
		BuildField(node, "elementName", "Element Name");
		BuildField(node, "controlType", "ControlType");
		BuildField(node, "className", "ClassName");
		BuildField(node, "processId", "Process ID (optional)");
		BuildField(node, "windowTitle", "Window title (partial match, optional)");
		BuildField(node, "frameworkId", "Framework ID (optional)");
	}

	private void BuildUiControlTargetForm(StepNodeViewModel node)
	{
		BuildCombo(node, "selectorType", "Search method", new string[1] { "UIAutomation" });
		System.Windows.Controls.Button button = MakeButton("Teach", "#1E4E91", "#2196F3");
		button.Click += async delegate
		{
			await TeachTargetAsync(node);
		};
		ParamsPanel.Children.Add(button);
		BuildField(node, "automationId", "AutomationId");
		BuildField(node, "elementName", "Element Name");
		BuildField(node, "controlType", "ControlType");
		BuildField(node, "className", "ClassName");
	}

	private void BuildImageCaptureForm(StepNodeViewModel node)
	{
		EnsureParam(node, "imageData", "");
		TrackHelpField("imageData", "Template image");
		object value;
		string text = ((!node.Parameters.TryGetValue("imageData", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string text2 = ((!node.Parameters.TryGetValue("lastCapturedImage", out value2)) ? "" : (value2?.ToString() ?? ""));
		object value3;
		string text3 = ((!node.Parameters.TryGetValue("lastMatchScore", out value3)) ? "" : (value3?.ToString() ?? ""));
		object value4;
		bool flag = string.Equals((!node.Parameters.TryGetValue("lastMatchStatus", out value4)) ? "" : (value4?.ToString() ?? ""), "True", StringComparison.OrdinalIgnoreCase);
		TextBlock element = new TextBlock
		{
			Text = "\ud83d\uddbc\ufe0f " + Loc.T("SO SÁNH ẢNH MẪU & THỰC TẾ", "TEMPLATE & RUNTIME COMPARISON", "템플릿 및 런타임 비교"),
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#38BDF8"),
			Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
		};
		ParamsPanel.Children.Add(element);
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(8.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		Border border = new Border
		{
			Background = Brush("#161F2E"),
			BorderBrush = Brush("#3B82F6"),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(6.0)
		};
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = "\ud83d\udcf7 " + Loc.T("Ảnh Mẫu (Teach)", "Template", "템플릿"),
			FontSize = 10.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Brush("#93C5FD"),
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		});
		if (!string.IsNullOrEmpty(text))
		{
			try
			{
				byte[] buffer = Convert.FromBase64String(text);
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.StreamSource = new MemoryStream(buffer);
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.EndInit();
				System.Windows.Controls.Image element2 = new System.Windows.Controls.Image
				{
					Source = bitmapImage,
					MaxHeight = 85.0,
					Stretch = Stretch.Uniform,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center
				};
				stackPanel.Children.Add(element2);
				stackPanel.Children.Add(new TextBlock
				{
					Text = $"{bitmapImage.PixelWidth}×{bitmapImage.PixelHeight} px",
					FontSize = 9.5,
					Foreground = Brush("#64748B"),
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
					Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
				});
			}
			catch
			{
			}
		}
		else
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = Loc.T("(Chưa có ảnh mẫu)", "(No template)", "(템플릿 없음)"),
				FontSize = 9.5,
				FontStyle = FontStyles.Italic,
				Foreground = Brush("#64748B"),
				TextAlignment = TextAlignment.Center,
				Margin = new Thickness(0.0, 15.0, 0.0, 15.0)
			});
		}
		border.Child = stackPanel;
		Grid.SetColumn(border, 0);
		grid.Children.Add(border);
		Border border2 = new Border
		{
			Background = Brush("#161F2E"),
			BorderBrush = (string.IsNullOrEmpty(text2) ? Brush("#475569") : (flag ? Brush("#10B981") : Brush("#EF4444"))),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(6.0)
		};
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "\ud83d\udd0d " + Loc.T("Lần chạy (Runtime)", "Runtime", "런타임"),
			FontSize = 10.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = (string.IsNullOrEmpty(text2) ? Brush("#94A3B8") : (flag ? Brush("#6EE7B7") : Brush("#FCA5A5"))),
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		});
		if (!string.IsNullOrEmpty(text2))
		{
			try
			{
				byte[] buffer2 = Convert.FromBase64String(text2);
				BitmapImage bitmapImage2 = new BitmapImage();
				bitmapImage2.BeginInit();
				bitmapImage2.StreamSource = new MemoryStream(buffer2);
				bitmapImage2.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage2.EndInit();
				System.Windows.Controls.Image element3 = new System.Windows.Controls.Image
				{
					Source = bitmapImage2,
					MaxHeight = 85.0,
					Stretch = Stretch.Uniform,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center
				};
				stackPanel2.Children.Add(element3);
				TextBlock element4 = new TextBlock
				{
					Text = text3 + " " + (flag ? "✓" : "✗"),
					FontSize = 10.0,
					FontWeight = FontWeights.Bold,
					Foreground = (flag ? Brush("#10B981") : Brush("#EF4444")),
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
					Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
				};
				stackPanel2.Children.Add(element4);
			}
			catch
			{
			}
		}
		else
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = Loc.T("(Chưa có ảnh đọc được)\nBấm Thử & So sánh", "(No runtime image)\nClick Test & Compare", "(런타임 이미지 없음)"),
				FontSize = 9.5,
				FontStyle = FontStyles.Italic,
				Foreground = Brush("#64748B"),
				TextAlignment = TextAlignment.Center,
				Margin = new Thickness(0.0, 10.0, 0.0, 10.0)
			});
		}
		border2.Child = stackPanel2;
		Grid.SetColumn(border2, 2);
		grid.Children.Add(border2);
		ParamsPanel.Children.Add(grid);
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83c\udfaf Teach",
			Height = 28.0,
			Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
			Background = Brush("#1E4E91"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 0.0, 3.0, 0.0),
			ToolTip = Loc.T("Kéo chọn vùng ảnh mẫu mới từ màn hình", "Capture new template image from screen", "화면에서 새 템플릿 이미지 캡처")
		};
		button.Click += async delegate
		{
			await TeachImageTargetAsync(node);
		};
		uniformGrid.Children.Add(button);
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "⚡ " + Loc.T("Thử ngay", "Test Now", "즉시 테스트"),
			Height = 28.0,
			Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
			Background = Brush("#0D9488"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(2.0, 0.0, 2.0, 0.0),
			ToolTip = Loc.T("Quét và so sánh ngay với màn hình hiện tại", "Scan and compare immediately with current screen", "현재 화면과 즉시 스캔 및 비교")
		};
		button2.Click += async delegate
		{
			await TestAndCompareImageAsync(node);
		};
		uniformGrid.Children.Add(button2);
		System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udd0d " + Loc.T("So sánh", "Compare", "비교"),
			Height = 28.0,
			Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
			Background = Brush("#334155"),
			Foreground = Brush("#F1F5F9"),
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(3.0, 0.0, 0.0, 0.0),
			ToolTip = Loc.T("Mở cửa sổ so sánh chi tiết và phóng to", "Open detailed side-by-side comparison window", "상세 비교 창 열기")
		};
		button3.Click += delegate
		{
			new ImageComparisonWindow(node, delegate
			{
				UpdatePropertiesPanel(node);
			}, Window.GetWindow(this)).ShowDialog();
		};
		uniformGrid.Children.Add(button3);
		ParamsPanel.Children.Add(uniformGrid);
		if (!string.IsNullOrEmpty(text2))
		{
			Border border3 = new Border
			{
				Background = Brush("#161F2E"),
				BorderBrush = Brush("#334155"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(10.0, 6.0, 10.0, 6.0),
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
			};
			DockPanel dockPanel = new DockPanel();
			TextBlock element5 = new TextBlock
			{
				Text = "\ud83d\udccc {{lastCapturedImage}}",
				Foreground = Brush("#38BDF8"),
				FontFamily = new System.Windows.Media.FontFamily("Consolas"),
				FontSize = 11.5,
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center
			};
			DockPanel.SetDock(element5, Dock.Left);
			dockPanel.Children.Add(element5);
			System.Windows.Controls.Button quickCopyBtn = new System.Windows.Controls.Button
			{
				Content = "\ud83d\udccb " + Loc.T("Sao chép biến", "Copy Variable", "변수 복사"),
				Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
				Background = Brush("#1E293B"),
				BorderBrush = Brush("#38BDF8"),
				BorderThickness = new Thickness(1.0),
				Foreground = Brush("#38BDF8"),
				FontSize = 10.5,
				Cursor = System.Windows.Input.Cursors.Hand
			};
			quickCopyBtn.Click += delegate
			{
				ClipboardHelper.SetText("{{lastCapturedImage}}");
				quickCopyBtn.Content = "✓ " + Loc.T("Đã chép!", "Copied!", "복사됨!");
				quickCopyBtn.Foreground = Brush("#10B981");
				quickCopyBtn.BorderBrush = Brush("#10B981");
				DispatcherTimer t = new DispatcherTimer
				{
					Interval = TimeSpan.FromMilliseconds(1500.0)
				};
				t.Tick += delegate
				{
					t.Stop();
					quickCopyBtn.Content = "\ud83d\udccb " + Loc.T("Sao chép biến", "Copy Variable", "변수 복사");
					quickCopyBtn.Foreground = Brush("#38BDF8");
					quickCopyBtn.BorderBrush = Brush("#38BDF8");
				};
				t.Start();
			};
			DockPanel.SetDock(quickCopyBtn, Dock.Right);
			dockPanel.Children.Add(quickCopyBtn);
			border3.Child = dockPanel;
			ParamsPanel.Children.Add(border3);
		}
		BuildSep();
	}

	private void BuildMultiDataViewer(StepNodeViewModel node)
	{
		object value;
		string itemsJson = ((!node.Parameters.TryGetValue("multiDataItems", out value)) ? "[]" : (value?.ToString() ?? "[]"));
		List<MultiDataItem> items = new List<MultiDataItem>();
		try
		{
			items = JsonSerializer.Deserialize<List<MultiDataItem>>(itemsJson, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? new List<MultiDataItem>();
		}
		catch
		{
		}
		MultiDataItem multiDataItem = items.FirstOrDefault((MultiDataItem i) => !string.IsNullOrEmpty(i.ImageData));
		if (multiDataItem != null && string.IsNullOrEmpty(node.Parameters.GetValueOrDefault("screenshotData")?.ToString()))
		{
			node.Parameters["screenshotData"] = multiDataItem.ImageData;
		}
		Border border = new Border
		{
			Background = Brush("#1E293B"),
			BorderBrush = Brush("#3B82F6"),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(12.0, 10.0, 12.0, 10.0),
			Margin = new Thickness(0.0, 6.0, 0.0, 10.0)
		};
		StackPanel stackPanel = new StackPanel();
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = false,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		dockPanel.Children.Add(new TextBlock
		{
			Text = $"\ud83d\udce6 MultiData Targets ({items.Count} items)",
			FontSize = 13.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#00E5FF"),
			VerticalAlignment = VerticalAlignment.Center
		});
		stackPanel.Children.Add(dockPanel);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udcbe Export All Region Images to Folder",
			Height = 28.0,
			Padding = new Thickness(12.0, 2.0, 12.0, 2.0),
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Background = Brush("#059669"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
			ToolTip = "Export all region teaching images as PNG files to a folder on your computer"
		};
		button.Click += delegate
		{
			OpenFolderDialog folderBrowserDialog = new OpenFolderDialog
			{
				Title = "Select folder to save Region images"
			};
			if (folderBrowserDialog.ShowDialog() == true)
			{
				int num2 = 0;
				for (int i = 0; i < items.Count; i++)
				{
					MultiDataItem multiDataItem2 = items[i];
					if (!string.IsNullOrEmpty(multiDataItem2.ImageData))
					{
						try
						{
							byte[] bytes = Convert.FromBase64String(multiDataItem2.ImageData);
							string text = string.Join("_", ((!string.IsNullOrWhiteSpace(multiDataItem2.Name)) ? multiDataItem2.Name : $"Item_{i + 1}").Split(System.IO.Path.GetInvalidFileNameChars()));
							File.WriteAllBytes(System.IO.Path.Combine(folderBrowserDialog.FolderName, text + ".png"), bytes);
							num2++;
						}
						catch
						{
						}
					}
				}
				System.Windows.MessageBox.Show($"Saved {num2} region image(s) to:\n{folderBrowserDialog.FolderName}", "Export Images", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
		};
		stackPanel.Children.Add(button);
		string stepPrefix = MultiDataItem.CleanPrefix(node.Name);
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(4.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(4.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(4.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		System.Windows.Controls.Button button2 = CreateToolbarBtn("\ud83c\udfaf Element", "Pick a UI Element to add as a new Card");
		button2.Click += async delegate
		{
			Window mainWindow = System.Windows.Application.Current.MainWindow;
			WindowState prevState = mainWindow.WindowState;
			mainWindow.WindowState = WindowState.Minimized;
			await Task.Delay(300);
			try
			{
				ElementSpyCapture obj3 = new ElementSpyCapture
				{
					LiveHighlight = true
				};
				obj3.ShowDialog();
				CapturedTarget result = obj3.Result;
				if (result != null)
				{
					string text = MultiDataItem.GenerateCardId(items, isTable: false, isImage: false, isText: true);
					string text2 = MultiDataItem.FormatVariable(stepPrefix, text);
					string path = ((!string.IsNullOrEmpty(result.AutomationId)) ? $"UIA: AutomationId=\"{result.AutomationId}\" | Class=\"{result.ClassName}\"" : ((!string.IsNullOrEmpty(result.ElementName)) ? $"UIA: Name=\"{result.ElementName}\" | Class=\"{result.ClassName}\"" : $"Coord: X={result.BoundingRect.X}, Y={result.BoundingRect.Y}, W={result.BoundingRect.Width}, H={result.BoundingRect.Height}"));
					items.Add(new MultiDataItem
					{
						Name = ((!string.IsNullOrWhiteSpace(result.ElementName)) ? result.ElementName : ("Element_" + text)),
						SourceType = "Element",
						CardId = text,
						Path = path,
						X = result.BoundingRect.X,
						Y = result.BoundingRect.Y,
						Width = result.BoundingRect.Width,
						Height = result.BoundingRect.Height,
						AutomationId = (result.AutomationId ?? ""),
						ControlType = (result.ControlType ?? ""),
						ClassName = (result.ClassName ?? ""),
						OutputVariable = text2,
						PathText = "Outputs/" + text2 + ".txt",
						PathFile = "Outputs/" + text2 + ".txt",
						ConvertText = true
					});
					node.Parameters["multiDataItems"] = JsonSerializer.Serialize(items, new JsonSerializerOptions
					{
						WriteIndented = true
					});
					if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
					{
						workflowEditorViewModel.IsDirty = true;
					}
					UpdatePropertiesPanel(node);
				}
			}
			finally
			{
				mainWindow.WindowState = prevState;
				mainWindow.Activate();
			}
		};
		Grid.SetColumn(button2, 0);
		grid.Children.Add(button2);
		System.Windows.Controls.Button button3 = CreateToolbarBtn("\ud83d\udcd0 Region", "Draw a Region on screen to add as a new Card");
		button3.Click += async delegate
		{
			Window mainWindow = System.Windows.Application.Current.MainWindow;
			WindowState prevState = mainWindow.WindowState;
			mainWindow.WindowState = WindowState.Minimized;
			await Task.Delay(300);
			try
			{
				TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay
				{
					Owner = null,
					RegionSelectMode = true,
					DragInstructionText = "Drag mouse to select region for new Card"
				};
				if (targetCaptureOverlay.ShowDialog() == true && targetCaptureOverlay.Result != null)
				{
					CapturedTarget result = targetCaptureOverlay.Result;
					int x = result.X;
					int y = result.Y;
					int width = result.Width;
					int height = result.Height;
					bool flag2 = false;
					try
					{
						UiaGridTableReadResult uiaGridTableReadResult = UiaGridTableReader.Read(x, y, width, height);
						if (uiaGridTableReadResult.IsSuccess && uiaGridTableReadResult.Rows.Count > 0)
						{
							flag2 = true;
						}
					}
					catch
					{
					}
					string text = MultiDataItem.GenerateCardId(items, flag2, isImage: false, !flag2);
					string text2 = MultiDataItem.FormatVariable(stepPrefix, text);
					MultiDataItem multiDataItem2 = new MultiDataItem
					{
						Name = "Region_" + text,
						SourceType = "Region",
						CardId = text,
						Path = $"Region: X={x}, Y={y}, W={width}, H={height}",
						X = x,
						Y = y,
						Width = width,
						Height = height,
						ImageData = (result.ImageData ?? ""),
						OutputVariable = text2,
						ConvertText = !flag2,
						ConvertImage = false,
						ConvertDataTable = flag2,
						ConvertFormat = (flag2 ? "DataTable" : "Text"),
						PathImage = "Outputs/" + stepPrefix + "_Image1.png",
						PathText = "Outputs/" + stepPrefix + "_Text1.txt",
						PathTable = "Outputs/" + stepPrefix + "_Table1.xlsx",
						PathFile = (flag2 ? ("Outputs/" + text2 + ".xlsx") : ("Outputs/" + text2 + ".txt"))
					};
					if (flag2)
					{
						multiDataItem2.PathTable = "Outputs/" + text2 + ".xlsx";
					}
					else
					{
						multiDataItem2.PathText = "Outputs/" + text2 + ".txt";
					}
					items.Add(multiDataItem2);
					node.Parameters["multiDataItems"] = JsonSerializer.Serialize(items, new JsonSerializerOptions
					{
						WriteIndented = true
					});
					if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
					{
						workflowEditorViewModel.IsDirty = true;
					}
					UpdatePropertiesPanel(node);
				}
			}
			finally
			{
				mainWindow.WindowState = prevState;
				mainWindow.Activate();
			}
		};
		Grid.SetColumn(button3, 2);
		grid.Children.Add(button3);
		System.Windows.Controls.Button button4 = CreateToolbarBtn("\ud83d\udccb Copy Paths", "Copy all data paths as JSON to clipboard");
		button4.Click += delegate
		{
			ClipboardHelper.SetText(itemsJson);
			System.Windows.MessageBox.Show($"Copied {items.Count} data paths to clipboard!", "MultiData", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		};
		Grid.SetColumn(button4, 4);
		grid.Children.Add(button4);
		System.Windows.Controls.Button button5 = CreateToolbarBtn("\ud83e\uddea Test Read", "Test reading all collected data paths from the active screen");
		button5.Click += delegate
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("=== MULTIDATA PATHS & PREVIEW ===");
			stringBuilder.AppendLine();
			for (int i = 0; i < items.Count; i++)
			{
				MultiDataItem multiDataItem2 = items[i];
				string value2 = ((!string.IsNullOrEmpty(multiDataItem2.ImageData)) ? "Yes (PNG)" : "No");
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 3, stringBuilder2);
				handler.AppendLiteral("[#");
				handler.AppendFormatted(i + 1);
				handler.AppendLiteral("] ");
				handler.AppendFormatted(multiDataItem2.Name);
				handler.AppendLiteral(" (");
				handler.AppendFormatted(multiDataItem2.SourceType);
				handler.AppendLiteral("):");
				stringBuilder3.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder2);
				handler.AppendLiteral("  Path: ");
				handler.AppendFormatted(multiDataItem2.Path);
				stringBuilder4.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder2);
				handler.AppendLiteral("  Variable: ");
				handler.AppendFormatted(multiDataItem2.OutputVariable);
				stringBuilder5.AppendLine(ref handler);
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(9, 1, stringBuilder2);
				handler.AppendLiteral("  Image: ");
				handler.AppendFormatted(value2);
				stringBuilder6.AppendLine(ref handler);
				stringBuilder.AppendLine();
			}
			System.Windows.MessageBox.Show(stringBuilder.ToString(), "MultiData Test", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		};
		Grid.SetColumn(button5, 6);
		grid.Children.Add(button5);
		stackPanel.Children.Add(grid);
		for (int num = 0; num < items.Count; num++)
		{
			int idx = num;
			MultiDataItem item = items[idx];
			bool flag = item.SourceType == "Element";
			item.EnsureCardIdentity(stepPrefix, items, idx + 1);
			Border border2 = new Border
			{
				Background = Brush("#141D2E"),
				BorderBrush = Brush(flag ? "#3B82F6" : "#8B5CF6"),
				BorderThickness = new Thickness(1.5),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 9.0)
			};
			StackPanel stackPanel2 = new StackPanel();
			DockPanel dockPanel2 = new DockPanel
			{
				LastChildFill = false,
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			};
			Border border3 = new Border
			{
				MinWidth = 68.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(4.0),
				Background = Brush(flag ? "#1D4ED8" : "#6D28D9"),
				BorderBrush = Brush(flag ? "#60A5FA" : "#C084FC"),
				BorderThickness = new Thickness(1.5),
				Padding = new Thickness(6.0, 0.0, 6.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			};
			border3.Child = new TextBlock
			{
				Text = $"#{idx + 1} {item.SourceType}",
				Foreground = System.Windows.Media.Brushes.White,
				FontSize = 9.5,
				FontWeight = FontWeights.Bold,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			dockPanel2.Children.Add(border3);
			if (!string.IsNullOrEmpty(item.ImageData))
			{
				try
				{
					byte[] buffer = Convert.FromBase64String(item.ImageData);
					BitmapImage bi = new BitmapImage();
					bi.BeginInit();
					bi.StreamSource = new MemoryStream(buffer);
					bi.CacheOption = BitmapCacheOption.OnLoad;
					bi.EndInit();
					bi.Freeze();
					Border border4 = new Border
					{
						BorderBrush = Brush(flag ? "#3B82F6" : "#A855F7"),
						BorderThickness = new Thickness(1.0),
						CornerRadius = new CornerRadius(3.0),
						Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
						VerticalAlignment = VerticalAlignment.Center,
						Cursor = System.Windows.Input.Cursors.Hand,
						ToolTip = "Click to view full screenshot"
					};
					System.Windows.Controls.Image child = new System.Windows.Controls.Image
					{
						Source = bi,
						Width = 36.0,
						Height = 20.0,
						Stretch = Stretch.UniformToFill
					};
					border4.Child = child;
					border4.MouseLeftButtonDown += delegate
					{
						Window window = new Window();
						window.Title = item.Name + " - Screenshot";
						window.Width = Math.Min(800, bi.PixelWidth + 40);
						window.Height = Math.Min(600, bi.PixelHeight + 60);
						window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
						window.Background = Brush("#25355B");
						window.Content = new System.Windows.Controls.Image
						{
							Source = bi,
							Margin = new Thickness(12.0)
						};
						window.ShowDialog();
					};
					dockPanel2.Children.Add(border4);
				}
				catch
				{
				}
			}
			TextBlock element = new TextBlock
			{
				Text = item.Name,
				Foreground = Brush("#F1F5F9"),
				FontWeight = FontWeights.Bold,
				FontSize = 12.0,
				VerticalAlignment = VerticalAlignment.Center
			};
			dockPanel2.Children.Add(element);
			if (idx > 0)
			{
				System.Windows.Controls.Button button6 = new System.Windows.Controls.Button
				{
					Content = new PackIcon
					{
						Kind = PackIconKind.ArrowUp,
						Width = 13.0,
						Height = 13.0,
						Foreground = Brush("#CBD5E1"),
						VerticalAlignment = VerticalAlignment.Center,
						HorizontalAlignment = System.Windows.HorizontalAlignment.Center
					},
					Width = 24.0,
					Height = 22.0,
					Padding = new Thickness(0.0),
					Background = Brush("#334155"),
					BorderThickness = new Thickness(0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					Margin = new Thickness(0.0, 0.0, 3.0, 0.0),
					ToolTip = "Move Card Up"
				};
				button6.Click += delegate
				{
					items.RemoveAt(idx);
					items.Insert(idx - 1, item);
					SaveNode();
					UpdatePropertiesPanel(node);
				};
				DockPanel.SetDock(button6, Dock.Right);
				dockPanel2.Children.Add(button6);
			}
			if (idx < items.Count - 1)
			{
				System.Windows.Controls.Button button7 = new System.Windows.Controls.Button
				{
					Content = new PackIcon
					{
						Kind = PackIconKind.ArrowDown,
						Width = 13.0,
						Height = 13.0,
						Foreground = Brush("#CBD5E1"),
						VerticalAlignment = VerticalAlignment.Center,
						HorizontalAlignment = System.Windows.HorizontalAlignment.Center
					},
					Width = 24.0,
					Height = 22.0,
					Padding = new Thickness(0.0),
					Background = Brush("#334155"),
					BorderThickness = new Thickness(0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					Margin = new Thickness(0.0, 0.0, 3.0, 0.0),
					ToolTip = "Move Card Down"
				};
				button7.Click += delegate
				{
					items.RemoveAt(idx);
					items.Insert(idx + 1, item);
					SaveNode();
					UpdatePropertiesPanel(node);
				};
				DockPanel.SetDock(button7, Dock.Right);
				dockPanel2.Children.Add(button7);
			}
			System.Windows.Controls.Button button8 = new System.Windows.Controls.Button
			{
				Content = new PackIcon
				{
					Kind = PackIconKind.DeleteOutline,
					Width = 14.0,
					Height = 14.0,
					Foreground = Brush("#FCA5A5"),
					VerticalAlignment = VerticalAlignment.Center,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center
				},
				Width = 24.0,
				Height = 22.0,
				Padding = new Thickness(0.0),
				Background = Brush("#7F1D1D"),
				BorderThickness = new Thickness(0.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				Margin = new Thickness(3.0, 0.0, 0.0, 0.0),
				ToolTip = "Delete Card"
			};
			button8.Click += delegate
			{
				items.RemoveAt(idx);
				SaveNode();
				UpdatePropertiesPanel(node);
			};
			DockPanel.SetDock(button8, Dock.Right);
			dockPanel2.Children.Add(button8);
			stackPanel2.Children.Add(dockPanel2);
			System.Windows.Controls.CheckBox chkImg;
			System.Windows.Controls.CheckBox chkTxt;
			System.Windows.Controls.CheckBox chkTbl;
			DockPanel imgPathRow;
			DockPanel txtPathRow;
			DockPanel tblPathRow;
			WrapPanel badgeWrap;
			if (item.SourceType == "Element")
			{
				string textVariableName = item.GetTextVariableName(stepPrefix);
				if (string.IsNullOrWhiteSpace(item.PathText))
				{
					item.PathText = ((!string.IsNullOrWhiteSpace(item.PathFile)) ? item.PathFile : ("Outputs/" + textVariableName + ".txt"));
				}
				DockPanel element2 = CreatePathRow("TextPath:", item.PathText, delegate(string p)
				{
					item.PathText = p;
					item.PathFile = p;
				}, "Text Files (*.txt)|*.txt|All Files (*.*)|*.*");
				stackPanel2.Children.Add(element2);
				WrapPanel wrapPanel = new WrapPanel
				{
					Margin = new Thickness(0.0, 2.0, 0.0, 4.0),
					VerticalAlignment = VerticalAlignment.Center
				};
				wrapPanel.Children.Add(new TextBlock
				{
					Text = "Variables:",
					Foreground = Brush("#64748B"),
					FontSize = 9.5,
					FontWeight = FontWeights.SemiBold,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
				});
				wrapPanel.Children.Add(CreateVarBadge("{{" + textVariableName + "}}", "#065F46", "#34D399"));
				stackPanel2.Children.Add(wrapPanel);
			}
			else
			{
				string imageVariableName = item.GetImageVariableName(stepPrefix);
				string textVariableName2 = item.GetTextVariableName(stepPrefix);
				string tableVariableName = item.GetTableVariableName(stepPrefix);
				if (string.IsNullOrWhiteSpace(item.PathImage))
				{
					item.PathImage = "Outputs/" + imageVariableName + ".png";
				}
				if (string.IsNullOrWhiteSpace(item.PathText))
				{
					item.PathText = "Outputs/" + textVariableName2 + ".txt";
				}
				if (string.IsNullOrWhiteSpace(item.PathTable))
				{
					item.PathTable = "Outputs/" + tableVariableName + ".xlsx";
				}
				Border border5 = new Border
				{
					Background = Brush("#0F172A"),
					BorderBrush = Brush("#334155"),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(4.0),
					Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
				};
				DockPanel dockPanel3 = new DockPanel
				{
					LastChildFill = false
				};
				dockPanel3.Children.Add(new TextBlock
				{
					Text = "Convert:",
					Foreground = Brush("#94A3B8"),
					FontSize = 10.0,
					FontWeight = FontWeights.SemiBold,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
				});
				StackPanel stackPanel3 = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal,
					VerticalAlignment = VerticalAlignment.Center
				};
				chkImg = new System.Windows.Controls.CheckBox
				{
					Content = "Image",
					IsChecked = item.ConvertImage,
					Foreground = Brush("#F1F5F9"),
					FontSize = 10.0,
					Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Export Region as Image (.png) -> generates {{Image_Data}}"
				};
				chkTxt = new System.Windows.Controls.CheckBox
				{
					Content = "Text",
					IsChecked = item.ConvertText,
					Foreground = Brush("#F1F5F9"),
					FontSize = 10.0,
					Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Extract text via OCR -> generates {{Text_Data}}"
				};
				chkTbl = new System.Windows.Controls.CheckBox
				{
					Content = "DataTable",
					IsChecked = item.ConvertDataTable,
					Foreground = Brush("#F1F5F9"),
					FontSize = 10.0,
					Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Extract structured table data -> generates {{DataTable_Data}}"
				};
				StackPanel stackPanel4 = new StackPanel
				{
					Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
				};
				imgPathRow = CreatePathRow("ImagePath:", item.PathImage, delegate(string p)
				{
					item.PathImage = p;
				}, "PNG Image (*.png)|*.png|JPEG (*.jpg)|*.jpg|All Files (*.*)|*.*");
				txtPathRow = CreatePathRow("TextPath:", item.PathText, delegate(string p)
				{
					item.PathText = p;
				}, "Text Files (*.txt)|*.txt|All Files (*.*)|*.*");
				tblPathRow = CreatePathRow("TablePath:", item.PathTable, delegate(string p)
				{
					item.PathTable = p;
				}, "Excel Files (*.xlsx)|*.xlsx|TSV Files (*.tsv)|*.tsv|CSV Files (*.csv)|*.csv|All Files (*.*)|*.*");
				stackPanel4.Children.Add(imgPathRow);
				stackPanel4.Children.Add(txtPathRow);
				stackPanel4.Children.Add(tblPathRow);
				badgeWrap = new WrapPanel
				{
					Margin = new Thickness(0.0, 5.0, 0.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center
				};
				chkImg.Click += delegate
				{
					SaveNodeItems();
				};
				chkTxt.Click += delegate
				{
					SaveNodeItems();
				};
				chkTbl.Click += delegate
				{
					SaveNodeItems();
				};
				stackPanel3.Children.Add(chkImg);
				stackPanel3.Children.Add(chkTxt);
				stackPanel3.Children.Add(chkTbl);
				dockPanel3.Children.Add(stackPanel3);
				System.Windows.Controls.Button button9 = new System.Windows.Controls.Button
				{
					Content = "\ud83d\udc41 View",
					Height = 22.0,
					Padding = new Thickness(8.0, 2.0, 8.0, 2.0),
					FontSize = 10.0,
					FontWeight = FontWeights.Bold,
					Background = Brush("#334155"),
					Foreground = Brush("#F1F5F9"),
					BorderBrush = Brush("#475569"),
					BorderThickness = new Thickness(1.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Preview extracted data (Image, Text, DataTable)"
				};
				button9.Click += delegate
				{
					new RegionPreviewWindow(item, Window.GetWindow(this)).ShowDialog();
				};
				DockPanel.SetDock(button9, Dock.Right);
				dockPanel3.Children.Add(button9);
				StackPanel stackPanel5 = new StackPanel();
				stackPanel5.Children.Add(dockPanel3);
				stackPanel5.Children.Add(stackPanel4);
				UpdatePathsAndBadges();
				stackPanel5.Children.Add(badgeWrap);
				border5.Child = stackPanel5;
				stackPanel2.Children.Add(border5);
			}
			border2.Child = stackPanel2;
			stackPanel.Children.Add(border2);
			Border CreateVarBadge(string varName, string bgHex, string fgHex)
			{
				PackIcon copyIcon = new PackIcon
				{
					Kind = PackIconKind.ContentCopy,
					Width = 11.0,
					Height = 11.0,
					Foreground = Brush(fgHex),
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(5.0, 0.0, 0.0, 0.0)
				};
				DateTime lastCopy = DateTime.MinValue;
				StackPanel stackPanel6 = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal,
					VerticalAlignment = VerticalAlignment.Center
				};
				stackPanel6.Children.Add(new TextBlock
				{
					Text = varName,
					Foreground = Brush(fgHex),
					FontSize = 9.5,
					FontWeight = FontWeights.Bold,
					FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace"),
					VerticalAlignment = VerticalAlignment.Center
				});
				stackPanel6.Children.Add(copyIcon);
				string text = varName.Trim().Trim('{', '}');
				object value2;
				string text2 = ((!node.Parameters.TryGetValue("_lastValue_" + text, out value2) || string.IsNullOrWhiteSpace(value2?.ToString())) ? VariableService.GetLastRunVariable(text)?.ToString() : value2?.ToString());
				if (string.IsNullOrWhiteSpace(text2) && !string.IsNullOrWhiteSpace(item.ValuePreview) && (string.Equals(text, item.GetTextVariableName(stepPrefix), StringComparison.OrdinalIgnoreCase) || string.Equals(text, item.GetTableVariableName(stepPrefix), StringComparison.OrdinalIgnoreCase) || string.Equals(text, item.OutputVariable, StringComparison.OrdinalIgnoreCase)))
				{
					text2 = item.ValuePreview;
				}
				StringBuilder stringBuilder = new StringBuilder();
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
				handler.AppendLiteral("\ud83d\udccc Variable: ");
				handler.AppendFormatted(varName);
				stringBuilder3.AppendLine(ref handler);
				stringBuilder.AppendLine(new string('─', 40));
				if (text2 != null && !string.IsNullOrWhiteSpace(text2.ToString()))
				{
					string text3 = text2.ToString();
					string[] array = text3.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
					if (text3.Contains('\t') || array.Length > 1)
					{
						stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder4 = stringBuilder2;
						handler = new StringBuilder.AppendInterpolatedStringHandler(37, 1, stringBuilder2);
						handler.AppendLiteral("\ud83d\udcca Giá trị bảng lưu lần cuối (");
						handler.AppendFormatted(array.Length);
						handler.AppendLiteral(" dòng):");
						stringBuilder4.AppendLine(ref handler);
						foreach (string item2 in array.Take(12).ToList())
						{
							stringBuilder.AppendLine("  " + ((item2.Length > 90) ? (item2.Substring(0, 90) + "...") : item2));
						}
						if (array.Length > 12)
						{
							stringBuilder2 = stringBuilder;
							StringBuilder stringBuilder5 = stringBuilder2;
							handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
							handler.AppendLiteral("  ... (+");
							handler.AppendFormatted(array.Length - 12);
							handler.AppendLiteral(" dòng nữa)");
							stringBuilder5.AppendLine(ref handler);
						}
					}
					else
					{
						stringBuilder.AppendLine("\ud83d\udcdd Giá trị văn bản lưu lần cuối:");
						string text4 = ((text3.Length > 300) ? (text3.Substring(0, 300) + "...") : text3);
						stringBuilder.AppendLine("  " + text4);
					}
				}
				else
				{
					stringBuilder.AppendLine("⏳ Chưa có giá trị lưu lần cuối");
					stringBuilder.AppendLine("  (Giá trị sẽ tự động cập nhật và hiển thị tại đây sau khi Run)");
				}
				stringBuilder.AppendLine(new string('─', 40));
				stringBuilder.AppendLine("\ud83d\udccb Nhấp chuột trái để sao chép tên biến");
				System.Windows.Controls.ToolTip toolTip = new System.Windows.Controls.ToolTip
				{
					Content = stringBuilder.ToString().TrimEnd(),
					FontFamily = new System.Windows.Media.FontFamily("Segoe UI, Consolas, monospace"),
					FontSize = 11.0,
					Background = Brush("#0F172A"),
					Foreground = Brush("#F8FAFC"),
					BorderBrush = Brush(fgHex),
					BorderThickness = new Thickness(1.5),
					Padding = new Thickness(10.0, 8.0, 10.0, 8.0)
				};
				Border border6 = new Border();
				border6.Background = Brush(bgHex);
				border6.BorderBrush = Brush(fgHex);
				border6.BorderThickness = new Thickness(0.8);
				border6.CornerRadius = new CornerRadius(3.0);
				border6.Padding = new Thickness(6.0, 2.0, 6.0, 2.0);
				border6.Margin = new Thickness(0.0, 0.0, 6.0, 2.0);
				border6.Cursor = System.Windows.Input.Cursors.Hand;
				border6.ToolTip = toolTip;
				border6.Child = stackPanel6;
				border6.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
				{
					e.Handled = true;
					DoCopy();
				};
				return border6;
				void DoCopy()
				{
					if (!((DateTime.Now - lastCopy).TotalMilliseconds < 600.0))
					{
						lastCopy = DateTime.Now;
						ClipboardHelper.SetTextAsync(varName);
						copyIcon.Kind = PackIconKind.Check;
						DispatcherTimer timer = new DispatcherTimer
						{
							Interval = TimeSpan.FromSeconds(1.5)
						};
						timer.Tick += delegate
						{
							copyIcon.Kind = PackIconKind.ContentCopy;
							timer.Stop();
						};
						timer.Start();
					}
				}
			}
			void SaveNodeItems()
			{
				item.ConvertImage = chkImg.IsChecked == true;
				item.ConvertText = chkTxt.IsChecked == true;
				item.ConvertDataTable = chkTbl.IsChecked == true;
				if (!item.ConvertImage && !item.ConvertText && !item.ConvertDataTable)
				{
					chkTxt.IsChecked = true;
					item.ConvertText = true;
				}
				string text = MultiDataItem.GenerateCardId(items.Where((MultiDataItem i) => i != item).ToList(), item.ConvertDataTable, item.ConvertImage, item.ConvertText);
				item.CardId = text;
				string outputVariable = MultiDataItem.FormatVariable(stepPrefix, text);
				item.OutputVariable = outputVariable;
				item.Name = item.SourceType + "_" + text;
				item.PathTable = "Outputs/" + item.GetTableVariableName(stepPrefix) + ".xlsx";
				item.PathImage = "Outputs/" + item.GetImageVariableName(stepPrefix) + ".png";
				item.PathText = "Outputs/" + item.GetTextVariableName(stepPrefix) + ".txt";
				if (item.ConvertDataTable && !item.ConvertText && !item.ConvertImage)
				{
					item.PathFile = item.PathTable;
				}
				else if (item.ConvertImage && !item.ConvertText && !item.ConvertDataTable)
				{
					item.PathFile = item.PathImage;
				}
				else
				{
					item.PathFile = item.PathText;
				}
				item.UpdateFormatString();
				SaveNode();
				UpdatePropertiesPanel(node);
			}
			void UpdatePathsAndBadges()
			{
				imgPathRow.Visibility = ((chkImg.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
				txtPathRow.Visibility = ((chkTxt.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
				tblPathRow.Visibility = ((chkTbl.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
				badgeWrap.Children.Clear();
				badgeWrap.Children.Add(new TextBlock
				{
					Text = "Variables:",
					Foreground = Brush("#64748B"),
					FontSize = 9.5,
					FontWeight = FontWeights.SemiBold,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
				});
				if (chkImg.IsChecked == true)
				{
					badgeWrap.Children.Add(CreateVarBadge("{{" + item.GetImageVariableName(stepPrefix) + "}}", "#075985", "#38BDF8"));
				}
				if (chkTxt.IsChecked == true)
				{
					badgeWrap.Children.Add(CreateVarBadge("{{" + item.GetTextVariableName(stepPrefix) + "}}", "#065F46", "#34D399"));
				}
				if (chkTbl.IsChecked == true)
				{
					badgeWrap.Children.Add(CreateVarBadge("{{" + item.GetTableVariableName(stepPrefix) + "}}", "#5B21B6", "#A78BFA"));
				}
			}
		}
		border.Child = stackPanel;
		ParamsPanel.Children.Add(border);
		DockPanel CreatePathRow(string label, string pathValue, Action<string> onPathChanged, string filter)
		{
			DockPanel obj3 = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
				LastChildFill = true
			};
			TextBlock element3 = new TextBlock
			{
				Text = label,
				Width = 65.0,
				Foreground = Brush("#94A3B8"),
				FontSize = 9.5,
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			};
			DockPanel.SetDock(element3, Dock.Left);
			obj3.Children.Add(element3);
			System.Windows.Controls.Button button10 = new System.Windows.Controls.Button
			{
				Content = new PackIcon
				{
					Kind = PackIconKind.FolderOpenOutline,
					Width = 14.0,
					Height = 14.0,
					Foreground = Brush("#60A5FA"),
					VerticalAlignment = VerticalAlignment.Center,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center
				},
				Width = 26.0,
				Height = 20.0,
				Padding = new Thickness(0.0),
				Background = Brush("#334155"),
				BorderThickness = new Thickness(0.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
				ToolTip = "Browse " + label
			};
			DockPanel.SetDock(button10, Dock.Right);
			obj3.Children.Add(button10);
			System.Windows.Controls.TextBox tb = new System.Windows.Controls.TextBox
			{
				Text = pathValue,
				FontSize = 9.5,
				Background = Brush("#0F172A"),
				Foreground = Brush("#F1F5F9"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(4.0, 1.0, 4.0, 1.0)
			};
			tb.TextChanged += delegate
			{
				onPathChanged(tb.Text);
				SaveNode();
			};
			button10.Click += delegate
			{
				Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
				{
					Title = "Select " + label,
					FileName = System.IO.Path.GetFileName(tb.Text),
					Filter = filter
				};
				if (saveFileDialog.ShowDialog() == true)
				{
					tb.Text = saveFileDialog.FileName;
					onPathChanged(saveFileDialog.FileName);
					SaveNode();
				}
			};
			obj3.Children.Add(tb);
			return obj3;
		}
		static System.Windows.Controls.Button CreateToolbarBtn(string text, string tooltip)
		{
			return new System.Windows.Controls.Button
			{
				Content = text,
				Height = 22.0,
				FontSize = 9.2,
				FontWeight = FontWeights.SemiBold,
				Background = Brush("#1E293B"),
				Foreground = Brush("#E2E8F0"),
				BorderBrush = Brush("#334155"),
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(2.0, 0.0, 2.0, 0.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				ToolTip = tooltip
			};
		}
		void SaveNode()
		{
			node.Parameters["multiDataItems"] = JsonSerializer.Serialize(items, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
			{
				workflowEditorViewModel.IsDirty = true;
			}
		}
	}

	private System.Windows.Controls.Button BuildScanRegionForm(StepNodeViewModel node, string targetLabel, System.Windows.Controls.ComboBox? sourceModeCombo = null)
	{
		EnsureParam(node, "x", "0");
		EnsureParam(node, "y", "0");
		EnsureParam(node, "width", "0");
		EnsureParam(node, "height", "0");
		bool flag = node.StepType == StepType.ReadScreenText && string.Equals(node.Parameters.GetValueOrDefault("captureMethod")?.ToString(), "Clipboard Table", StringComparison.OrdinalIgnoreCase);
		if (flag)
		{
			EnsureParam(node, "clipboardStartX", "");
			EnsureParam(node, "clipboardStartY", "");
			EnsureParam(node, "clipboardEndX", "");
			EnsureParam(node, "clipboardEndY", "");
			EnsureParam(node, "clipboardSelectionIncludesHeader", "false");
		}
		object value2;
		string value = ((!node.Parameters.TryGetValue("x", out value2)) ? "0" : (value2?.ToString() ?? "0"));
		object value4;
		string value3 = ((!node.Parameters.TryGetValue("y", out value4)) ? "0" : (value4?.ToString() ?? "0"));
		object value5;
		string text = ((!node.Parameters.TryGetValue("width", out value5)) ? "0" : (value5?.ToString() ?? "0"));
		object value6;
		string text2 = ((!node.Parameters.TryGetValue("height", out value6)) ? "0" : (value6?.ToString() ?? "0"));
		bool flag2 = text != "0" && text2 != "0";
		string text3 = node.Parameters.GetValueOrDefault("clipboardStartX")?.ToString() ?? "";
		string text4 = node.Parameters.GetValueOrDefault("clipboardStartY")?.ToString() ?? "";
		string text5 = node.Parameters.GetValueOrDefault("clipboardEndX")?.ToString() ?? "";
		string text6 = node.Parameters.GetValueOrDefault("clipboardEndY")?.ToString() ?? "";
		int result;
		bool flag3 = flag && int.TryParse(text3, out result) && int.TryParse(text4, out result) && int.TryParse(text5, out result) && int.TryParse(text6, out result);
		ParamsPanel.Children.Add(new TextBlock
		{
			Text = (flag3 ? $"Grid selection (header to last data cell): ({text3}, {text4}) -> ({text5}, {text6})" : (flag2 ? $"Region: X={value} Y={value3}  W={text} H={text2}" : "No region selected - click Select Region")),
			Foreground = Brush((flag3 || flag2) ? "#66BB6A" : "#546E7A"),
			FontSize = 10.0,
			FontStyle = FontStyles.Italic,
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		});
		int num;
		if (node.StepType == StepType.ReadScreenText)
		{
			System.Windows.Controls.ComboBox? comboBox = sourceModeCombo;
			num = ((comboBox != null && comboBox.SelectedItem?.ToString()?.Equals("Element", StringComparison.OrdinalIgnoreCase) == true) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		bool isElementMode = (byte)num != 0;
		System.Windows.Controls.Button selectBtn = MakeButton(TeachLabel(), "#1E4E91", "#AB47BC");
		selectBtn.Click += async delegate
		{
			System.Windows.Controls.ComboBox? comboBox2 = sourceModeCombo;
			if (comboBox2 != null && comboBox2.SelectedItem?.ToString()?.Equals("Element", StringComparison.OrdinalIgnoreCase) == true)
			{
				await TeachReadScreenTextElementAsync(node);
			}
			else
			{
				await TeachScanRegionAsync(node);
			}
		};
		if (sourceModeCombo != null)
		{
			sourceModeCombo.SelectionChanged += delegate
			{
				object selectedItem = sourceModeCombo.SelectedItem;
				isElementMode = selectedItem != null && selectedItem.ToString()?.Equals("Element", StringComparison.OrdinalIgnoreCase) == true;
				selectBtn.Content = TeachLabel();
			};
		}
		ParamsPanel.Children.Add(selectBtn);
		if (flag)
		{
			AddHint("For Clipboard Table, drag from the first header cell to the last data cell. GetData reads the header from this region, then starts Ctrl+C selection on the first data row.");
			AddHint("The X/Y/W/H values below remain the Grid bounds used for header detection. Existing values are preserved when you re-teach the grid selection.");
		}
		AddLabel(flag ? "Grid bounds (for header detection)" : "Or enter coordinates manually");
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(6.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(6.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(6.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		System.Windows.Controls.TextBox textBox = MakeTextBox(node, "x");
		textBox.ToolTip = "X";
		System.Windows.Controls.TextBox textBox2 = MakeTextBox(node, "y");
		textBox2.ToolTip = "Y";
		System.Windows.Controls.TextBox textBox3 = MakeTextBox(node, "width");
		textBox3.ToolTip = "Width";
		System.Windows.Controls.TextBox textBox4 = MakeTextBox(node, "height");
		textBox4.ToolTip = "Height";
		Grid.SetColumn(textBox, 0);
		Grid.SetColumn(textBox2, 2);
		Grid.SetColumn(textBox3, 4);
		Grid.SetColumn(textBox4, 6);
		grid.Children.Add(textBox);
		grid.Children.Add(textBox2);
		grid.Children.Add(textBox3);
		grid.Children.Add(textBox4);
		ParamsPanel.Children.Add(grid);
		ParamsPanel.Children.Add(new TextBlock
		{
			Text = "X          Y          W          H",
			Foreground = Brush("#546E7A"),
			FontSize = 9.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		});
		BuildSep();
		return selectBtn;
		static string TeachLabel()
		{
			return "Teach";
		}
	}

	private async Task TeachDragPointsAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay
		{
			RegionSelectMode = true,
			DragPointMode = true
		};
		targetCaptureOverlay.ShowDialog();
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		System.Windows.Point? dragStartPoint = targetCaptureOverlay.DragStartPoint;
		if (!dragStartPoint.HasValue)
		{
			return;
		}
		System.Windows.Point valueOrDefault = dragStartPoint.GetValueOrDefault();
		dragStartPoint = targetCaptureOverlay.DragEndPoint;
		if (dragStartPoint.HasValue)
		{
			System.Windows.Point valueOrDefault2 = dragStartPoint.GetValueOrDefault();
			node.Parameters["sourceX"] = ((int)valueOrDefault.X).ToString();
			node.Parameters["sourceY"] = ((int)valueOrDefault.Y).ToString();
			node.Parameters["destinationX"] = ((int)valueOrDefault2.X).ToString();
			node.Parameters["destinationY"] = ((int)valueOrDefault2.Y).ToString();
			double cx = (valueOrDefault.X + valueOrDefault2.X) / 2.0;
			double cy = (valueOrDefault.Y + valueOrDefault2.Y) / 2.0;
			string value = CaptureAndZoomOutRegionToBase64(cx, cy);
			if (!string.IsNullOrEmpty(value))
			{
				node.Parameters["screenshotData"] = value;
			}
			UpdatePropertiesPanel(node);
		}
	}

	private async Task TeachReadScreenTextElementAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState previousState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		ElementSpyCapture obj = new ElementSpyCapture
		{
			LiveHighlight = true
		};
		obj.ShowDialog();
		mainWindow.WindowState = previousState;
		mainWindow.Activate();
		CapturedTarget result = obj.Result;
		if (result == null)
		{
			return;
		}
		System.Drawing.Rectangle boundingRect = result.BoundingRect;
		if (boundingRect.Width < 2 || boundingRect.Height < 2)
		{
			System.Windows.MessageBox.Show("The selected element has no usable screen bounds. Use Select Region for this content.", "Teach Element", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return;
		}
		node.Parameters["captureMode"] = "Element";
		node.Parameters["x"] = boundingRect.X.ToString();
		node.Parameters["y"] = boundingRect.Y.ToString();
		node.Parameters["width"] = boundingRect.Width.ToString();
		node.Parameters["height"] = boundingRect.Height.ToString();
		node.Parameters["selectorType"] = "UIAutomation";
		node.Parameters["automationId"] = result.AutomationId;
		node.Parameters["elementName"] = result.ElementName;
		node.Parameters["controlType"] = result.ControlType;
		node.Parameters["className"] = result.ClassName;
		node.Parameters["processId"] = result.ProcessId > 0 ? result.ProcessId.ToString() : "";
		node.Parameters["windowTitle"] = result.WindowTitle;
		node.Parameters["frameworkId"] = result.FrameworkId;
		string text = MultiDataItem.CleanPrefix(node.Name);
		string text2 = "Data1";
		string text3 = text + "_" + text2;
		node.Parameters["outputVariable"] = text3;
		string text4 = "Outputs/" + text3 + ".txt";
		node.Parameters["filePath"] = text4;
		node.Parameters["exportToFile"] = "true";
		string json = node.Parameters.GetValueOrDefault("multiDataItems")?.ToString() ?? "[]";
		List<MultiDataItem> list = new List<MultiDataItem>();
		try
		{
			list = JsonSerializer.Deserialize<List<MultiDataItem>>(json, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? new List<MultiDataItem>();
		}
		catch
		{
		}
		list.Clear();
		list.Add(new MultiDataItem
		{
			Name = "Element_" + text2,
			SourceType = "Element",
			CardId = text2,
			Path = (result.ElementName ?? result.AutomationId ?? "UI Element"),
			X = boundingRect.X,
			Y = boundingRect.Y,
			Width = boundingRect.Width,
			Height = boundingRect.Height,
			ImageData = (result.ImageData ?? ""),
			OutputVariable = text3,
			ConvertText = true,
			ConvertImage = false,
			ConvertDataTable = false,
			ConvertFormat = "Text",
			PathText = text4,
			PathFile = text4
		});
		node.Parameters["captureMode"] = "MultiData";
		node.Parameters["multiDataItems"] = JsonSerializer.Serialize(list, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		node.Parameters["multiItemCount"] = list.Count.ToString();
		node.RaiseSummaryChanged();
		UpdatePropertiesPanel(node);
	}

	private async Task TeachScanRegionAsync(StepNodeViewModel node)
	{
		bool isClipboardTable = node.StepType == StepType.ReadScreenText && string.Equals(node.Parameters.GetValueOrDefault("captureMethod")?.ToString(), "Clipboard Table", StringComparison.OrdinalIgnoreCase);
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay
		{
			RegionSelectMode = true,
			DragPointMode = isClipboardTable,
			ShowSelectionRectWithDragPath = isClipboardTable,
			DragInstructionText = (isClipboardTable ? "Drag from the first header cell to the last data cell" : null),
			DragInstructionHint = (isClipboardTable ? "Header is rendered with the copied data  |  ESC to cancel" : null)
		};
		targetCaptureOverlay.ShowDialog();
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		if (isClipboardTable)
		{
			System.Windows.Point? dragStartPoint = targetCaptureOverlay.DragStartPoint;
			if (dragStartPoint.HasValue)
			{
				System.Windows.Point valueOrDefault = dragStartPoint.GetValueOrDefault();
				dragStartPoint = targetCaptureOverlay.DragEndPoint;
				if (dragStartPoint.HasValue)
				{
					System.Windows.Point valueOrDefault2 = dragStartPoint.GetValueOrDefault();
					node.Parameters["clipboardStartX"] = ((int)valueOrDefault.X).ToString();
					node.Parameters["clipboardStartY"] = ((int)valueOrDefault.Y).ToString();
					node.Parameters["clipboardEndX"] = ((int)valueOrDefault2.X).ToString();
					node.Parameters["clipboardEndY"] = ((int)valueOrDefault2.Y).ToString();
					node.Parameters["clipboardSelectionIncludesHeader"] = "true";
					if (!int.TryParse(node.Parameters.GetValueOrDefault("width")?.ToString(), out var result) || result <= 1 || !int.TryParse(node.Parameters.GetValueOrDefault("height")?.ToString(), out var result2) || result2 <= 1)
					{
						node.Parameters["x"] = ((int)Math.Min(valueOrDefault.X, valueOrDefault2.X)).ToString();
						node.Parameters["y"] = ((int)Math.Min(valueOrDefault.Y, valueOrDefault2.Y)).ToString();
						node.Parameters["width"] = Math.Max(2, (int)Math.Abs(valueOrDefault2.X - valueOrDefault.X) + 1).ToString();
						node.Parameters["height"] = Math.Max(2, (int)Math.Abs(valueOrDefault2.Y - valueOrDefault.Y) + 1).ToString();
					}
					node.RaiseSummaryChanged();
					UpdatePropertiesPanel(node);
					return;
				}
			}
		}
		if (isClipboardTable)
		{
			return;
		}
		CapturedTarget result3 = targetCaptureOverlay.Result;
		if (result3 == null || result3.Width <= 0 || result3.Height <= 0)
		{
			return;
		}
		node.Parameters["x"] = result3.X.ToString();
		node.Parameters["y"] = result3.Y.ToString();
		node.Parameters["width"] = result3.Width.ToString();
		node.Parameters["height"] = result3.Height.ToString();
		string text = MultiDataItem.CleanPrefix(node.Name);
		string text2 = node.Parameters.GetValueOrDefault("resultType")?.ToString() ?? "Text";
		bool flag = text2 == "Table";
		if (!flag)
		{
			try
			{
				UiaGridTableReadResult uiaGridTableReadResult = UiaGridTableReader.Read(result3.X, result3.Y, result3.Width, result3.Height);
				if (uiaGridTableReadResult.IsSuccess && uiaGridTableReadResult.Rows.Count > 0)
				{
					flag = true;
				}
			}
			catch
			{
			}
		}
		string text3 = (flag ? "Table1" : ((text2 == "Image") ? "Image1" : "Text1"));
		string text4 = text + "_" + text3;
		node.Parameters["outputVariable"] = text4;
		string text5 = (flag ? "xlsx" : ((text2 == "Image") ? "png" : "txt"));
		string text6 = "Outputs/" + text4 + "." + text5;
		node.Parameters["filePath"] = text6;
		node.Parameters["exportToFile"] = "true";
		string json = node.Parameters.GetValueOrDefault("multiDataItems")?.ToString() ?? "[]";
		List<MultiDataItem> list = new List<MultiDataItem>();
		try
		{
			list = JsonSerializer.Deserialize<List<MultiDataItem>>(json, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? new List<MultiDataItem>();
		}
		catch
		{
		}
		list.Clear();
		list.Add(new MultiDataItem
		{
			Name = "Region_" + text3,
			SourceType = "Region",
			CardId = text3,
			Path = $"Region: X={result3.X}, Y={result3.Y}, W={result3.Width}, H={result3.Height}",
			X = result3.X,
			Y = result3.Y,
			Width = result3.Width,
			Height = result3.Height,
			ImageData = (result3.ImageData ?? ""),
			OutputVariable = text4,
			ConvertText = (!flag && text2 != "Image"),
			ConvertImage = (text2 == "Image"),
			ConvertDataTable = flag,
			ConvertFormat = (flag ? "DataTable" : ((text2 == "Image") ? "Image" : "Text")),
			PathImage = ((text2 == "Image") ? text6 : ("Outputs/" + text + "_Image1.png")),
			PathText = ((!flag && text2 != "Image") ? text6 : ("Outputs/" + text + "_Text1.txt")),
			PathTable = (flag ? text6 : ("Outputs/" + text + "_Table1.xlsx")),
			PathFile = text6
		});
		node.Parameters["captureMode"] = "MultiData";
		node.Parameters["multiDataItems"] = JsonSerializer.Serialize(list, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		node.Parameters["multiItemCount"] = list.Count.ToString();
		node.RaiseSummaryChanged();
		UpdatePropertiesPanel(node);
	}

	private void BuildOcrExportForm(StepNodeViewModel node)
	{
		EnsureParam(node, "exportToFile", "false");
		EnsureParam(node, "fileFormat", "xlsx");
		EnsureParam(node, "filePath", "");
		EnsureParam(node, "fileNameMode", "Auto");
		EnsureParam(node, "fileName", "");
		EnsureParam(node, "fileVariable", "ocrFile");
		ToggleButton toggleButton = BuildToggleField(node, "exportToFile", "Export result to file");
		int count = ParamsPanel.Children.Count;
		BuildBrowseFolderField(node, "filePath", "Save folder");
		System.Windows.Controls.ComboBox comboBox = BuildCombo(node, "fileNameMode", "File name", new string[2] { "Auto", "Custom" });
		if (comboBox.SelectedItem?.ToString() == "Custom")
		{
			BuildField(node, "fileName", "Custom file name (without extension)");
		}
		comboBox.SelectionChanged += delegate
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				UpdatePropertiesPanel(node);
			});
		};
		string text = node.Parameters.GetValueOrDefault("resultType")?.ToString() ?? "Text";
		string[] array = ((text == "Table") ? new string[1] { "xlsx" } : ((!(text == "Image")) ? new string[2] { "txt", "xlsx" } : new string[1] { "png" }));
		string[] array2 = array;
		if (!array2.Contains<string>(node.Parameters.GetValueOrDefault("fileFormat")?.ToString() ?? ""))
		{
			node.Parameters["fileFormat"] = array2[0];
		}
		BuildCombo(node, "fileFormat", "File format", array2);
		BuildField(node, "fileVariable", "Variable to store the output file path (default: ocrFile)");
		AddHint("Auto creates a timestamped name. Custom supports {{variables}}; the extension is added automatically.");
		StackPanel details = new StackPanel
		{
			Visibility = ((toggleButton.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible),
			Margin = new Thickness(12.0, 4.0, 0.0, 0.0)
		};
		while (ParamsPanel.Children.Count > count)
		{
			UIElement element = ParamsPanel.Children[count];
			ParamsPanel.Children.RemoveAt(count);
			details.Children.Add(element);
		}
		ParamsPanel.Children.Add(details);
		toggleButton.Checked += delegate
		{
			details.Visibility = Visibility.Visible;
		};
		toggleButton.Unchecked += delegate
		{
			details.Visibility = Visibility.Collapsed;
		};
	}

	private void BuildResultExportForm(StepNodeViewModel node, string resultLabel, string defaultFileVariable)
	{
		EnsureParam(node, "exportToFile", "false");
		EnsureParam(node, "fileFormat", "xlsx");
		EnsureParam(node, "filePath", "");
		EnsureParam(node, "fileVariable", defaultFileVariable);
		ToggleButton toggleButton = BuildToggleField(node, "exportToFile", "Export " + resultLabel + " result to file");
		int count = ParamsPanel.Children.Count;
		BuildCombo(node, "fileFormat", "File format", new string[2] { "xlsx", "txt" });
		BuildBrowseField(node, "filePath", "Save file path", open: false);
		BuildField(node, "fileVariable", "Variable to store the file path (default: " + defaultFileVariable + ")");
		AddHint("The extension is changed automatically per the selected format. Supports {{variables}} in the path.");
		StackPanel details = new StackPanel
		{
			Visibility = ((toggleButton.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible),
			Margin = new Thickness(12.0, 4.0, 0.0, 0.0)
		};
		while (ParamsPanel.Children.Count > count)
		{
			UIElement element = ParamsPanel.Children[count];
			ParamsPanel.Children.RemoveAt(count);
			details.Children.Add(element);
		}
		ParamsPanel.Children.Add(details);
		toggleButton.Checked += delegate
		{
			details.Visibility = Visibility.Visible;
		};
		toggleButton.Unchecked += delegate
		{
			details.Visibility = Visibility.Collapsed;
		};
	}

	private async Task TeachImageTargetAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay();
		targetCaptureOverlay.RegionSelectMode = true;
		targetCaptureOverlay.ShowDialog();
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		CapturedTarget result = targetCaptureOverlay.Result;
		if (result != null)
		{
			string imageData = result.ImageData;
			if (imageData != null && imageData.Length > 0)
			{
				node.Parameters["imageData"] = result.ImageData;
				node.Parameters["imageX"] = result.X.ToString();
				node.Parameters["imageY"] = result.Y.ToString();
				node.Parameters["imageW"] = result.Width.ToString();
				node.Parameters["imageH"] = result.Height.ToString();
				UpdatePropertiesPanel(node);
			}
		}
	}

	private async Task TestAndCompareImageAsync(StepNodeViewModel node)
	{
		object value;
		string imageData = ((!node.Parameters.TryGetValue("imageData", out value)) ? "" : (value?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(imageData))
		{
			System.Windows.MessageBox.Show(Loc.T("Chưa có ảnh mẫu. Hãy bấm 'Teach' để chọn ảnh mẫu trước.", "No template image. Click 'Teach' to capture template first.", "템플릿 이미지가 없습니다. 먼저 'Teach'를 클릭하여 캡처하세요."), Loc.T("Thông báo", "Notification", "알림"), MessageBoxButton.OK, MessageBoxImage.Asterisk);
			return;
		}
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(350);
		object value2;
		double result;
		double num = ((node.Parameters.TryGetValue("threshold", out value2) && double.TryParse(value2?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out result)) ? result : 0.85);
		object value3;
		int result2;
		int imageX = ((node.Parameters.TryGetValue("imageX", out value3) && int.TryParse(value3?.ToString(), out result2)) ? result2 : 0);
		object value4;
		int result3;
		int imageY = ((node.Parameters.TryGetValue("imageY", out value4) && int.TryParse(value4?.ToString(), out result3)) ? result3 : 0);
		object value5;
		int result4;
		int imageW = ((node.Parameters.TryGetValue("imageW", out value5) && int.TryParse(value5?.ToString(), out result4)) ? result4 : 0);
		object value6;
		int result5;
		int imageH = ((node.Parameters.TryGetValue("imageH", out value6) && int.TryParse(value6?.ToString(), out result5)) ? result5 : 0);
		ImageMatcher.MatchResult matchResult = ImageMatcher.FindFromBase64(imageData, num, imageX, imageY, imageW, imageH);
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		if (!string.IsNullOrEmpty(matchResult.MatchedImageBase64))
		{
			node.Parameters["lastCapturedImage"] = matchResult.MatchedImageBase64;
			node.Parameters["lastMatchScore"] = $"{matchResult.Score * 100.0:F1}%";
			node.Parameters["lastMatchStatus"] = (matchResult.Found ? "True" : "False");
			node.Parameters["lastMatchTime"] = DateTime.Now.ToString("HH:mm:ss");
		}
		else
		{
			node.Parameters["lastMatchStatus"] = "False";
			node.Parameters["lastMatchScore"] = $"{matchResult.Score * 100.0:F1}%";
			node.Parameters["lastMatchTime"] = DateTime.Now.ToString("HH:mm:ss");
		}
		UpdatePropertiesPanel(node);
		System.Windows.MessageBox.Show(matchResult.Found ? Loc.T($"✓ Tìm thấy ảnh thành công!\nĐộ khớp: {matchResult.Score * 100.0:F1}% (Ngưỡng yêu cầu: {num * 100.0:F0}%)\nTọa độ tâm: ({matchResult.CenterX}, {matchResult.CenterY})", $"✓ Image matched successfully!\nMatch Score: {matchResult.Score * 100.0:F1}% (Threshold: {num * 100.0:F0}%)\nCenter: ({matchResult.CenterX}, {matchResult.CenterY})", $"✓ 이미지를 성공적으로 찾았습니다!\n일치율: {matchResult.Score * 100.0:F1}% (필수 임계값: {num * 100.0:F0}%)\n중심 좌표: ({matchResult.CenterX}, {matchResult.CenterY})") : Loc.T($"✗ Không tìm thấy ảnh (Không đạt ngưỡng)!\nĐộ khớp cao nhất: {matchResult.Score * 100.0:F1}% (Cần tối thiểu: {num * 100.0:F0}%)", $"✗ Image not found (Below threshold)!\nBest Score: {matchResult.Score * 100.0:F1}% (Required: {num * 100.0:F0}%)", $"✗ 이미지를 찾을 수 없습니다 (임계값 미달)!\n최고 일치율: {matchResult.Score * 100.0:F1}% (필수 최소값: {num * 100.0:F0}%)"), Loc.T("Kết quả so khớp ảnh thực tế", "Image Matching Result", "실제 이미지 매칭 결과"), MessageBoxButton.OK, matchResult.Found ? MessageBoxImage.Asterisk : MessageBoxImage.Exclamation);
	}

	private void BuildWebSelectorForm(StepNodeViewModel node)
	{
		BuildCombo(node, "selectorType", "Selector type", new string[8] { "CssSelector", "XPath", "Id", "Name", "Text", "LinkText", "ClassName", "TagName" });
		BuildField(node, "selector", "Selector value");
		BuildSep();
		System.Windows.Controls.Button button = MakeButton("Teach", "#1E4E91", "#2196F3");
		button.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
		button.Padding = new Thickness(14.0, 8.0, 14.0, 8.0);
		button.ToolTip = "App tự thu nhỏ — di chuột tới phần tử trên trang web đang mở sẵn rồi click để lấy selector, không mở cửa sổ mới";
		button.Click += async delegate
		{
			await TeachWebTargetAsync(node);
		};
		ParamsPanel.Children.Add(button);
	}

	private async Task TeachWebTargetAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		ElementSpyCapture obj = new ElementSpyCapture
		{
			LiveHighlight = true
		};
		obj.ShowDialog();
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		CapturedTarget result = obj.Result;
		if (result != null)
		{
			if (string.IsNullOrWhiteSpace(result.ElementName))
			{
				System.Windows.MessageBox.Show(Loc.T("Không đọc được text của phần tử này qua UI Automation — hãy nhập selector thủ công.", "Could not read text for this element via UI Automation — please enter selector manually.", "UI Automation을 통해 이 요소의 텍스트를 읽을 수 없습니다. 선택기를 수동으로 입력하세요."), "Teach", MessageBoxButton.OK, MessageBoxImage.Exclamation);
				return;
			}
			node.Parameters["selectorType"] = "Text";
			node.Parameters["selector"] = result.ElementName;
			UpdatePropertiesPanel(node);
		}
	}

	private void BuildCommonSettings(StepNodeViewModel node)
	{
		AddLabel("⚙  General settings");
		StepType stepType = node.StepType;
		if (((uint)stepType <= 2u || stepType == StepType.ClickContinues) ? true : false)
		{
			BuildQuickField(node, "waitBeforeMs", "Wait before click (ms)", new string[4] { "100", "200", "500", "1000" }, "ms");
		}
		BuildQuickField(node, "_delayAfterMs", "Delay after completion (ms)", new string[5] { "100", "200", "300", "500", "1000" }, "ms");
		stepType = node.StepType;
		if ((stepType != StepType.WaitUntil && stepType != StepType.WaitForImage) || 1 == 0)
		{
			BuildQuickField(node, "_timeout", "Timeout (ms) — 0 = default", new string[4] { "1000", "2000", "5000", "10000" }, "ms");
		}
		BuildQuickField(node, "_retryCount", "Retry count", new string[3] { "1", "2", "3" });
		BuildToggleField(node, "_continueOnError", "Continue on error");
	}

	internal static (string Description, string Example) GetAssistantHelp(StepType stepType)
	{
		if (!_descriptions.TryGetValue(stepType, out (string, string) value))
		{
			return (Description: "Action dùng để thực hiện bước " + GetStepDisplayName(stepType) + ".", Example: "Không có tham số bắt buộc.");
		}
		return (Description: value.Item1, Example: value.Item2);
	}

	internal static string GetAssistantDisplayName(StepType stepType)
	{
		return GetStepDisplayName(stepType);
	}

	private void TrackHelpField(string key, string label)
	{
		_helpFields.Add((key, label));
	}

	private void InsertHelpButton(StepType stepType)
	{
		if (_helpFields.Any<(string, string)>(((string Key, string Label) f) => _paramHelp.ContainsKey(f.Key)))
		{
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 6.0),
				Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Background = Brush("#102030"),
				Foreground = Brush("#64B5F6"),
				BorderBrush = Brush("#1E4976"),
				FontSize = 11.0,
				Cursor = System.Windows.Input.Cursors.Hand
			};
			TextBlock textBlock = new TextBlock();
			textBlock.Inlines.Add(new Run("? ")
			{
				Foreground = Brush("#FFD54F")
			});
			textBlock.Inlines.Add(new Run(Loc.T("Hướng dẫn sử dụng", "How to use", "사용 방법"))
			{
				Foreground = Brush("#64B5F6")
			});
			button.Content = textBlock;
			button.Click += delegate(object s, RoutedEventArgs _)
			{
				ShowParamHelp(stepType, (System.Windows.Controls.Button)s);
			};
			int index = Math.Min(3, ParamsPanel.Children.Count);
			ParamsPanel.Children.Insert(index, button);
		}
	}

	private void CloseParamHelp()
	{
		Window paramHelpWin = _paramHelpWin;
		_paramHelpWin = null;
		try
		{
			paramHelpWin?.Close();
		}
		catch
		{
		}
	}

	private void ShowParamHelp(StepType stepType, System.Windows.Controls.Button anchor)
	{
		if (_paramHelpWin != null)
		{
			bool num = _paramHelpStep == stepType;
			CloseParamHelp();
			if (num)
			{
				return;
			}
		}
		HashSet<string> seen = new HashSet<string>();
		List<(string, string, string, string)> list = _helpFields.Where<(string, string)>(((string Key, string Label) f) => seen.Add(f.Key) && _paramHelp.ContainsKey(f.Key)).Select<(string, string), (string, string, string, string)>(delegate((string Key, string Label) f)
		{
			(string, string) tuple = _paramHelp[f.Key];
			_paramHelpEn.TryGetValue(f.Key, out string value);
			string item5 = HelpLocalization.Label(f.Key, f.Label, Loc.Language);
			string item6 = HelpLocalization.Description(f.Key, tuple.Item1, value, Loc.Language);
			return (Key: f.Key, Label: item5, Desc: item6, Example: tuple.Item2);
		}).ToList();
		if (list.Count == 0)
		{
			return;
		}
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(14.0, 12.0, 14.0, 12.0)
		};
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
			LastChildFill = true
		};
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "✕",
			Width = 26.0,
			Height = 26.0,
			Padding = new Thickness(0.0),
			Background = Brush("#1A2A3A"),
			Foreground = Brush("#90A4AE"),
			BorderBrush = Brush("#334155"),
			FontSize = 11.0,
			Cursor = System.Windows.Input.Cursors.Hand
		};
		DockPanel.SetDock(button, Dock.Right);
		TextBlock textBlock = new TextBlock
		{
			Text = Loc.T("Hướng dẫn", "Guide", "가이드") + ": " + GetStepDisplayName(stepType),
			FontSize = 13.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#64B5F6"),
			VerticalAlignment = VerticalAlignment.Center,
			Cursor = System.Windows.Input.Cursors.SizeAll
		};
		dockPanel.Children.Add(button);
		dockPanel.Children.Add(textBlock);
		stackPanel.Children.Add(dockPanel);
		stackPanel.Children.Add(new Separator
		{
			Background = Brush("#1E3A5F"),
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		});
		foreach (var item7 in list)
		{
			string item = item7.Item1;
			string item2 = item7.Item2;
			string item3 = item7.Item3;
			string item4 = item7.Item4;
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Margin = new Thickness(0.0, 8.0, 0.0, 3.0)
			};
			stackPanel2.Children.Add(new Border
			{
				Background = Brush("#0A1628"),
				CornerRadius = new CornerRadius(3.0),
				Padding = new Thickness(5.0, 2.0, 5.0, 2.0),
				Margin = new Thickness(0.0, 0.0, 7.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				Child = new TextBlock
				{
					Text = item,
					FontFamily = new System.Windows.Media.FontFamily("Consolas"),
					FontSize = 10.0,
					Foreground = Brush("#FFD54F")
				}
			});
			stackPanel2.Children.Add(new TextBlock
			{
				Text = item2,
				FontSize = 12.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = Brush("#E0E0E0"),
				VerticalAlignment = VerticalAlignment.Center
			});
			stackPanel.Children.Add(stackPanel2);
			stackPanel.Children.Add(new TextBlock
			{
				Text = item3,
				FontSize = 11.0,
				Foreground = Brush("#90A4AE"),
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 0.0, 0.0, 3.0)
			});
			if (!string.IsNullOrWhiteSpace(item4))
			{
				stackPanel.Children.Add(new Border
				{
					Background = Brush("#060E1A"),
					CornerRadius = new CornerRadius(4.0),
					Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
					Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
					Child = new TextBlock
					{
						Text = item4,
						FontFamily = new System.Windows.Media.FontFamily("Consolas"),
						FontSize = 10.0,
						Foreground = Brush("#4DD0E1"),
						TextWrapping = TextWrapping.Wrap
					}
				});
			}
			stackPanel.Children.Add(new Separator
			{
				Background = Brush("#1A2A3A"),
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
			});
		}
		Window helpWin = new Window
		{
			Content = new Border
			{
				Background = Brush("#0B1929"),
				BorderBrush = Brush("#1E4976"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(8.0),
				Child = new ScrollViewer
				{
					Content = stackPanel,
					VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
					HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
				},
				Effect = new DropShadowEffect
				{
					BlurRadius = 20.0,
					Opacity = 0.7,
					ShadowDepth = 0.0,
					Color = Colors.Black
				}
			},
			Width = 560.0,
			Height = 600.0,
			MinWidth = 420.0,
			MinHeight = 240.0,
			MaxWidth = SystemParameters.WorkArea.Width - 32.0,
			MaxHeight = SystemParameters.WorkArea.Height - 32.0,
			SizeToContent = SizeToContent.Manual,
			WindowStyle = WindowStyle.None,
			ResizeMode = ResizeMode.CanResizeWithGrip,
			AllowsTransparency = true,
			Background = System.Windows.Media.Brushes.Transparent,
			ShowInTaskbar = false,
			Topmost = true
		};
		try
		{
			helpWin.Owner = Window.GetWindow(this);
		}
		catch
		{
		}
		bool helpClosing = false;
		button.Click += delegate
		{
			SafeClose();
		};
		helpWin.KeyDown += delegate(object _, System.Windows.Input.KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				SafeClose();
			}
		};
		helpWin.Deactivated += delegate
		{
			SafeClose();
		};
		helpWin.Closing += delegate
		{
			helpClosing = true;
		};
		helpWin.Closed += delegate
		{
			if (_paramHelpWin == helpWin)
			{
				_paramHelpWin = null;
			}
		};
		textBlock.MouseLeftButtonDown += delegate
		{
			helpWin.DragMove();
		};
		System.Windows.Point point = anchor.PointToScreen(new System.Windows.Point(0.0, 0.0));
		System.Windows.Point pt = (PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice)?.Transform(point) ?? point;
		helpWin.Left = pt.X - 404.0;
		helpWin.Top = pt.Y;
		helpWin.ContentRendered += delegate
		{
			double virtualScreenLeft = SystemParameters.VirtualScreenLeft;
			double virtualScreenTop = SystemParameters.VirtualScreenTop;
			double num2 = virtualScreenLeft + SystemParameters.VirtualScreenWidth;
			double num3 = virtualScreenTop + SystemParameters.VirtualScreenHeight - 48.0;
			if (helpWin.Left < virtualScreenLeft + 8.0)
			{
				helpWin.Left = pt.X + anchor.ActualWidth + 4.0;
			}
			if (helpWin.Left + helpWin.ActualWidth > num2)
			{
				helpWin.Left = num2 - helpWin.ActualWidth - 8.0;
			}
			if (helpWin.Top + helpWin.ActualHeight > num3)
			{
				helpWin.Top = Math.Max(virtualScreenTop + 8.0, num3 - helpWin.ActualHeight);
			}
		};
		_paramHelpWin = helpWin;
		_paramHelpStep = stepType;
		helpWin.Show();
		void SafeClose()
		{
			if (!helpClosing)
			{
				helpClosing = true;
				try
				{
					helpWin.Close();
				}
				catch
				{
				}
			}
		}
	}

	private static string GetStepDisplayName(StepType stepType)
	{
		return stepType switch
		{
			StepType.Click => Loc.T("Click chuột", "Mouse Click", "마우스 클릭"), 
			StepType.ClickContinues => Loc.T("Click continues", "Click continues", "연속 클릭"), 
			StepType.DoubleClick => Loc.T("Double Click", "Double Click", "더블 클릭"), 
			StepType.RightClick => Loc.T("Click chuột phải", "Right Click", "마우스 우클릭"), 
			StepType.MouseMove => Loc.T("Di chuyển chuột", "Mouse Move", "마우스 이동"), 
			StepType.MouseScroll => Loc.T("Cuộn chuột", "Mouse Scroll", "마우스 스크롤"), 
			StepType.DragDrop => Loc.T("Kéo và thả", "Drag & Drop", "드래그 앤 드롭"), 
			StepType.TypeText => Loc.T("Nhập văn bản", "Type Text", "텍스트 입력"), 
			StepType.KeyPress => Loc.T("Nhấn phím", "Key Press", "키 누르기"), 
			StepType.HotKey => Loc.T("Phím tắt", "Hotkey", "단축키"), 
			StepType.Delay => Loc.T("Chờ", "Delay", "대기"), 
			StepType.OpenApp => Loc.T("Mở ứng dụng", "Open App", "앱 열기"), 
			StepType.CloseApp => Loc.T("Đóng ứng dụng", "Close App", "앱 닫기"), 
			StepType.ShutdownPC => Loc.T("Tắt máy tính", "Shutdown PC", "PC 종료"), 
			StepType.FocusWindow => Loc.T("Focus cửa sổ", "Focus Window", "창 포커스"), 
			StepType.CloseWindow => Loc.T("Đóng cửa sổ", "Close Window", "창 닫기"), 
			StepType.MinimizeWindow => Loc.T("Thu nhỏ cửa sổ", "Minimize Window", "창 최소화"), 
			StepType.MaximizeWindow => Loc.T("Phóng to cửa sổ", "Maximize Window", "창 최대화"), 
			StepType.FindElement => Loc.T("Tìm phần tử UI", "Find UI Element", "UI 요소 찾기"), 
			StepType.GetUiValue => Loc.T("Đọc giá trị UI", "Get UI Value", "UI 값 가져오기"), 
			StepType.SetUiValue => Loc.T("Đặt giá trị UI", "Set UI Value", "UI 값 설정"), 
			StepType.SelectUiOption => Loc.T("Chọn mục UI", "Select UI Option", "UI 옵션 선택"), 
			StepType.SetUiChecked => Loc.T("Đặt trạng thái chọn", "Set UI Checked", "UI 선택 상태 설정"), 
			StepType.WaitForUiElementDisappear => Loc.T("Chờ phần tử UI biến mất", "Wait UI Element Disappear", "UI 요소 사라짐 대기"), 
			StepType.InvokeUiElement => Loc.T("Kích hoạt phần tử UI", "Invoke UI Element", "UI 요소 실행"),
			StepType.FocusUiElement => Loc.T("Focus phần tử UI", "Focus UI Element", "UI 요소 포커스"),
			StepType.ExpandCollapseUiElement => Loc.T("Mở / đóng phần tử UI", "Expand / Collapse UI", "UI 요소 펼치기/접기"),
			StepType.ScrollUiElement => Loc.T("Cuộn phần tử UI", "Scroll UI Element", "UI 요소 스크롤"),
			StepType.SetUiWindowState => Loc.T("Trạng thái cửa sổ UI", "Set UI Window State", "UI 창 상태 설정"),
			StepType.Screenshot => Loc.T("Chụp màn hình", "Screenshot", "화면 캡처"), 
			StepType.RecordScreen => Loc.T("Quay video màn hình", "Record Screen Video", "화면 녹화"), 
			StepType.ParseApiResponse => Loc.T("Lọc kết quả API", "Parse API Response", "API 응답 필터링"), 
			StepType.AppendExcelRow => Loc.T("Thêm dòng Excel", "Append Excel Row", "Excel 행 추가"), 
			StepType.ExecuteMacro => Loc.T("Chạy Macro Excel", "Execute Macro", "Excel 매크로 실행"), 
			StepType.ReadCsv => Loc.T("Đọc CSV", "Read CSV", "CSV 읽기"), 
			StepType.WriteCsv => Loc.T("Ghi CSV", "Write CSV", "CSV 쓰기"), 
			StepType.DatabaseQuery => Loc.T("Truy vấn cơ sở dữ liệu", "Database Query", "데이터베이스 쿼리"), 
			StepType.SerialPort => Loc.T("Cổng COM (Serial)", "Serial / COM Port", "시리얼 포트"), 
			StepType.TcpCommunication => Loc.T("Giao tiếp TCP/IP", "TCP/IP Communication", "TCP/IP 통신"), 
			StepType.WaitForImage => Loc.T("Chờ xuất hiện ảnh", "Wait For Image", "이미지 대기"), 
			StepType.WaitUntil => Loc.T("Chờ điều kiện", "Wait Until", "조건 대기"), 
			StepType.If => Loc.T("Điều kiện IF", "IF Condition", "조건문 IF"), 
			StepType.Switch => Loc.T("Switch branch", "Switch", "스위치"), 
			StepType.Case => Loc.T("Case branch", "Case", "케이스"), 
			StepType.Default => Loc.T("Default Case", "Default", "기본값"), 
			StepType.EndSwitch => Loc.T("End Switch", "End Switch", "스위치 종료"), 
			StepType.Loop => Loc.T("Vòng lặp", "Loop", "루프"), 
			StepType.MonitorUntil => Loc.T("Theo dõi đến khi đạt điều kiện", "Monitor Until", "조건 만족까지 모니터링"), 
			StepType.EndLoop => Loc.T("Kết thúc vòng lặp", "End Loop", "루프 종료"), 
			StepType.Else => Loc.T("Nhánh Else", "Else", "Else 분기"), 
			StepType.EndIf => Loc.T("Kết thúc If", "End If", "If 종료"), 
			StepType.Break => Loc.T("Thoát vòng lặp", "Break", "루프 중단"), 
			StepType.DateTime => Loc.T("Ngày giờ", "Date Time"), 
			StepType.Math => Loc.T("Tính toán", "Math"), 
			StepType.Text => Loc.T("Text", "Text"), 
			StepType.PlcPanasonic => Loc.T("PLC Panasonic", "PLC Panasonic"), 
			StepType.TryCatchFinally => Loc.T("Xử lý lỗi Try / Catch / Finally", "Try / Catch / Finally"), 
			StepType.SetVariable => Loc.T("Đặt biến", "Set Variable"), 
			StepType.GetVariable => Loc.T("Đọc biến", "Get Variable"), 
			StepType.Log => Loc.T("Ghi log", "Log Message"), 
			StepType.Comment => Loc.T("Chú thích", "Comment"), 
			StepType.OpenBrowser => Loc.T("Mở trình duyệt", "Open Browser"), 
			StepType.NavigateTo => Loc.T("Điều hướng URL", "Navigate To"), 
			StepType.CloseBrowser => Loc.T("Đóng trình duyệt", "Close Browser"), 
			StepType.WebClick => Loc.T("Click web", "Web Click"), 
			StepType.WebDoubleClick => Loc.T("Double click web", "Web Double Click"), 
			StepType.WebRightClick => Loc.T("Right click web", "Web Right Click"), 
			StepType.WebType => Loc.T("Nhập web", "Web Type"), 
			StepType.WebGetText => Loc.T("Lấy text web", "Web Get Text"), 
			StepType.WebGetAttribute => Loc.T("Lấy attribute web", "Web Get Attribute"), 
			StepType.WebRunScript => Loc.T("Chạy JavaScript", "Run JavaScript"), 
			StepType.WebSwitchFrame => Loc.T("Switch frame", "Switch Frame"), 
			StepType.WebSwitchTab => Loc.T("Switch tab", "Switch Tab"), 
			StepType.WebDismissPopup => Loc.T("Tự tắt popup", "Dismiss Popup"), 
			StepType.WebTakeScreenshot => Loc.T("Chụp màn hình web", "Web Screenshot"), 
			StepType.WebWaitForElement => Loc.T("Chờ phần tử web", "Wait For Web Element"), 
			StepType.SetClipboard => Loc.T("Ghi clipboard", "Set Clipboard"), 
			StepType.GetClipboard => Loc.T("Đọc clipboard", "Get Clipboard"), 
			StepType.ReadFile => Loc.T("Đọc file", "Read File"), 
			StepType.WriteFile => Loc.T("Ghi file", "Write File"), 
			StepType.AppendFile => Loc.T("Thêm vào file", "Append File"), 
			StepType.SendEmail => Loc.T("Gửi email", "Send Email"), 
			StepType.ShowPopup => Loc.T("Hiện popup", "Show Popup"), 
			StepType.ScrollingPopup => Loc.T("Popup chạy chữ", "Scrolling Text Popup"), 
			StepType.PasteToWindow => Loc.T("Paste vào cửa sổ", "Paste To Window"), 
			StepType.GetTriggerVariable => Loc.T("Đọc biến trigger", "Get Trigger Variable"), 
			_ => stepType.ToString(), 
		};
	}

	private void BuildGenericParams(StepNodeViewModel node)
	{
		foreach (KeyValuePair<string, object> item in node.Parameters.ToList())
		{
			AddLabel(item.Key);
			System.Windows.Controls.TextBox element = MakeTextBox(node, item.Key);
			ParamsPanel.Children.Add(element);
		}
	}

	private void BuildDatabaseQueryForm(StepNodeViewModel node)
	{
		BuildCombo(node, "provider", Loc.T("Cơ sở dữ liệu", "Database", "데이터베이스"), new string[5] { "SQL Server", "Oracle", "MySQL", "PostgreSQL", "MongoDB" });
		BuildField(node, "connectionString", Loc.T("Chuỗi kết nối", "Connection String", "연결 문자열"), multiline: true);
		AddHint(Loc.T("Nhập tên máy chủ hoặc chuỗi kết nối đầy đủ. SQL Server: DESKTOP-PC\\SQLEXPRESS | Oracle: host:1521/service | MySQL: localhost | MongoDB: mongodb://localhost:27017. Không nhập User hoặc Password ở đây.", "Enter a server name or a full connection string. SQL Server: DESKTOP-PC\\SQLEXPRESS | Oracle: host:1521/service | MySQL: localhost | MongoDB: mongodb://localhost:27017. Do not enter User or Password here.", "서버 이름 또는 전체 연결 문자열을 입력하세요. SQL Server: DESKTOP-PC\\SQLEXPRESS | Oracle: host:1521/service | MySQL: localhost | MongoDB: mongodb://localhost:27017. User와 Password는 여기에 입력하지 마세요."));
		AddHint("PostgreSQL: Host=localhost;Port=5432;SSL Mode=Require. Enter database and login in their own fields.");
		AddHint("MongoDB: 'Table' = collection name, 'SQL Command' = filter JSON (empty = all documents), e.g. { \"status\": \"active\" }.");
		BuildField(node, "userName", Loc.T("Người dùng", "User", "사용자"));
		BuildDatabasePasswordField(node);
		BuildField(node, "databaseName", Loc.T("Tên DB / Oracle Service", "DB Name / Oracle Service", "DB 이름 / Oracle 서비스"));
		BuildField(node, "tableName", Loc.T("Bảng", "Table", "테이블"));
		AddHint(Loc.T("Dùng {{table}} trong Lệnh SQL. Ví dụ: SELECT * FROM {{table}}", "Use {{table}} in SQL Command. Example: SELECT * FROM {{table}}", "SQL 명령에서 {{table}}을 사용하세요. 예: SELECT * FROM {{table}}"));
		EnsureParam(node, "sqlCommand", "");
		TrackHelpField("sqlCommand", Loc.T("Lệnh SQL", "SQL Command", "SQL 명령"));
		AddLabel(Loc.T("Lệnh SQL", "SQL Command", "SQL 명령"));
		System.Windows.Controls.TextBox sqlBox = MakeTextBox(node, "sqlCommand", multiline: true);
		sqlBox.MinLines = 8;
		sqlBox.MaxLines = 20;
		sqlBox.TextWrapping = TextWrapping.NoWrap;
		sqlBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
		sqlBox.FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New");
		ParamsPanel.Children.Add(sqlBox);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = Loc.T("Mở rộng trình soạn SQL", "Expand SQL Editor", "SQL 편집기 확대"),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			Cursor = System.Windows.Input.Cursors.Hand
		};
		button.Click += delegate
		{
			ShowSqlEditor(node, sqlBox);
		};
		System.Windows.Controls.Button testButton = new System.Windows.Controls.Button
		{
			Content = Loc.T("Kiểm tra truy vấn", "Test Query", "쿼리 테스트"),
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			Cursor = System.Windows.Input.Cursors.Hand
		};
		testButton.Click += async delegate
		{
			await TestDatabaseQueryAsync(node, testButton);
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 5.0, 0.0, 4.0)
		};
		stackPanel.Children.Add(testButton);
		stackPanel.Children.Add(button);
		ParamsPanel.Children.Add(stackPanel);
		System.Windows.Controls.ComboBox resultMode = BuildCombo(node, "resultMode", Loc.T("Kiểu kết quả", "Result Type", "결과 유형"), new string[2] { "Table", "Column" });
		int count = ParamsPanel.Children.Count;
		BuildField(node, "selectedColumns", Loc.T("Cột đã chọn (phân cách bằng dấu phẩy, trống = tất cả)", "Selected Columns (comma-separated, empty = all)", "선택한 열(쉼표로 구분, 비워 두면 전체)"));
		BuildField(node, "tableTitle", Loc.T("Tên bảng kết quả", "Result Table Name", "결과 테이블 이름"));
		StackPanel tablePanel = MovePropertyControlsToPanel(count);
		int count2 = ParamsPanel.Children.Count;
		BuildField(node, "columnName", Loc.T("Tên cột", "Column Name", "열 이름"));
		BuildCombo(node, "columnValueMode", Loc.T("Cách lấy giá trị", "Value Mode", "값 가져오기 방식"), new string[2] { "FirstValue", "AllValues" });
		StackPanel columnPanel = MovePropertyControlsToPanel(count2);
		resultMode.SelectionChanged += delegate
		{
			UpdateResultFields();
		};
		UpdateResultFields();
		BuildField(node, "outputVariable", Loc.T("Biến đầu ra", "Output Variable", "출력 변수"));
		BuildInfo(Loc.T("Table: lưu bảng hiện tại cho Write Excel, Write CSV hoặc Paste To Window; {{dbResult}} chứa JSON.\nColumn: FirstValue trả về một giá trị; AllValues trả về mảng JSON.\nBiến thường dùng: {{dbRowCount}}, {{dbColumnCount}}, {{dbAffectedRows}}.", "Table: stores the current table for Write Excel, Write CSV or Paste To Window; {{dbResult}} contains JSON.\nColumn: FirstValue returns one value; AllValues returns a JSON array.\nCommon variables: {{dbRowCount}}, {{dbColumnCount}}, {{dbAffectedRows}}.", "Table: 현재 표를 Write Excel, Write CSV 또는 Paste To Window에 저장하며 {{dbResult}}에 JSON을 담습니다.\nColumn: FirstValue는 한 값을, AllValues는 JSON 배열을 반환합니다.\n주요 변수: {{dbRowCount}}, {{dbColumnCount}}, {{dbAffectedRows}}."));
		void UpdateResultFields()
		{
			bool flag = resultMode.SelectedItem?.ToString() == "Table";
			tablePanel.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			columnPanel.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private void BuildDatabasePasswordField(StepNodeViewModel node)
	{
		BuildSecurePasswordField(node, "Database", "password", Loc.T("Mật khẩu", "Password", "암호"));
	}

	private void BuildSecurePasswordField(StepNodeViewModel node, string category, string helpKey, string label)
	{
		TrackHelpField(helpKey, label);
		AddLabel(label);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		string text = CredentialStore.Read(category, node.Id) ?? "";
		PasswordBox passwordBox = new PasswordBox
		{
			Password = text,
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			ToolTip = "Stored securely in Windows Credential Manager"
		};
		passwordBox.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "MaterialDesignBody");
		passwordBox.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesignPaper");
		System.Windows.Controls.TextBox visiblePasswordBox = new System.Windows.Controls.TextBox
		{
			Text = text,
			Visibility = Visibility.Collapsed,
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0)
		};
		visiblePasswordBox.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "MaterialDesignBody");
		visiblePasswordBox.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesignPaper");
		System.Windows.Controls.Button visibilityButton = new System.Windows.Controls.Button
		{
			Content = Loc.T("Hiện", "Show", "표시"),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0)
		};
		Grid.SetColumn(visibilityButton, 1);
		grid.Children.Add(passwordBox);
		grid.Children.Add(visiblePasswordBox);
		grid.Children.Add(visibilityButton);
		ParamsPanel.Children.Add(grid);
		TextBlock status = new TextBlock
		{
			FontSize = 10.0,
			Margin = new Thickness(0.0, 3.0, 0.0, 4.0),
			Text = (string.IsNullOrEmpty(text) ? Loc.T("Mật khẩu chưa được lưu", "Password is not saved", "암호가 저장되지 않았습니다") : Loc.T("Mật khẩu đã được lưu trong Windows Credential Manager", "Password is saved in Windows Credential Manager", "암호가 Windows Credential Manager에 저장되었습니다"))
		};
		status.SetResourceReference(TextBlock.ForegroundProperty, "MaterialDesignBody");
		ParamsPanel.Children.Add(status);
		passwordBox.LostKeyboardFocus += delegate
		{
			SavePassword(passwordBox.Password);
		};
		visiblePasswordBox.LostKeyboardFocus += delegate
		{
			SavePassword(visiblePasswordBox.Text);
		};
		visibilityButton.Click += delegate
		{
			if (visiblePasswordBox.Visibility == Visibility.Visible)
			{
				passwordBox.Password = visiblePasswordBox.Text;
				visiblePasswordBox.Visibility = Visibility.Collapsed;
				passwordBox.Visibility = Visibility.Visible;
				visibilityButton.Content = Loc.T("Hiện", "Show", "표시");
			}
			else
			{
				visiblePasswordBox.Text = passwordBox.Password;
				passwordBox.Visibility = Visibility.Collapsed;
				visiblePasswordBox.Visibility = Visibility.Visible;
				visibilityButton.Content = Loc.T("Ẩn", "Hide", "숨기기");
			}
		};
		void SavePassword(string password)
		{
			if (!string.IsNullOrEmpty(password))
			{
				CredentialStore.Save(category, node.Id, password);
				status.Text = Loc.T("Mật khẩu đã được lưu trong Windows Credential Manager", "Password is saved in Windows Credential Manager", "암호가 Windows Credential Manager에 저장되었습니다");
			}
		}
	}

	private static async Task TestDatabaseQueryAsync(StepNodeViewModel node, System.Windows.Controls.Button button)
	{
		button.IsEnabled = false;
		button.Content = Loc.T("Đang kiểm tra...", "Testing...", "테스트 중...");
		try
		{
			using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15.0));
			ShowDatabaseQueryResult(await DatabaseQueryExecutor.TestQueryAsync(node.Id, Value("provider"), Value("connectionString"), Value("userName"), Value("databaseName"), Value("tableName"), Value("sqlCommand"), timeout.Token));
		}
		catch (OperationCanceledException)
		{
			System.Windows.MessageBox.Show(Loc.T("Truy vấn quá thời gian sau 15 giây.", "Query test timed out after 15 seconds.", "쿼리가 15초 후 시간 초과되었습니다."), Loc.T("Kiểm tra truy vấn", "Test Query", "쿼리 테스트"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
		catch (Exception ex2)
		{
			System.Windows.MessageBox.Show(ex2.Message, Loc.T("Kiểm tra truy vấn thất bại", "Query Test Failed", "쿼리 테스트 실패"), MessageBoxButton.OK, MessageBoxImage.Hand);
		}
		finally
		{
			button.Content = Loc.T("Kiểm tra truy vấn", "Test Query", "쿼리 테스트");
			button.IsEnabled = true;
		}
		string Value(string key)
		{
			if (node.Parameters.TryGetValue(key, out object value))
			{
				return value?.ToString() ?? "";
			}
			return "";
		}
	}

	private static void ShowDatabaseQueryResult(DatabaseQueryPreview preview)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(18.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		PackIcon packIcon = new PackIcon
		{
			Kind = PackIconKind.DatabaseSearchOutline,
			Width = 24.0,
			Height = 24.0,
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		packIcon.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "MaterialDesign.Brush.Primary");
		TextBlock textBlock = new TextBlock
		{
			Text = Loc.T("Kết quả truy vấn", "Query Result", "쿼리 결과"),
			FontSize = 16.0,
			FontWeight = FontWeights.SemiBold
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "MaterialDesign.Brush.Foreground");
		TextBlock textBlock2 = new TextBlock();
		int? affectedRows = preview.AffectedRows;
		string text;
		if (affectedRows.HasValue)
		{
			int valueOrDefault = affectedRows.GetValueOrDefault();
			text = Loc.T($"Số dòng ảnh hưởng: {valueOrDefault}   •   {preview.Duration.TotalMilliseconds:N0} ms", $"Affected rows: {valueOrDefault}   •   {preview.Duration.TotalMilliseconds:N0} ms", $"영향받은 행: {valueOrDefault}   •   {preview.Duration.TotalMilliseconds:N0} ms");
		}
		else
		{
			text = Loc.T($"Xem trước: {preview.Rows.Count} / 20 dòng   •   Cột: {preview.Columns.Count}   •   {preview.Duration.TotalMilliseconds:N0} ms", $"Preview rows: {preview.Rows.Count} / 20   •   Columns: {preview.Columns.Count}   •   {preview.Duration.TotalMilliseconds:N0} ms", $"미리보기 행: {preview.Rows.Count} / 20   •   열: {preview.Columns.Count}   •   {preview.Duration.TotalMilliseconds:N0} ms");
		}
		textBlock2.Text = text;
		textBlock2.FontSize = 11.0;
		textBlock2.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
		TextBlock textBlock3 = textBlock2;
		textBlock3.SetResourceReference(TextBlock.ForegroundProperty, "MaterialDesign.Brush.ForegroundLight");
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(textBlock3);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal
		};
		stackPanel2.Children.Add(packIcon);
		stackPanel2.Children.Add(stackPanel);
		Border border = new Border
		{
			Padding = new Thickness(2.0, 2.0, 2.0, 14.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0),
			BorderThickness = new Thickness(0.0, 0.0, 0.0, 1.0),
			Child = stackPanel2
		};
		border.SetResourceReference(Border.BorderBrushProperty, "MaterialDesign.Brush.Separator.Background");
		grid.Children.Add(border);
		if (!preview.AffectedRows.HasValue)
		{
			DataTable table = new DataTable();
			for (int i = 0; i < preview.Columns.Count; i++)
			{
				string text2 = (string.IsNullOrWhiteSpace(preview.Columns[i]) ? $"Column {i + 1}" : preview.Columns[i]);
				string text3 = text2;
				int num = 2;
				while (table.Columns.Contains(text3))
				{
					text3 = $"{text2}_{num++}";
				}
				table.Columns.Add(text3, typeof(string));
			}
			foreach (List<string> row in preview.Rows)
			{
				table.Rows.Add(((IEnumerable<string>)row).Select((Func<string, object>)((string text5) => text5 ?? "NULL")).ToArray());
			}
			DataGrid resultGrid = new DataGrid
			{
				ItemsSource = table.DefaultView,
				AutoGenerateColumns = false,
				IsReadOnly = true,
				CanUserAddRows = false,
				CanUserDeleteRows = false,
				CanUserReorderColumns = true,
				CanUserResizeColumns = true,
				CanUserSortColumns = true,
				HeadersVisibility = DataGridHeadersVisibility.Column,
				GridLinesVisibility = DataGridGridLinesVisibility.All,
				ColumnWidth = DataGridLength.SizeToCells,
				MinColumnWidth = 70.0,
				MaxColumnWidth = 320.0,
				RowHeight = 42.0,
				ColumnHeaderHeight = 44.0,
				AlternationCount = 2,
				RowBackground = ResourceBrush("MaterialDesign.Brush.Card.Background"),
				AlternatingRowBackground = ResourceBrush("MaterialDesign.Brush.Background"),
				HorizontalGridLinesBrush = ResourceBrush("MaterialDesign.Brush.DataGrid.Border"),
				VerticalGridLinesBrush = ResourceBrush("MaterialDesign.Brush.DataGrid.Border"),
				BorderBrush = ResourceBrush("MaterialDesign.Brush.DataGrid.Border"),
				BorderThickness = new Thickness(1.0),
				SelectionMode = DataGridSelectionMode.Extended,
				SelectionUnit = DataGridSelectionUnit.FullRow,
				EnableRowVirtualization = true,
				EnableColumnVirtualization = true,
				ClipboardCopyMode = DataGridClipboardCopyMode.IncludeHeader
			};
			if (System.Windows.Application.Current.TryFindResource("MaterialDesignDataGrid") is Style style)
			{
				resultGrid.Style = style;
			}
			resultGrid.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "MaterialDesign.Brush.Foreground");
			resultGrid.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesign.Brush.Background");
			Style style2 = new Style(typeof(DataGridColumnHeader), System.Windows.Application.Current.TryFindResource("MaterialDesignDataGridColumnHeader") as Style);
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, ResourceBrush("MaterialDesign.Brush.Primary")));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.Primary.Foreground")));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.FontWeightProperty, FontWeights.SemiBold));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.FontSizeProperty, 12.0));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.PaddingProperty, new Thickness(12.0, 0.0, 12.0, 0.0)));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.HorizontalContentAlignmentProperty, System.Windows.HorizontalAlignment.Stretch));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.BorderThicknessProperty, new Thickness(0.0, 0.0, 1.0, 0.0)));
			style2.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, ResourceBrush("MaterialDesign.Brush.DataGrid.Border")));
			resultGrid.ColumnHeaderStyle = style2;
			Style style3 = new Style(typeof(DataGridCell), System.Windows.Application.Current.TryFindResource("MaterialDesignDataGridCell") as Style);
			style3.Setters.Add(new Setter(System.Windows.Controls.Control.PaddingProperty, new Thickness(12.0, 6.0, 12.0, 6.0)));
			style3.Setters.Add(new Setter(System.Windows.Controls.Control.BorderThicknessProperty, new Thickness(0.0)));
			style3.Setters.Add(new Setter(System.Windows.Controls.Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
			style3.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.Foreground")));
			resultGrid.CellStyle = style3;
			Style style4 = new Style(typeof(DataGridRow), System.Windows.Application.Current.TryFindResource("MaterialDesignDataGridRow") as Style);
			style4.Setters.Add(new Setter(System.Windows.Controls.Control.BorderThicknessProperty, new Thickness(0.0)));
			style4.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.Foreground")));
			Trigger trigger = new Trigger
			{
				Property = DataGridRow.IsSelectedProperty,
				Value = true
			};
			trigger.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, ResourceBrush("MaterialDesign.Brush.DataGrid.Selected")));
			trigger.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.Foreground")));
			style4.Triggers.Add(trigger);
			Trigger trigger2 = new Trigger
			{
				Property = UIElement.IsMouseOverProperty,
				Value = true
			};
			trigger2.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, ResourceBrush("MaterialDesign.Brush.DataGrid.RowHoverBackground")));
			style4.Triggers.Add(trigger2);
			resultGrid.RowStyle = style4;
			int index;
			for (index = 0; index < table.Columns.Count; index++)
			{
				DataColumn dataColumn = table.Columns[index];
				string text4 = (string.IsNullOrWhiteSpace(preview.Columns[index]) ? $"Column {index + 1}" : preview.Columns[index]);
				List<string> list = (from row in preview.Rows
					where row.Count > index && !string.IsNullOrWhiteSpace(row[index])
					select row[index]).ToList();
				DateTime result;
				bool flag = list.Count > 0 && list.All((string s) => decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var decResult));
				bool flag2 = !flag && list.Count > 0 && list.All((string s) => DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out result));
				bool flag3 = text4.Contains("content", StringComparison.OrdinalIgnoreCase) || text4.Contains("note", StringComparison.OrdinalIgnoreCase) || text4.Contains("description", StringComparison.OrdinalIgnoreCase) || text4.Contains("path", StringComparison.OrdinalIgnoreCase);
				int val = Math.Max(text4.Length, list.DefaultIfEmpty("").Max((string text5) => text5.Length));
				double num2 = (flag ? 75.0 : (flag2 ? 145.0 : (flag3 ? 180.0 : 90.0)));
				double num3 = (flag2 ? 190.0 : (flag3 ? 300.0 : 220.0));
				double pixels = Math.Clamp(32.0 + (double)Math.Min(val, 40) * 7.0, num2, num3);
				TextBlock header = new TextBlock
				{
					Text = text4,
					FontWeight = FontWeights.SemiBold,
					Foreground = ResourceBrush("MaterialDesign.Brush.Primary.Foreground"),
					TextAlignment = ((flag || flag2) ? TextAlignment.Center : TextAlignment.Left),
					TextTrimming = TextTrimming.CharacterEllipsis,
					ToolTip = text4
				};
				Style style5 = new Style(typeof(TextBlock));
				style5.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
				style5.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
				style5.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, flag ? TextAlignment.Right : (flag2 ? TextAlignment.Center : TextAlignment.Left)));
				style5.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("[" + dataColumn.ColumnName + "]")));
				Trigger trigger3 = new Trigger
				{
					Property = TextBlock.TextProperty,
					Value = "NULL"
				};
				trigger3.Setters.Add(new Setter(TextBlock.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.ForegroundLight")));
				trigger3.Setters.Add(new Setter(TextBlock.FontStyleProperty, FontStyles.Italic));
				style5.Triggers.Add(trigger3);
				string[] array = new string[3] { "Urgent", "Error", "Failed" };
				foreach (string value in array)
				{
					Trigger trigger4 = new Trigger
					{
						Property = TextBlock.TextProperty,
						Value = value
					};
					trigger4.Setters.Add(new Setter(TextBlock.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.ValidationError")));
					trigger4.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
					style5.Triggers.Add(trigger4);
				}
				array = new string[3] { "Completed", "Success", "Closed" };
				foreach (string value2 in array)
				{
					Trigger trigger5 = new Trigger
					{
						Property = TextBlock.TextProperty,
						Value = value2
					};
					trigger5.Setters.Add(new Setter(TextBlock.ForegroundProperty, ResourceBrush("MaterialDesign.Brush.Secondary")));
					trigger5.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
					style5.Triggers.Add(trigger5);
				}
				resultGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn
				{
					Header = header,
					SortMemberPath = dataColumn.ColumnName,
					ElementStyle = style5,
					Binding = new System.Windows.Data.Binding("[" + dataColumn.ColumnName + "]")
					{
						TargetNullValue = "NULL"
					},
					Width = new DataGridLength(pixels),
					MinWidth = num2,
					MaxWidth = num3
				});
			}
			resultGrid.FrozenColumnCount = Math.Min(2, resultGrid.Columns.Count);
			resultGrid.Sorting += delegate(object _, DataGridSortingEventArgs e)
			{
				e.Handled = true;
				bool flag4 = e.Column.SortDirection != ListSortDirection.Ascending;
				foreach (DataGridColumn column in resultGrid.Columns)
				{
					column.SortDirection = null;
				}
				e.Column.SortDirection = ((!flag4) ? ListSortDirection.Descending : ListSortDirection.Ascending);
				try
				{
					string text5 = e.Column.SortMemberPath.Replace("]", "\\]");
					table.DefaultView.Sort = "[" + text5 + "] " + (flag4 ? "ASC" : "DESC");
				}
				catch
				{
				}
			};
			Grid.SetRow(resultGrid, 1);
			grid.Children.Add(resultGrid);
		}
		TextBlock textBlock4 = new TextBlock
		{
			Text = "Click a header to sort  •  Drag column borders to resize  •  Ctrl+C to copy selected rows",
			FontSize = 10.0,
			Margin = new Thickness(2.0, 10.0, 0.0, 0.0)
		};
		textBlock4.SetResourceReference(TextBlock.ForegroundProperty, "MaterialDesign.Brush.ForegroundLight");
		Grid.SetRow(textBlock4, 2);
		grid.Children.Add(textBlock4);
		Window window = new Window();
		window.Title = Loc.T("Kết quả kiểm tra truy vấn", "Query Test Result", "쿼리 테스트 결과");
		window.Width = 1100.0;
		window.Height = 650.0;
		window.MinWidth = 720.0;
		window.MinHeight = 420.0;
		window.Content = grid;
		window.Owner = System.Windows.Application.Current.MainWindow;
		window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
		window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesign.Brush.Background");
		window.ShowDialog();
		static System.Windows.Media.Brush ResourceBrush(string key)
		{
			return (System.Windows.Application.Current.TryFindResource(key) as System.Windows.Media.Brush) ?? System.Windows.SystemColors.ControlBrush;
		}
	}

	private static void ShowSqlEditor(StepNodeViewModel node, System.Windows.Controls.TextBox source)
	{
		System.Windows.Controls.TextBox editor = new System.Windows.Controls.TextBox
		{
			Text = source.Text,
			AcceptsReturn = true,
			AcceptsTab = true,
			TextWrapping = TextWrapping.NoWrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New"),
			FontSize = 14.0,
			Padding = new Thickness(12.0)
		};
		editor.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "MaterialDesignBody");
		editor.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesignPaper");
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "Save SQL",
			MinWidth = 110.0,
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0)
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "Cancel",
			MinWidth = 90.0
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(button2);
		stackPanel.Children.Add(button);
		Grid grid = new Grid
		{
			Margin = new Thickness(14.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		Grid.SetRow(stackPanel, 1);
		grid.Children.Add(editor);
		grid.Children.Add(stackPanel);
		Window window = new Window
		{
			Title = "SQL Editor",
			Width = 900.0,
			Height = 650.0,
			MinWidth = 600.0,
			MinHeight = 400.0,
			Content = grid,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = System.Windows.Application.Current.MainWindow
		};
		window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesignPaper");
		button2.Click += delegate
		{
			window.Close();
		};
		button.Click += delegate
		{
			source.Text = editor.Text;
			node.Parameters["sqlCommand"] = editor.Text;
			node.RaiseSummaryChanged();
			window.Close();
		};
		window.ShowDialog();
	}

	private static void ShowHtmlEditor(StepNodeViewModel node, System.Windows.Controls.TextBox source)
	{
		System.Windows.Controls.TextBox editor = new System.Windows.Controls.TextBox
		{
			Text = source.Text,
			AcceptsReturn = true,
			AcceptsTab = true,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New"),
			FontSize = 13.5,
			Padding = new Thickness(12.0)
		};
		editor.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "MaterialDesignBody");
		editor.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesignPaper");
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = Loc.T("Lưu nội dung", "Save HTML", "저장"),
			MinWidth = 110.0,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Background = Brush("#0288D1"),
			Foreground = Brush("White"),
			FontWeight = FontWeights.SemiBold
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = Loc.T("Hủy", "Cancel", "취소"),
			MinWidth = 90.0
		};
		WrapPanel toolbar = new WrapPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		AddSnippetButton("<b> " + Loc.T("In đậm", "Bold", "굵게"), "<b>CONTENT</b>");
		AddSnippetButton("<p> " + Loc.T("Đoạn văn", "Paragraph", "단락"), "<p>CONTENT</p>\n");
		AddSnippetButton("<br/> " + Loc.T("Xuống dòng", "Break", "줄바꿈"), "<br/>\n");
		AddSnippetButton("<table> " + Loc.T("Bảng mẫu", "Table", "표"), "<table border=\"1\" cellpadding=\"6\" style=\"border-collapse:collapse;\">\n  <tr><th>Header 1</th><th>Header 2</th></tr>\n  <tr><td>Data 1</td><td>Data 2</td></tr>\n</table>\n");
		AddSnippetButton("{{variable}}", "{{variable}}", 2);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(button2);
		stackPanel.Children.Add(button);
		Grid grid = new Grid
		{
			Margin = new Thickness(14.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		Grid.SetRow(toolbar, 0);
		Grid.SetRow(editor, 1);
		Grid.SetRow(stackPanel, 2);
		grid.Children.Add(toolbar);
		grid.Children.Add(editor);
		grid.Children.Add(stackPanel);
		Window window = new Window
		{
			Title = Loc.T("Soạn thảo nội dung Email (HTML)", "HTML Email Editor", "HTML 이메일 편집기"),
			Width = 900.0,
			Height = 650.0,
			MinWidth = 600.0,
			MinHeight = 400.0,
			Content = grid,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = System.Windows.Application.Current.MainWindow
		};
		window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "MaterialDesignPaper");
		button2.Click += delegate
		{
			window.Close();
		};
		button.Click += delegate
		{
			source.Text = editor.Text;
			node.Parameters["body"] = editor.Text;
			node.RaiseSummaryChanged();
			window.Close();
		};
		window.ShowDialog();
		void AddSnippetButton(string label, string snippet, int cursorOffset = 0)
		{
			System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
			{
				Content = label,
				Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 4.0),
				Height = 26.0,
				FontSize = 11.0,
				Background = Brush("#1E293B"),
				Foreground = Brush("#90CAF9"),
				BorderBrush = Brush("#334155"),
				BorderThickness = new Thickness(1.0),
				Cursor = System.Windows.Input.Cursors.Hand
			};
			button3.Click += delegate
			{
				int selectionStart = editor.SelectionStart;
				string obj = editor.Text ?? "";
				int selectionLength = editor.SelectionLength;
				string text = obj.Substring(selectionStart, selectionLength);
				string text2 = snippet;
				if (snippet.Contains("CONTENT"))
				{
					string newValue = (string.IsNullOrEmpty(text) ? "..." : text);
					text2 = snippet.Replace("CONTENT", newValue);
				}
				editor.SelectedText = text2;
				editor.SelectionStart = selectionStart + text2.Length - cursorOffset;
				editor.SelectionLength = 0;
				editor.Focus();
			};
			toolbar.Children.Add(button3);
		}
	}

	private void BuildRunCommandForm(StepNodeViewModel node)
	{
		BuildCombo(node, "shell", "Shell", new string[3] { "cmd", "powershell", "bash" });
		TrackHelpField("command", "Command");
		AddLabel("Command");
		AddHint("Enter the command to run. Supports {{variable}}.");
		System.Windows.Controls.TextBox textBox = MakeTextBox(node, "command", multiline: true);
		textBox.MinLines = 5;
		textBox.MaxLines = 16;
		textBox.FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New");
		ParamsPanel.Children.Add(textBox);
		BuildField(node, "workingDirectory", "Working directory");
		AddLabel("Result variables");
		AddHint("outputVariable = stdout  |  errorVariable = stderr  |  exitCodeVariable = exit code");
		BuildField(node, "outputVariable", "  → stdout → outputVariable");
		BuildField(node, "errorVariable", "  → stderr → errorVariable");
		BuildField(node, "exitCodeVariable", "  → exit code → exitCodeVariable");
		BuildToggleField(node, "failOnError", "Stop if exit code ≠ 0 (failOnError)");
	}

	private void BuildRunScriptForm(StepNodeViewModel node)
	{
		AddLabel("C# Script");
		AddHint("API: Get(\"var\") | Set(\"var\", value) | Variables dict\nFinal return value → outputVariable");
		System.Windows.Controls.TextBox textBox = MakeTextBox(node, "script", multiline: true);
		textBox.MinLines = 10;
		textBox.MaxLines = 30;
		textBox.FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New");
		textBox.FontSize = 12.0;
		ParamsPanel.Children.Add(textBox);
		BuildField(node, "outputVariable", "Save return value to variable (outputVariable)");
	}

	private void BuildOpenEdgeForm(StepNodeViewModel node)
	{
		BuildInfo("Automatic: Kill all Edge → Open Edge → Wait for the window → Maximize if not already.");
		BuildField(node, "url", "URL to open on launch (leave empty = New Tab)");
		BuildToggleField(node, "killExisting", "Kill running Edge processes before opening");
		BuildInfo("Window wait timeout: up to 10 seconds.\nAfter opening, the Edge window is brought to the foreground.");
	}

	private void BuildTryCatchFinallyForm(StepNodeViewModel node)
	{
		BuildInfo("How it works: Try Job runs first. If Try fails, Catch Job runs. Finally Job always runs last. Enter the Job name from the library, no .json extension needed.");
		BuildField(node, "tryJob", "1. Try Job — main job to protect");
		BuildInfo("Required. If all steps succeed, Catch is skipped and it goes straight to Finally.");
		BuildField(node, "catchJob", "2. Catch Job — runs when Try fails");
		BuildInfo("Optional. Catch can log, take screenshots, send email or restore state.\nIn Catch use {{lastError}} for the error content and {{failedStep}} for the failing step name.");
		BuildField(node, "finallyJob", "3. Finally Job — always runs last");
		BuildInfo("Optional. Use it to close apps, close the browser, save logs or free resources, whether Try succeeded or failed.");
		BuildField(node, "errorVariable", "Variable to store the error content");
		BuildField(node, "failedStepVariable", "Variable to store the failing step name");
		BuildField(node, "successVariable", "Variable to store the Try result (true/false)");
		BuildInfo("Defaults: {{lastError}}, {{failedStep}}, {{trySucceeded}}. Child jobs share variables with the parent job.");
	}

	private void BuildCallJobForm(StepNodeViewModel node)
	{
		AddLabel("Job name in the library");
		AddHint("Enter the job file name (no .json needed). Supports {{variable}} to choose a job dynamically.");
		System.Windows.Controls.TextBox textBox = MakeTextBox(node, "jobName");
		textBox.MinHeight = 38.0;
		ParamsPanel.Children.Add(textBox);
		AddHint("The child job inherits variables from the parent.\nIf the child job fails, this step fails (use ContinueOnError to skip).");
	}

	private void BuildTypeTextForm(StepNodeViewModel node)
	{
		BuildTargetForm(node);
		BuildSep();
		EnsureParam(node, "text", "");
		TrackHelpField("text", "Text to Type");
		AddLabel("Text to Type");
		System.Windows.Controls.TextBox textBox = MakeTextBox(node, "text");
		ParamsPanel.Children.Add(textBox);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 6.0),
			LastChildFill = false
		};
		object value;
		bool flag = node.Parameters.TryGetValue("text", out value) && value != null && value.ToString()?.Contains("{{") == true;
		System.Windows.Controls.Button advanceBtn = new System.Windows.Controls.Button
		{
			Content = "⚡ Advance",
			Height = 28.0,
			MinWidth = 100.0,
			Padding = new Thickness(12.0, 3.0, 12.0, 3.0),
			FontSize = 11.5,
			FontWeight = FontWeights.Bold,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			Background = (flag ? Brush("#2563EB") : Brush("#1E293B")),
			Foreground = (flag ? Brush("#FFFFFF") : Brush("#38BDF8")),
			BorderBrush = (flag ? Brush("#3B82F6") : Brush("#334155")),
			BorderThickness = new Thickness(1.0),
			ToolTip = "Show/hide multi-line expression editor"
		};
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udccb List etc.",
			Height = 28.0,
			MinWidth = 100.0,
			Padding = new Thickness(12.0, 3.0, 12.0, 3.0),
			FontSize = 11.5,
			FontWeight = FontWeights.Bold,
			Background = Brush("#1E293B"),
			Foreground = Brush("#00E5FF"),
			BorderBrush = Brush("#334155"),
			BorderThickness = new Thickness(1.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			ToolTip = "Open expression reference cheat sheet & live test workbench"
		};
		DockPanel.SetDock(advanceBtn, Dock.Left);
		DockPanel.SetDock(button, Dock.Left);
		dockPanel.Children.Add(advanceBtn);
		dockPanel.Children.Add(button);
		ParamsPanel.Children.Add(dockPanel);
		StackPanel advancePanel = new StackPanel
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0),
			Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible)
		};
		advanceBtn.Click += delegate
		{
			if (advancePanel.Visibility == Visibility.Visible)
			{
				advancePanel.Visibility = Visibility.Collapsed;
				advanceBtn.Background = Brush("#1E293B");
				advanceBtn.Foreground = Brush("#38BDF8");
				advanceBtn.BorderBrush = Brush("#334155");
			}
			else
			{
				advancePanel.Visibility = Visibility.Visible;
				advanceBtn.Background = Brush("#2563EB");
				advanceBtn.Foreground = Brush("#FFFFFF");
				advanceBtn.BorderBrush = Brush("#3B82F6");
			}
		};
		TextBlock element = new TextBlock
		{
			Text = "Multi-line Expression Editor (Click 'List etc.' for all syntax examples & live tester):",
			Foreground = Brush("#94A3B8"),
			FontSize = 10.5,
			Margin = new Thickness(2.0, 0.0, 0.0, 6.0),
			TextWrapping = TextWrapping.Wrap
		};
		advancePanel.Children.Add(element);
		System.Windows.Controls.TextBox exprBox = new System.Windows.Controls.TextBox
		{
			Text = textBox.Text,
			MinHeight = 85.0,
			MaxHeight = 180.0,
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Foreground = Brush("#FFFFFF"),
			Background = Brush("#0F172A"),
			BorderBrush = Brush("#3B82F6"),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New, monospace"),
			FontSize = 12.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		bool isSyncing = false;
		exprBox.TextChanged += delegate
		{
			if (!isSyncing)
			{
				isSyncing = true;
				textBox.Text = exprBox.Text;
				node.Parameters["text"] = exprBox.Text;
				node.RaiseSummaryChanged();
				isSyncing = false;
			}
		};
		textBox.TextChanged += delegate
		{
			if (!isSyncing)
			{
				isSyncing = true;
				exprBox.Text = textBox.Text;
				isSyncing = false;
			}
		};
		advancePanel.Children.Add(exprBox);
		DockPanel dockPanel2 = new DockPanel
		{
			LastChildFill = false,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "\ud83e\uddea Test Expression",
			Height = 28.0,
			Padding = new Thickness(14.0, 2.0, 14.0, 2.0),
			Background = Brush("#2563EB"),
			Foreground = Brush("#FFFFFF"),
			BorderBrush = Brush("#3B82F6"),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			ToolTip = "Evaluate expression with sample variables context"
		};
		button2.Click += delegate
		{
			TestExpression(exprBox.Text, node);
		};
		DockPanel.SetDock(button2, Dock.Left);
		dockPanel2.Children.Add(button2);
		System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udccb Open List etc.",
			Height = 28.0,
			Padding = new Thickness(12.0, 2.0, 12.0, 2.0),
			Background = Brush("#1E293B"),
			Foreground = Brush("#00E5FF"),
			BorderBrush = Brush("#334155"),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			ToolTip = "Open expression reference cheat sheet & live test workbench"
		};
		button3.Click += delegate
		{
			ShowDateTimeReferencePopup(textBox, exprBox);
		};
		DockPanel.SetDock(button3, Dock.Left);
		dockPanel2.Children.Add(button3);
		advancePanel.Children.Add(dockPanel2);
		ParamsPanel.Children.Add(advancePanel);
		button.Click += delegate
		{
			ShowDateTimeReferencePopup(textBox, exprBox);
		};
		EnsureParam(node, "inputMethod", "Auto");
		BuildCombo(node, "inputMethod", Loc.T("Phương thức nhập (Auto ưu tiên FlaUI ValuePattern khi có selector UIAutomation)", "Input Method (Auto prefers FlaUI ValuePattern for UIAutomation targets)", "입력 방식 (Auto는 UIAutomation 대상에 FlaUI ValuePattern 우선 사용)"), new string[4] { "Auto", "UIAutomation", "Paste", "Typing" });
		BuildToggleField(node, "clearFirst", "Clear Before Typing / Xóa ô nhập trước khi đưa vào");
		BuildField(node, "typingDelay", "Delay (ms)");
		BuildToggleField(node, "pressEnter", "Press Enter After Typing (Nhấn Enter 1 lần sau khi nhận xong)");
	}

	private void TestExpression(string expressionText, StepNodeViewModel node)
	{
		if (string.IsNullOrWhiteSpace(expressionText))
		{
			System.Windows.MessageBox.Show("Please enter an expression to test.", "Expression Test", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return;
		}
		Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		WorkflowEditorViewModel workflowEditorViewModel = base.DataContext as WorkflowEditorViewModel;
		if (workflowEditorViewModel?.Workflow?.Variables != null)
		{
			foreach (WorkflowVariable variable in workflowEditorViewModel.Workflow.Variables)
			{
				dictionary[variable.Name] = variable.DefaultValue;
			}
		}
		if (!dictionary.ContainsKey("username"))
		{
			dictionary["username"] = "admin";
		}
		if (!dictionary.ContainsKey("orderId"))
		{
			dictionary["orderId"] = "ORD-2026-99";
		}
		if (!dictionary.ContainsKey("name"))
		{
			dictionary["name"] = "John Doe";
		}
		if (!dictionary.ContainsKey("price"))
		{
			dictionary["price"] = 250;
		}
		if (!dictionary.ContainsKey("quantity"))
		{
			dictionary["quantity"] = 4;
		}
		if (!dictionary.ContainsKey("age"))
		{
			dictionary["age"] = 20;
		}
		try
		{
			string text = expressionText;
			if (!text.Contains("{{") && !text.Contains("}}"))
			{
				text = "{{ " + expressionText + " }}";
			}
			string text2 = ExpressionEvaluator.EvaluateTemplate(text, dictionary);
			System.Windows.MessageBox.Show(text2, "Test Result", MessageBoxButton.OK, text2.StartsWith("[Error:") ? MessageBoxImage.Exclamation : MessageBoxImage.Asterisk);
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show("Error: " + ex.Message, "Test Result", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void ShowDateTimeReferencePopup(System.Windows.Controls.TextBox textBox, System.Windows.Controls.TextBox exprBox)
	{
		Window win = new Window
		{
			Title = "Date & Time Expressions Reference (List etc.)",
			Width = 720.0,
			Height = 640.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this),
			Background = Brush("#0F172A"),
			Foreground = Brush("#FFFFFF"),
			ResizeMode = ResizeMode.CanResizeWithGrip
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(16.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "\ud83d\udcc5 Date & Time Expressions Reference",
			FontSize = 15.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#00E5FF")
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Test expressions directly below or click 'Insert' to add into your editor.",
			FontSize = 11.0,
			Foreground = Brush("#94A3B8"),
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		grid.Children.Add(stackPanel);
		Border border = new Border
		{
			Background = Brush("#1E293B"),
			BorderBrush = Brush("#3B82F6"),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(12.0, 10.0, 12.0, 10.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		Grid.SetRow(border, 1);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "\ud83e\uddea Interactive Expression Tester",
			FontSize = 12.5,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#00E5FF"),
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		});
		System.Windows.Controls.TextBox testInput = new System.Windows.Controls.TextBox
		{
			Text = ((!string.IsNullOrWhiteSpace(exprBox.Text)) ? exprBox.Text : "{{ today() }}"),
			MinHeight = 32.0,
			Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
			Background = Brush("#0F172A"),
			Foreground = Brush("#FFFFFF"),
			BorderBrush = Brush("#334155"),
			BorderThickness = new Thickness(1.0),
			FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace"),
			FontSize = 12.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		stackPanel2.Children.Add(testInput);
		Grid grid2 = new Grid();
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		StackPanel stackPanel3 = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83e\uddea Test",
			Height = 28.0,
			Padding = new Thickness(12.0, 2.0, 12.0, 2.0),
			Background = Brush("#2563EB"),
			Foreground = Brush("#FFFFFF"),
			FontWeight = FontWeights.Bold,
			FontSize = 11.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			ToolTip = "Evaluate this expression immediately"
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udce5 Insert into Step",
			Height = 28.0,
			Padding = new Thickness(10.0, 2.0, 10.0, 2.0),
			Background = Brush("#059669"),
			Foreground = Brush("#FFFFFF"),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			ToolTip = "Apply current expression to Text to Type"
		};
		stackPanel3.Children.Add(button);
		stackPanel3.Children.Add(button2);
		Grid.SetColumn(stackPanel3, 0);
		grid2.Children.Add(stackPanel3);
		Border border2 = new Border
		{
			Background = Brush("#0F172A"),
			BorderBrush = Brush("#10B981"),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			MinHeight = 28.0
		};
		TextBlock resultText = new TextBlock
		{
			Text = "Result: ",
			Foreground = Brush("#34D399"),
			FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace"),
			FontSize = 11.5,
			FontWeight = FontWeights.Bold,
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		border2.Child = resultText;
		Grid.SetColumn(border2, 1);
		grid2.Children.Add(border2);
		stackPanel2.Children.Add(grid2);
		border.Child = stackPanel2;
		grid.Children.Add(border);
		System.Windows.Controls.TextBox searchBox = new System.Windows.Controls.TextBox
		{
			Height = 28.0,
			Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
			Background = Brush("#1E293B"),
			Foreground = Brush("#FFFFFF"),
			BorderBrush = Brush("#334155"),
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0),
			FontSize = 11.0
		};
		Grid.SetRow(searchBox, 2);
		grid.Children.Add(searchBox);
		ScrollViewer scrollViewer = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};
		Grid.SetRow(scrollViewer, 3);
		StackPanel itemsPanel = new StackPanel();
		scrollViewer.Content = itemsPanel;
		grid.Children.Add(scrollViewer);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		Grid.SetRow(dockPanel, 4);
		TextBlock statusText = new TextBlock
		{
			Foreground = Brush("#34D399"),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		DockPanel.SetDock(statusText, Dock.Left);
		dockPanel.Children.Add(statusText);
		System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
		{
			Content = "Close",
			Width = 75.0,
			Height = 26.0,
			Background = Brush("#334155"),
			Foreground = Brush("#FFFFFF"),
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand
		};
		button3.Click += delegate
		{
			win.Close();
		};
		DockPanel.SetDock(button3, Dock.Right);
		dockPanel.Children.Add(button3);
		grid.Children.Add(dockPanel);
		button.Click += delegate
		{
			ExecuteWorkbenchTest(testInput.Text);
		};
		testInput.TextChanged += delegate
		{
			ExecuteWorkbenchTest(testInput.Text);
		};
		ExecuteWorkbenchTest(testInput.Text);
		button2.Click += delegate
		{
			exprBox.Text = testInput.Text;
			textBox.Text = testInput.Text;
			statusText.Text = "Applied expression to Step!";
		};
		List<(string Label, string Code, string Desc)> refItems = new List<(string, string, string)>
		{
			("Today", "{{ today() }}", "Current date formatted as yyyy-MM-dd"),
			("Today (Custom Format)", "{{ now(\"dd/MM/yyyy\") }}", "Current date formatted as dd/MM/yyyy"),
			("Current Date & Time", "{{ now() }}", "Full timestamp: yyyy-MM-dd HH:mm:ss"),
			("Current Time", "{{ time() }}", "Current time formatted as HH:mm:ss"),
			("Timestamp for Filename", "{{ now(\"yyyyMMdd_HHmmss\") }}", "Timestamp string safe for filenames"),
			("Yesterday", "{{ yesterday() }}", "Previous day date (yyyy-MM-dd)"),
			("Yesterday (Custom Format)", "{{ yesterday(\"dd/MM/yyyy\") }}", "Previous day formatted as dd/MM/yyyy"),
			("Tomorrow", "{{ tomorrow() }}", "Next day date (yyyy-MM-dd)"),
			("Tomorrow (Custom Format)", "{{ tomorrow(\"dd/MM/yyyy\") }}", "Next day formatted as dd/MM/yyyy"),
			("Last Week", "{{ last_week() }}", "Date exactly 7 days before today"),
			("Next Week", "{{ next_week() }}", "Date exactly 7 days after today"),
			("Next Monday", "{{ next_monday() }}", "Date of the upcoming Monday (next week)"),
			("Next Monday (Custom Format)", "{{ next_monday(\"dd/MM/yyyy\") }}", "Upcoming Monday formatted as dd/MM/yyyy"),
			("Last Monday", "{{ last_monday() }}", "Date of the previous Monday"),
			("Next Specific Day of Week", "{{ next_day(\"Friday\") }}", "Date of the upcoming Friday (any day name)"),
			("Date Add Days", "{{ date_add(3, \"days\") }}", "Date 3 days from today (use negative for past)"),
			("Date Subtract Days", "{{ date_add(-5, \"days\") }}", "Date 5 days before today"),
			("Date Add Months", "{{ date_add(1, \"months\") }}", "Date 1 month from today"),
			("Date Subtract Months", "{{ date_add(-1, \"months\") }}", "Date 1 month before today"),
			("Date Add Years", "{{ date_add(1, \"years\") }}", "Date 1 year from today"),
			("Workflow Variable (Username)", "{{ variables.username }}", "Read username variable from workflow context"),
			("Workflow Variable (Order ID)", "{{ variables.orderId }}", "Read orderId variable from workflow context"),
			("Workflow Variable (Short Syntax)", "{{ username }}", "Short variable syntax without variables. prefix"),
			("Random Integer", "{{ random(1, 100) }}", "Generate random integer between min and max inclusive"),
			("Random UUID / GUID", "{{ uuid() }}", "Generate unique UUID v4 identifier string"),
			("Environment Variable (HOME)", "{{ env(\"HOME\") }}", "Read system environment variable HOME or USERPROFILE"),
			("Environment Variable (USERNAME)", "{{ env(\"USERNAME\") }}", "Read current operating system user name"),
			("Uppercase String", "{{ upper(variables.name) }}", "Convert text to UPPERCASE"),
			("Lowercase String", "{{ lower(variables.name) }}", "Convert text to lowercase"),
			("Trim String", "{{ trim(variables.name) }}", "Remove leading and trailing whitespace"),
			("String Length", "{{ length(variables.name) }}", "Return character count of text"),
			("Multiply Variables", "{{ variables.price * variables.quantity }}", "Multiply numeric variables price and quantity"),
			("Arithmetic Calculation", "{{ 100 + 25 * 4 }}", "Evaluate arithmetic expression with operator precedence"),
			("Divide Numbers", "{{ variables.total / 10 }}", "Divide total by 10"),
			("String Concatenation", "{{ \"Invoice: \" + variables.orderId }}", "Concatenate strings together"),
			("Logic Check (Greater or Equal)", "{{ variables.age >= 18 }}", "Check if age is greater than or equal to 18 (returns true/false)"),
			("Equality Comparison", "{{ variables.status == \"ACTIVE\" }}", "Check if status equals ACTIVE (returns true/false)"),
			("Inequality Comparison", "{{ variables.count != 0 }}", "Check if count is not zero"),
			("Logical AND Condition", "{{ variables.age >= 18 && variables.isVerified }}", "Combine conditions with logical AND"),
			("Logical OR Condition", "{{ variables.role == \"Admin\" || variables.role == \"Manager\" }}", "Combine conditions with logical OR")
		};
		searchBox.TextChanged += delegate
		{
			Populate(searchBox.Text);
		};
		Populate("");
		win.Content = grid;
		win.ShowDialog();
		void ExecuteWorkbenchTest(string expr)
		{
			if (string.IsNullOrWhiteSpace(expr))
			{
				resultText.Text = "Result: [Empty expression]";
				resultText.Foreground = Brush("#94A3B8");
				return;
			}
			try
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
				WorkflowEditorViewModel workflowEditorViewModel = base.DataContext as WorkflowEditorViewModel;
				if (workflowEditorViewModel?.Workflow?.Variables != null)
				{
					foreach (WorkflowVariable variable in workflowEditorViewModel.Workflow.Variables)
					{
						dictionary[variable.Name] = variable.DefaultValue;
					}
				}
				if (!dictionary.ContainsKey("username"))
				{
					dictionary["username"] = "admin";
				}
				if (!dictionary.ContainsKey("orderId"))
				{
					dictionary["orderId"] = "ORD-2026-99";
				}
				if (!dictionary.ContainsKey("name"))
				{
					dictionary["name"] = "John Doe";
				}
				if (!dictionary.ContainsKey("price"))
				{
					dictionary["price"] = 250;
				}
				if (!dictionary.ContainsKey("quantity"))
				{
					dictionary["quantity"] = 4;
				}
				if (!dictionary.ContainsKey("age"))
				{
					dictionary["age"] = 20;
				}
				string text = expr;
				if (!text.Contains("{{") && !text.Contains("}}"))
				{
					text = "{{ " + expr + " }}";
				}
				string text2 = ExpressionEvaluator.EvaluateTemplate(text, dictionary);
				if (text2.StartsWith("[Error:"))
				{
					resultText.Text = "Error: " + text2;
					resultText.Foreground = Brush("#EF4444");
				}
				else
				{
					resultText.Text = "Result: " + text2;
					resultText.Foreground = Brush("#34D399");
				}
			}
			catch (Exception ex)
			{
				resultText.Text = "Error: " + ex.Message;
				resultText.Foreground = Brush("#EF4444");
			}
		}
		void Populate(string filter)
		{
			itemsPanel.Children.Clear();
			foreach (var item3 in (List<(string, string, string)>)(string.IsNullOrWhiteSpace(filter) ? ((IList)refItems) : ((IList)refItems.Where<(string, string, string)>(((string Label, string Code, string Desc) i) => i.Label.Contains(filter, StringComparison.OrdinalIgnoreCase) || i.Code.Contains(filter, StringComparison.OrdinalIgnoreCase) || i.Desc.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList())))
			{
				string item = item3.Item1;
				string code = item3.Item2;
				string item2 = item3.Item3;
				Border border3 = new Border
				{
					Background = Brush("#1E293B"),
					BorderBrush = Brush("#334155"),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(6.0),
					Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
				};
				Grid grid3 = new Grid
				{
					ColumnDefinitions = 
					{
						new ColumnDefinition
						{
							Width = new GridLength(1.0, GridUnitType.Star)
						},
						new ColumnDefinition
						{
							Width = GridLength.Auto
						}
					}
				};
				StackPanel stackPanel4 = new StackPanel
				{
					Children = { (UIElement)new TextBlock
					{
						Text = item,
						Foreground = Brush("#FFFFFF"),
						FontWeight = FontWeights.SemiBold,
						FontSize = 11.5
					} }
				};
				StackPanel stackPanel5 = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal,
					Margin = new Thickness(0.0, 3.0, 0.0, 2.0)
				};
				stackPanel5.Children.Add(new TextBlock
				{
					Text = code,
					Foreground = Brush("#38BDF8"),
					FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace"),
					FontWeight = FontWeights.Bold,
					FontSize = 11.5,
					Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
				});
				string text = "";
				try
				{
					text = ExpressionEvaluator.EvaluateTemplate(code, null);
				}
				catch
				{
				}
				if (!string.IsNullOrEmpty(text))
				{
					Border border4 = new Border
					{
						Background = Brush("#064E3B"),
						BorderBrush = Brush("#059669"),
						BorderThickness = new Thickness(1.0),
						CornerRadius = new CornerRadius(3.0),
						Padding = new Thickness(5.0, 1.0, 5.0, 1.0)
					};
					border4.Child = new TextBlock
					{
						Text = "Result: " + text,
						Foreground = Brush("#34D399"),
						FontSize = 9.5,
						FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace")
					};
					stackPanel5.Children.Add(border4);
				}
				stackPanel4.Children.Add(stackPanel5);
				stackPanel4.Children.Add(new TextBlock
				{
					Text = item2,
					Foreground = Brush("#94A3B8"),
					FontSize = 10.0
				});
				grid3.Children.Add(stackPanel4);
				StackPanel stackPanel6 = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal,
					VerticalAlignment = VerticalAlignment.Center
				};
				Grid.SetColumn(stackPanel6, 1);
				System.Windows.Controls.Button button4 = new System.Windows.Controls.Button
				{
					Content = "Insert",
					Height = 24.0,
					Padding = new Thickness(8.0, 1.0, 8.0, 1.0),
					Background = Brush("#059669"),
					Foreground = Brush("#FFFFFF"),
					BorderThickness = new Thickness(0.0),
					FontSize = 10.0,
					FontWeight = FontWeights.SemiBold,
					Cursor = System.Windows.Input.Cursors.Hand,
					Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
					ToolTip = "Insert into editor & workbench"
				};
				button4.Click += delegate
				{
					testInput.Text = code;
					ExecuteWorkbenchTest(code);
					int selectionStart = exprBox.SelectionStart;
					string text2 = exprBox.Text ?? "";
					exprBox.Text = text2.Insert(selectionStart, code);
					exprBox.SelectionStart = selectionStart + code.Length;
					textBox.Text = exprBox.Text;
					statusText.Text = "Inserted " + code + " into editor & workbench!";
				};
				stackPanel6.Children.Add(button4);
				System.Windows.Controls.Button button5 = new System.Windows.Controls.Button
				{
					Content = "Copy",
					Height = 24.0,
					Padding = new Thickness(8.0, 1.0, 8.0, 1.0),
					Background = Brush("#334155"),
					Foreground = Brush("#CFD8DC"),
					BorderThickness = new Thickness(0.0),
					FontSize = 10.0,
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Copy to clipboard"
				};
				button5.Click += delegate
				{
					if (ClipboardHelper.SetText(code))
					{
						statusText.Text = "Copied " + code + " to clipboard!";
					}
					else
					{
						statusText.Text = "Clipboard busy. Please try again.";
					}
				};
				stackPanel6.Children.Add(button5);
				grid3.Children.Add(stackPanel6);
				border3.Child = grid3;
				itemsPanel.Children.Add(border3);
			}
		}
	}

	private System.Windows.Controls.TextBox BuildField(StepNodeViewModel node, string key, string label, bool multiline = false)
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		System.Windows.Controls.TextBox textBox = MakeTextBox(node, key, multiline);
		ParamsPanel.Children.Add(textBox);
		return textBox;
	}

	private void BuildQuickField(StepNodeViewModel node, string key, string label, string[] options, string suffix = "")
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		System.Windows.Controls.TextBox delayBox = MakeTextBox(node, key);
		ParamsPanel.Children.Add(delayBox);
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = options.Length,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
			Margin = new Thickness(0.0, 5.0, 0.0, 0.0)
		};
		foreach (string option in options)
		{
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Content = (string.IsNullOrEmpty(suffix) ? option : (option + " " + suffix)),
				Height = 26.0,
				Padding = new Thickness(8.0, 1.0, 8.0, 1.0),
				Margin = new Thickness(2.0, 0.0, 2.0, 0.0),
				FontSize = 10.0,
				Cursor = System.Windows.Input.Cursors.Hand
			};
			button.Click += delegate
			{
				delayBox.Text = option;
			};
			uniformGrid.Children.Add(button);
		}
		ParamsPanel.Children.Add(uniformGrid);
	}

	private System.Windows.Controls.TextBox BuildVariableFieldWithCopy(StepNodeViewModel node, string key, string label, string defaultVarName)
	{
		EnsureParam(node, key, defaultVarName);
		TrackHelpField(key, label);
		AddLabel(label);
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(6.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		System.Windows.Controls.TextBox tb = MakeTextBox(node, key);
		Grid.SetColumn(tb, 0);
		grid.Children.Add(tb);
		System.Windows.Controls.Button copyBtn = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udccb " + Loc.T("Sao chép", "Copy", "복사"),
			ToolTip = Loc.T("Sao chép {{biến}} vào clipboard", "Copy {{variable}} to clipboard", "{{변수}}를 클립보드에 복사"),
			Height = 28.0,
			Padding = new Thickness(10.0, 0.0, 10.0, 0.0),
			Background = Brush("#1E293B"),
			BorderBrush = Brush("#38BDF8"),
			BorderThickness = new Thickness(1.0),
			Foreground = Brush("#38BDF8"),
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Cursor = System.Windows.Input.Cursors.Hand
		};
		copyBtn.Click += delegate
		{
			string text = tb.Text.Trim();
			if (string.IsNullOrEmpty(text))
			{
				text = defaultVarName;
			}
			ClipboardHelper.SetText((text.StartsWith("{{") && text.EndsWith("}}")) ? text : ("{{" + text + "}}"));
			copyBtn.Content = "✓ " + Loc.T("Đã chép!", "Copied!", "복사됨!");
			copyBtn.Foreground = Brush("#10B981");
			copyBtn.BorderBrush = Brush("#10B981");
			DispatcherTimer timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(1500.0)
			};
			timer.Tick += delegate
			{
				timer.Stop();
				copyBtn.Content = "\ud83d\udccb " + Loc.T("Sao chép", "Copy", "복사");
				copyBtn.Foreground = Brush("#38BDF8");
				copyBtn.BorderBrush = Brush("#38BDF8");
			};
			timer.Start();
		};
		Grid.SetColumn(copyBtn, 2);
		grid.Children.Add(copyBtn);
		ParamsPanel.Children.Add(grid);
		return tb;
	}

	private void BuildWaitImageVariablesAndOptions(StepNodeViewModel node, string pollingKey, string pollingLabel)
	{
		BuildSep();
		TextBlock element = new TextBlock
		{
			Text = "\ud83d\udccb " + Loc.T("BIẾN ĐẦU RA & SAO CHÉP (OUTPUT VARIABLES)", "OUTPUT & COPY VARIABLES", "출력 및 복사 변수"),
			FontSize = 11.5,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#38BDF8"),
			Margin = new Thickness(0.0, 6.0, 0.0, 8.0)
		};
		ParamsPanel.Children.Add(element);
		BuildVariableFieldWithCopy(node, "foundVariable", Loc.T("Biến lưu kết quả tìm kiếm (true/false)", "Result variable (true/false)", "결과 저장 변수 (true/false)"), (node.StepType == StepType.WaitUntil) ? "conditionMet" : "imageFound");
		BuildVariableFieldWithCopy(node, "outputVarX", Loc.T("Biến lưu tọa độ X tìm thấy (tùy chọn)", "Save found X coordinate to variable (optional)", "찾은 X 좌표 저장 변수 (선택)"), "foundX");
		BuildVariableFieldWithCopy(node, "outputVarY", Loc.T("Biến lưu tọa độ Y tìm thấy (tùy chọn)", "Save found Y coordinate to variable (optional)", "찾은 Y 좌표 저장 변수 (선택)"), "foundY");
		BuildVariableFieldWithCopy(node, "outputVarImage", Loc.T("Biến lưu ảnh chụp thực tế (base64)", "Save runtime captured image to variable", "런타임 캡처 이미지 저장 변수"), "lastCapturedImage");
		int count = ParamsPanel.Children.Count;
		BuildField(node, "threshold", Loc.T("Ngưỡng nhận diện (0.0–1.0, mặc định 0.85)", "Match threshold (0.0–1.0, default 0.85)", "인식 임계값 (0.0–1.0, 기본값 0.85)"));
		BuildField(node, pollingKey, pollingLabel);
		StackPanel stackPanel = new StackPanel();
		while (ParamsPanel.Children.Count > count)
		{
			UIElement element2 = ParamsPanel.Children[count];
			ParamsPanel.Children.RemoveAt(count);
			stackPanel.Children.Add(element2);
		}
		ParamsPanel.Children.Add(new Expander
		{
			Header = Loc.T("Tùy chọn nâng cao (Threshold & Polling)", "Advanced options (Threshold & Polling)", "고급 설정 (Threshold & Polling)"),
			IsExpanded = false,
			Content = stackPanel,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Foreground = Brush("#90A4AE")
		});
	}

	private void BuildImageNotFoundBehaviorForm(StepNodeViewModel node)
	{
		EnsureParam(node, "timeout", "5000");
		EnsureParam(node, "eventCase", "NotFound");
		EnsureParam(node, "imageFoundAction", "Continue");
		EnsureParam(node, "jumpToStepOnFound", "");
		EnsureParam(node, "imageNotFoundAction", "Error");
		EnsureParam(node, "jumpToStep", "");
		BuildSep();
		BuildQuickField(node, "timeout", Loc.T("Thời gian chờ tối đa (ms)", "Timeout (ms)", "최대 대기 시간(ms)"), new string[5] { "1000", "2000", "3000", "5000", "10000" }, "ms");
		string label = ((node.StepType == StepType.WaitUntil) ? Loc.T("Khi trạng thái điều kiện / ảnh là", "When condition / image is", "조건 / 이미지 상태가") : Loc.T("Khi trạng thái ảnh là", "When image is", "이미지 상태가"));
		BuildCombo(node, "eventCase", label, new string[2] { "NotFound", "Found" }).SelectionChanged += delegate
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				UpdatePropertiesPanel(node);
			});
		};
		string? a = node.Parameters.GetValueOrDefault("eventCase")?.ToString() ?? "NotFound";
		string label2 = Loc.T("Hành động tiếp theo", "Action", "다음 동작");
		if (string.Equals(a, "Found", StringComparison.OrdinalIgnoreCase))
		{
			string? obj = node.Parameters.GetValueOrDefault("imageFoundAction")?.ToString() ?? "Continue";
			if (obj == "Jump")
			{
				node.Parameters["imageFoundAction"] = "Jump Step";
			}
			if (obj == "Stop")
			{
				node.Parameters["imageFoundAction"] = "End";
			}
			BuildCombo(node, "imageFoundAction", label2, new string[4] { "Continue", "Error", "Jump Step", "End" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			string a2 = node.Parameters.GetValueOrDefault("imageFoundAction")?.ToString();
			if (string.Equals(a2, "Jump Step", StringComparison.OrdinalIgnoreCase) || string.Equals(a2, "Jump", StringComparison.OrdinalIgnoreCase))
			{
				BuildField(node, "jumpToStepOnFound", Loc.T("Số bước nhảy đến (Step Number)", "Jump to Step Number", "이동할 스텝 번호"));
			}
		}
		else
		{
			string? obj2 = node.Parameters.GetValueOrDefault("imageNotFoundAction")?.ToString() ?? "Error";
			if (obj2 == "Jump")
			{
				node.Parameters["imageNotFoundAction"] = "Jump Step";
			}
			if (obj2 == "Stop")
			{
				node.Parameters["imageNotFoundAction"] = "End";
			}
			if (obj2 == "Fail")
			{
				node.Parameters["imageNotFoundAction"] = "Error";
			}
			BuildCombo(node, "imageNotFoundAction", label2, new string[4] { "Error", "Continue", "Jump Step", "End" }).SelectionChanged += delegate
			{
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					UpdatePropertiesPanel(node);
				});
			};
			string a3 = node.Parameters.GetValueOrDefault("imageNotFoundAction")?.ToString();
			if (string.Equals(a3, "Jump Step", StringComparison.OrdinalIgnoreCase) || string.Equals(a3, "Jump", StringComparison.OrdinalIgnoreCase))
			{
				BuildField(node, "jumpToStep", Loc.T("Số bước nhảy đến (Step Number)", "Jump to Step Number", "이동할 스텝 번호"));
			}
		}
		BuildInfo(Loc.T("• Error: Dừng workflow và báo lỗi.\n• Continue: Chạy tiếp bước kế tiếp.\n• Jump Step: Nhảy đến số thứ tự Step chỉ định.\n• End: Kết thúc và hoàn thành Job ngay lập tức.", "• Error: Stop workflow with error.\n• Continue: Proceed to the next step.\n• Jump Step: Jump to specified Step Number.\n• End: Immediately complete and finish this Job.", "• Error: 오류 발생 및 워크플로 중단.\n• Continue: 다음 단계로 진행.\n• Jump Step: 지정한 스텝 번호로 이동.\n• End: 해당 Job을 즉시 정상 종료."));
	}

	private System.Windows.Controls.ComboBox BuildCombo(StepNodeViewModel node, string key, string label, string[] options)
	{
		if (!node.Parameters.ContainsKey(key))
		{
			node.Parameters[key] = ((options.Length != 0) ? options[0] : "");
		}
		TrackHelpField(key, label);
		AddLabel(label);
		System.Windows.Controls.ComboBox comboBox = new System.Windows.Controls.ComboBox
		{
			ItemsSource = options,
			SelectedItem = node.Parameters[key]?.ToString(),
			Foreground = Brush("#FFFFFF"),
			Background = Brush("#0D1117"),
			BorderBrush = Brush("#334155"),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			Tag = key
		};
		comboBox.SelectionChanged += delegate(object s, SelectionChangedEventArgs _)
		{
			if (s is System.Windows.Controls.ComboBox { Tag: string tag } comboBox2)
			{
				node.Parameters[tag] = comboBox2.SelectedItem?.ToString();
				node.RaiseSummaryChanged();
			}
		};
		ParamsPanel.Children.Add(comboBox);
		return comboBox;
	}

	private System.Windows.Controls.ComboBox BuildEditableVariableCombo(StepNodeViewModel node, string key, string label, string defaultValue, string[] options)
	{
		EnsureParam(node, key, defaultValue);
		System.Windows.Controls.ComboBox cb = BuildCombo(node, key, label, options);
		cb.IsEditable = true;
		string text = node.Parameters[key]?.ToString() ?? defaultValue;
		if (text.StartsWith("{{", StringComparison.Ordinal) && text.EndsWith("}}", StringComparison.Ordinal))
		{
			string text2 = text;
			text = text2.Substring(2, text2.Length - 2 - 2).Trim();
		}
		node.Parameters[key] = text;
		cb.Text = text;
		cb.IsTextSearchEnabled = false;
		cb.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, (TextChangedEventHandler)delegate
		{
			node.Parameters[key] = cb.Text;
			node.RaiseSummaryChanged();
		}, handledEventsToo: true);
		return cb;
	}

	private void BuildComPortField(StepNodeViewModel node, string label)
	{
		EnsureParam(node, "portName", "");
		TrackHelpField("portName", label);
		AddLabel(label);
		System.Windows.Controls.ComboBox cb = new System.Windows.Controls.ComboBox
		{
			IsEditable = true,
			ItemsSource = SerialPortExecutor.GetAvailablePorts(),
			Text = (node.Parameters["portName"]?.ToString() ?? ""),
			Foreground = Brush("#FFFFFF"),
			Background = Brush("#0D1117"),
			BorderBrush = Brush("#334155"),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0)
		};
		cb.DropDownOpened += delegate
		{
			string text = cb.Text;
			cb.ItemsSource = SerialPortExecutor.GetAvailablePorts();
			cb.Text = text;
		};
		cb.SelectionChanged += delegate
		{
			Save((cb.SelectedItem ?? cb.Text)?.ToString());
		};
		cb.LostFocus += delegate
		{
			Save(cb.Text);
		};
		ParamsPanel.Children.Add(cb);
		void Save(string? value)
		{
			node.Parameters["portName"] = value ?? "";
			node.RaiseSummaryChanged();
		}
	}

	private void BuildExcelSelectButton(StepNodeViewModel node)
	{
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "Select cells / range...",
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Padding = new Thickness(10.0, 6.0, 10.0, 6.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
			ToolTip = "Open the workbook preview and drag across the cells to read"
		};
		TextBlock progressLabel = new TextBlock
		{
			Text = "Loading workbook...",
			Foreground = Brush("#1557A0"),
			Margin = new Thickness(0.0, 6.0, 0.0, 2.0),
			Visibility = Visibility.Collapsed
		};
		System.Windows.Controls.ProgressBar progressBar = new System.Windows.Controls.ProgressBar
		{
			Height = 6.0,
			IsIndeterminate = true,
			Foreground = Brush("#2F80ED"),
			Background = Brush("#D7E0EA"),
			Visibility = Visibility.Collapsed
		};
		button.Click += async delegate
		{
			await OpenExcelRangePicker(node, button, progressBar, progressLabel);
		};
		ParamsPanel.Children.Add(button);
		ParamsPanel.Children.Add(progressLabel);
		ParamsPanel.Children.Add(progressBar);
	}

	private async Task OpenExcelRangePicker(StepNodeViewModel node, System.Windows.Controls.Button button, System.Windows.Controls.ProgressBar progressBar, TextBlock progressLabel)
	{
		string filePath = P("filePath");
		if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
		{
			Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = "Excel Workbook (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|All Files (*.*)|*.*",
				Title = "Select Excel workbook"
			};
			if (openFileDialog.ShowDialog() != true)
			{
				return;
			}
			filePath = openFileDialog.FileName;
			node.Parameters["filePath"] = filePath;
		}
		string readMode = P("readMode", "Table");
		string initialSheet = P("sheetName");
		button.IsEnabled = false;
		progressLabel.Text = "Loading workbook preview...";
		progressLabel.Visibility = Visibility.Visible;
		progressBar.Visibility = Visibility.Visible;
		(List<string> Sheets, string SheetName, int FirstRow, int FirstColumn, int ColumnCount, List<List<string?>> Values) workbookData;
		try
		{
			workbookData = await Task.Run(() => LoadExcelPreview(filePath, initialSheet));
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show("Unable to read the Excel file.\n" + ex.Message, "Select Excel range", MessageBoxButton.OK, MessageBoxImage.Hand);
			return;
		}
		finally
		{
			progressBar.Visibility = Visibility.Collapsed;
			progressLabel.Visibility = Visibility.Collapsed;
			button.IsEnabled = true;
		}
		if (workbookData.Sheets.Count == 0)
		{
			System.Windows.MessageBox.Show("The workbook has no worksheet.", "Select Excel range", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			return;
		}
		System.Windows.Controls.ComboBox sheetPicker = new System.Windows.Controls.ComboBox
		{
			ItemsSource = workbookData.Sheets,
			SelectedItem = workbookData.SheetName,
			MinWidth = 180.0,
			Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			Background = System.Windows.Media.Brushes.White,
			Foreground = System.Windows.Media.Brushes.Black,
			BorderBrush = Brush("#B8C4D0")
		};
		TextBlock element = new TextBlock
		{
			Text = "Mode: " + readMode,
			Foreground = System.Windows.Media.Brushes.Black,
			VerticalAlignment = VerticalAlignment.Center
		};
		System.Windows.Controls.CheckBox headerToggle = new System.Windows.Controls.CheckBox
		{
			Content = "First selected row is header",
			IsChecked = !P("hasHeader", "true").Equals("false", StringComparison.OrdinalIgnoreCase),
			Foreground = System.Windows.Media.Brushes.Black,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0)
		};
		if (readMode.Equals("Cell", StringComparison.OrdinalIgnoreCase))
		{
			headerToggle.Visibility = Visibility.Collapsed;
		}
		TextBlock status = new TextBlock
		{
			Text = "Drag from the first cell to the last cell. No selection = cancel.",
			Foreground = Brush("#1557A0"),
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 8.0, 0.0, 8.0)
		};
		DataGrid grid = new DataGrid
		{
			AutoGenerateColumns = false,
			IsReadOnly = true,
			CanUserAddRows = false,
			CanUserDeleteRows = false,
			CanUserResizeRows = false,
			SelectionMode = DataGridSelectionMode.Extended,
			SelectionUnit = DataGridSelectionUnit.Cell,
			HeadersVisibility = DataGridHeadersVisibility.Column,
			RowHeaderWidth = 42.0,
			GridLinesVisibility = DataGridGridLinesVisibility.All,
			Background = System.Windows.Media.Brushes.White,
			Foreground = System.Windows.Media.Brushes.Black,
			RowBackground = System.Windows.Media.Brushes.White,
			AlternatingRowBackground = Brush("#F4F7FB"),
			BorderBrush = Brush("#B8C4D0"),
			AlternationCount = 2,
			FontSize = 12.0,
			IsSynchronizedWithCurrentItem = false,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			CanUserResizeColumns = true
		};
		Style style = new Style(typeof(DataGridCell));
		style.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, System.Windows.Media.Brushes.White));
		style.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
		style.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, Brush("#D7E0EA")));
		style.Setters.Add(new Setter(System.Windows.Controls.Control.BorderThicknessProperty, new Thickness(1.0)));
		Trigger trigger = new Trigger
		{
			Property = DataGridCell.IsSelectedProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, Brush("#B9D8FF")));
		trigger.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
		trigger.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, Brush("#1557A0")));
		style.Triggers.Add(trigger);
		grid.CellStyle = style;
		Style style2 = new Style(typeof(DataGridColumnHeader));
		style2.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, Brush("#E9EFF6")));
		style2.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
		style2.Setters.Add(new Setter(System.Windows.Controls.Control.FontWeightProperty, FontWeights.SemiBold));
		style2.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, Brush("#B8C4D0")));
		style2.Setters.Add(new Setter(System.Windows.Controls.Control.PaddingProperty, new Thickness(6.0, 4.0, 6.0, 4.0)));
		grid.ColumnHeaderStyle = style2;
		Style style3 = new Style(typeof(DataGridRowHeader));
		style3.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, Brush("#E9EFF6")));
		style3.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, System.Windows.Media.Brushes.Black));
		style3.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, Brush("#B8C4D0")));
		grid.RowHeaderStyle = style3;
		Style textStyle = new Style(typeof(TextBlock));
		textStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, System.Windows.Media.Brushes.Black));
		textStyle.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap));
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(14.0),
			Background = System.Windows.Media.Brushes.White
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal
		};
		stackPanel.Children.Add(sheetPicker);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(headerToggle);
		DockPanel.SetDock(stackPanel, Dock.Top);
		dockPanel.Children.Add(stackPanel);
		DockPanel.SetDock(status, Dock.Top);
		dockPanel.Children.Add(status);
		dockPanel.Children.Add(grid);
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "OK",
			IsDefault = true,
			Padding = new Thickness(22.0, 6.0, 22.0, 6.0),
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Background = System.Windows.Media.Brushes.White,
			Foreground = System.Windows.Media.Brushes.Black,
			BorderBrush = Brush("#B8C4D0")
		};
		System.Windows.Controls.Button element2 = new System.Windows.Controls.Button
		{
			Content = "Cancel",
			IsCancel = true,
			Padding = new Thickness(18.0, 6.0, 18.0, 6.0),
			Background = System.Windows.Media.Brushes.White,
			Foreground = System.Windows.Media.Brushes.Black,
			BorderBrush = Brush("#B8C4D0")
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Right
		};
		stackPanel2.Children.Add(element2);
		stackPanel2.Children.Add(button2);
		DockPanel.SetDock(stackPanel2, Dock.Bottom);
		dockPanel.Children.Add(stackPanel2);
		Window window = new Window
		{
			Title = "Select Excel cells / range",
			Width = 1080.0,
			Height = 700.0,
			MinWidth = 720.0,
			MinHeight = 460.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this),
			Background = System.Windows.Media.Brushes.White,
			Content = dockPanel
		};
		int firstRow = 1;
		int firstColumn = 1;
		List<List<string?>> values = new List<List<string>>();
		int anchorRow = -1;
		int anchorColumn = -1;
		int currentRow = -1;
		int currentColumn = -1;
		bool selecting = false;
		grid.PreviewMouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			var (dataGridCell, dataGridRow) = HitCell(e);
			if (dataGridCell != null && dataGridRow != null)
			{
				int num = grid.ItemContainerGenerator.IndexFromContainer(dataGridRow);
				int num2 = grid.Columns.IndexOf(dataGridCell.Column);
				if (num >= 0 && num2 >= 0)
				{
					anchorRow = num;
					anchorColumn = num2;
					selecting = true;
					grid.Focus();
					grid.CaptureMouse();
					SelectRectangle(num, num2);
					e.Handled = true;
				}
			}
		};
		grid.AddHandler(UIElement.MouseMoveEvent, (System.Windows.Input.MouseEventHandler)delegate(object _, System.Windows.Input.MouseEventArgs e)
		{
			if (selecting && e.LeftButton == MouseButtonState.Pressed)
			{
				AutoScrollDuringDrag(e.GetPosition(grid));
				var (dataGridCell, dataGridRow) = HitCell(e);
				if (dataGridCell != null && dataGridRow != null)
				{
					int num = grid.ItemContainerGenerator.IndexFromContainer(dataGridRow);
					int num2 = grid.Columns.IndexOf(dataGridCell.Column);
					if (num >= 0 && num2 >= 0)
					{
						SelectRectangle(num, num2);
					}
				}
			}
		}, handledEventsToo: true);
		grid.PreviewMouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
		{
			bool flag = selecting;
			selecting = false;
			if (grid.IsMouseCaptured)
			{
				grid.ReleaseMouseCapture();
			}
			if (flag)
			{
				CommitSelectionAndClose();
			}
			e.Handled = flag;
		};
		sheetPicker.SelectionChanged += delegate
		{
			LoadSheet(sheetPicker.SelectedItem?.ToString());
		};
		button2.Click += delegate
		{
			if (anchorRow < 0 || anchorColumn < 0)
			{
				System.Windows.MessageBox.Show("Drag across at least one cell first.", "Select Excel range", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
			else
			{
				CommitSelectionAndClose();
			}
		};
		LoadSheet(workbookData.SheetName);
		if (window.ShowDialog() == true)
		{
			UpdatePropertiesPanel(node);
		}
		void AutoScrollDuringDrag(System.Windows.Point point)
		{
			ScrollViewer scrollViewer = FindVisualChild<ScrollViewer>(grid);
			if (scrollViewer != null)
			{
				if (point.X <= 28.0)
				{
					scrollViewer.ScrollToHorizontalOffset(Math.Max(0.0, scrollViewer.HorizontalOffset - 34.0));
				}
				else if (point.X >= grid.ActualWidth - 28.0)
				{
					scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset + 34.0);
				}
				if (point.Y <= 28.0)
				{
					scrollViewer.ScrollToVerticalOffset(Math.Max(0.0, scrollViewer.VerticalOffset - 34.0));
				}
				else if (point.Y >= grid.ActualHeight - 28.0)
				{
					scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset + 34.0);
				}
			}
		}
		static string ColumnName(int column)
		{
			string text = "";
			while (column > 0)
			{
				column--;
				text = (char)(65 + column % 26) + text;
				column /= 26;
			}
			return text;
		}
		void CommitSelectionAndClose()
		{
			if (anchorRow < 0 || anchorColumn < 0)
			{
				return;
			}
			int num = Math.Min(anchorRow, currentRow);
			int num2 = Math.Max(anchorRow, currentRow);
			int num3 = Math.Min(anchorColumn, currentColumn);
			int num4 = Math.Max(anchorColumn, currentColumn);
			int num5;
			object obj;
			if (num == num2)
			{
				num5 = ((num3 == num4) ? 1 : 0);
				if (num5 != 0)
				{
					obj = "Cell";
					goto IL_0075;
				}
			}
			else
			{
				num5 = 0;
			}
			obj = "Table";
			goto IL_0075;
			IL_0075:
			string value = (string)obj;
			string text = sheetPicker.SelectedItem?.ToString() ?? workbookData.SheetName;
			string value2 = (text.Equals("(first sheet)", StringComparison.OrdinalIgnoreCase) ? TryGetFirstSheetName(filePath) : text);
			string value3 = $"{ColumnName(firstColumn + num3)}{firstRow + num}";
			node.Parameters["filePath"] = filePath;
			node.Parameters["sheetName"] = value2;
			node.Parameters["readMode"] = value;
			if (num5 != 0)
			{
				node.Parameters["cell"] = value3;
				node.Parameters["range"] = value3;
			}
			else
			{
				node.Parameters.Remove("cell");
				node.Parameters["range"] = $"{value3}:{ColumnName(firstColumn + num4)}{firstRow + num2}";
				node.Parameters["hasHeader"] = ((headerToggle.IsChecked == true) ? "true" : "false");
			}
			window.DialogResult = true;
		}
		static DataGridCell? FindCell(DependencyObject? source)
		{
			while (source != null)
			{
				if (source is DataGridCell result)
				{
					return result;
				}
				source = VisualTreeHelper.GetParent(source);
			}
			return null;
		}
		static DataGridRow? FindRow(DependencyObject? source)
		{
			while (source != null)
			{
				if (source is DataGridRow result)
				{
					return result;
				}
				source = VisualTreeHelper.GetParent(source);
			}
			return null;
		}
		static T? FindVisualChild<T>(DependencyObject parent) where T : notnull, DependencyObject
		{
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
			{
				DependencyObject child = VisualTreeHelper.GetChild(parent, i);
				if (child is T result)
				{
					return result;
				}
				T val = FindVisualChild<T>(child);
				if (val != null)
				{
					return val;
				}
			}
			return null;
		}
		(DataGridCell? Cell, DataGridRow? Row) HitCell(System.Windows.Input.MouseEventArgs e)
		{
			DependencyObject source = (grid.InputHitTest(e.GetPosition(grid)) as DependencyObject) ?? (e.OriginalSource as DependencyObject);
			return (Cell: FindCell(source), Row: FindRow(source));
		}
		void LoadSheet(string? sheetName)
		{
			try
			{
				(List<string>, string, int, int, int, List<List<string>>) tuple = LoadExcelPreview(filePath, sheetName);
				firstRow = tuple.Item3;
				firstColumn = tuple.Item4;
				values = tuple.Item6;
				grid.Columns.Clear();
				for (int i = 0; i < tuple.Item5; i++)
				{
					int value = i;
					grid.Columns.Add(new System.Windows.Controls.DataGridTextColumn
					{
						Header = ColumnName(firstColumn + i),
						Binding = new System.Windows.Data.Binding($"[{value}]"),
						Width = new DataGridLength(1.0, DataGridLengthUnitType.Auto),
						MinWidth = 72.0,
						MaxWidth = 360.0,
						ElementStyle = textStyle
					});
				}
				grid.ItemsSource = values;
				anchorRow = (anchorColumn = (currentRow = (currentColumn = -1)));
				grid.SelectedCells.Clear();
				status.Text = $"Sheet: {tuple.Item2}. Drag across cells to select a {readMode} range.";
			}
			catch (Exception ex2)
			{
				status.Text = "Unable to preview workbook: " + ex2.Message;
				values = new List<List<string>>();
				grid.ItemsSource = values;
			}
		}
		string P(string key, string fallback = "")
		{
			if (node.Parameters.TryGetValue(key, out object value))
			{
				return value?.ToString() ?? fallback;
			}
			return fallback;
		}
		void SelectRectangle(int row, int column)
		{
			if (anchorRow >= 0 && anchorColumn >= 0)
			{
				currentRow = row;
				currentColumn = column;
				int num = Math.Min(anchorRow, currentRow);
				int num2 = Math.Max(anchorRow, currentRow);
				int num3 = Math.Min(anchorColumn, currentColumn);
				int num4 = Math.Max(anchorColumn, currentColumn);
				grid.SelectedCells.Clear();
				for (int i = num; i <= num2; i++)
				{
					for (int j = num3; j <= num4; j++)
					{
						grid.SelectedCells.Add(new DataGridCellInfo(values[i], grid.Columns[j]));
					}
				}
				status.Text = (readMode.Equals("Cell", StringComparison.OrdinalIgnoreCase) ? $"Cell: {ColumnName(firstColumn + num3)}{firstRow + num}" : $"Range: {ColumnName(firstColumn + num3)}{firstRow + num}:{ColumnName(firstColumn + num4)}{firstRow + num2}");
			}
		}
	}

	private static string TryGetFirstSheetName(string filePath)
	{
		try
		{
			string text = ExcelComReader.ReadFirstSheetName(filePath);
			return string.IsNullOrWhiteSpace(text) ? "Sheet1" : text;
		}
		catch
		{
			return "Sheet1";
		}
	}

	private static (List<string> Sheets, string SheetName, int FirstRow, int FirstColumn, int ColumnCount, List<List<string?>> Values) LoadExcelPreview(string filePath, string? requestedSheet)
	{
		string effectiveSheet = (string.Equals(requestedSheet, "(first sheet)", StringComparison.OrdinalIgnoreCase) ? "" : (requestedSheet ?? ""));
		try
		{
			using XLWorkbook xLWorkbook = TableFileReader.OpenWorkbook(filePath);
			List<string> list = xLWorkbook.Worksheets.Select((IXLWorksheet sheet) => sheet.Name).ToList();
			string text = ((!string.IsNullOrWhiteSpace(effectiveSheet) && list.Contains<string>(effectiveSheet, StringComparer.OrdinalIgnoreCase)) ? list.First((string name) => name.Equals(effectiveSheet, StringComparison.OrdinalIgnoreCase)) : (list.FirstOrDefault() ?? ""));
			if (string.IsNullOrWhiteSpace(text))
			{
				return (Sheets: list, SheetName: "", FirstRow: 1, FirstColumn: 1, ColumnCount: 0, Values: new List<List<string>>());
			}
			IXLWorksheet worksheet = xLWorkbook.Worksheet(text);
			IXLRange iXLRange = worksheet.RangeUsed();
			if (iXLRange == null)
			{
				return (Sheets: list, SheetName: text, FirstRow: 1, FirstColumn: 1, ColumnCount: 0, Values: new List<List<string>>());
			}
			int rowNumber = iXLRange.RangeAddress.FirstAddress.RowNumber;
			int columnNumber = iXLRange.RangeAddress.FirstAddress.ColumnNumber;
			int rowNumber2 = iXLRange.RangeAddress.LastAddress.RowNumber;
			int columnNumber2 = iXLRange.RangeAddress.LastAddress.ColumnNumber;
			List<List<string>> list2 = new List<List<string>>(rowNumber2 - rowNumber + 1);
			int row;
			for (row = rowNumber; row <= rowNumber2; row++)
			{
				list2.Add((from column in Enumerable.Range(columnNumber, columnNumber2 - columnNumber + 1)
					select worksheet.Cell(row, column).GetFormattedString()).ToList());
			}
			return (Sheets: list, SheetName: text, FirstRow: rowNumber, FirstColumn: columnNumber, ColumnCount: columnNumber2 - columnNumber + 1, Values: list2);
		}
		catch (Exception ex)
		{
			try
			{
				var (list3, list4) = TableFileReader.Read(filePath, effectiveSheet, hasHeader: false, ",", "", default(CancellationToken));
				if (list4.Count > 0)
				{
					int item = Math.Max(list3.Count, list4.Max((List<string> list9) => list9.Count));
					string text2 = (string.IsNullOrWhiteSpace(effectiveSheet) ? TryGetFirstSheetName(filePath) : effectiveSheet);
					int num = 1;
					List<string> list5 = new List<string>(num);
					CollectionsMarshal.SetCount(list5, num);
					CollectionsMarshal.AsSpan(list5)[0] = text2;
					return (Sheets: list5, SheetName: text2, FirstRow: 1, FirstColumn: 1, ColumnCount: item, Values: list4);
				}
			}
			catch
			{
			}
			try
			{
				var (list6, list7) = ExcelComReader.ReadTable(filePath, effectiveSheet, hasHeader: false, "");
				if (list7.Count > 0)
				{
					string text3 = (string.IsNullOrWhiteSpace(effectiveSheet) ? TryGetFirstSheetName(filePath) : effectiveSheet);
					int item2 = Math.Max(list6.Count, list7.Max((List<string> list9) => list9.Count));
					int num = 1;
					List<string> list8 = new List<string>(num);
					CollectionsMarshal.SetCount(list8, num);
					CollectionsMarshal.AsSpan(list8)[0] = text3;
					return (Sheets: list8, SheetName: text3, FirstRow: 1, FirstColumn: 1, ColumnCount: item2, Values: list7);
				}
			}
			catch (Exception ex2)
			{
				throw new InvalidOperationException("ClosedXML and Excel COM could not read this workbook. ClosedXML: " + ex.Message + "; Excel: " + ex2.Message, ex2);
			}
			throw new InvalidOperationException("The workbook contains no readable cells. " + ex.Message, ex);
		}
	}

	private void BuildTableFilePreviewButton(StepNodeViewModel node)
	{
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udd0d Preview file & pick column / rows",
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Padding = new Thickness(10.0, 6.0, 10.0, 6.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch
		};
		button.Click += delegate
		{
			OpenTableFilePicker(node);
		};
		ParamsPanel.Children.Add(button);
	}

	private void OpenTableFilePicker(StepNodeViewModel node)
	{
		string text = P("filePath");
		if (string.IsNullOrWhiteSpace(text) || !File.Exists(text))
		{
			System.Windows.MessageBox.Show("Please choose a 'Data file' (Excel/CSV) first.", "Preview", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			return;
		}
		List<string> list;
		List<List<string>> list2;
		try
		{
			(list, list2) = TableFileReader.Read(text, P("sheetName"), !P("hasHeader", "true").Equals("false", StringComparison.OrdinalIgnoreCase), P("csvDelimiter", ","), "", default(CancellationToken));
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show("Error reading file: " + ex.Message, "Preview", MessageBoxButton.OK, MessageBoxImage.Hand);
			return;
		}
		if (list2.Count == 0)
		{
			System.Windows.MessageBox.Show("The file has no data.", "Preview", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			return;
		}
		List<List<string?>> preview = ((list2.Count > 2000) ? list2.GetRange(0, 2000) : list2);
		string pickedColumn = null;
		int pickedColumnIndex = -1;
		TextBlock colLabel = new TextBlock
		{
			Foreground = Brush("#4CD964"),
			FontSize = 12.5,
			Margin = new Thickness(0.0, 0.0, 20.0, 0.0),
			Text = "Column: (click header)"
		};
		TextBlock rowLabel = new TextBlock
		{
			Foreground = Brush("#00E5FF"),
			FontSize = 12.5,
			Text = "Rows: all"
		};
		DataGrid grid = new DataGrid
		{
			AutoGenerateColumns = false,
			IsReadOnly = true,
			CanUserAddRows = false,
			CanUserSortColumns = false,
			HeadersVisibility = DataGridHeadersVisibility.Column,
			RowHeaderWidth = 0.0,
			SelectionMode = DataGridSelectionMode.Extended,
			SelectionUnit = DataGridSelectionUnit.FullRow,
			GridLinesVisibility = DataGridGridLinesVisibility.All,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			ItemsSource = preview,
			Background = Brush("#0D1117"),
			Foreground = Brush("#C8D6E2"),
			RowBackground = Brush("#0B1624"),
			AlternatingRowBackground = Brush("#0E1C2C"),
			AlternationCount = 2,
			BorderBrush = Brush("#1B2A3A"),
			FontSize = 12.5
		};
		for (int i = 0; i < list.Count; i++)
		{
			int idx = i;
			string pick = (string.IsNullOrWhiteSpace(list[i]) ? $"col{idx + 1}" : list[i]);
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Content = pick,
				Padding = new Thickness(6.0, 2.0, 6.0, 2.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				ToolTip = "Pick this column to send"
			};
			button.Click += delegate
			{
				pickedColumn = pick;
				pickedColumnIndex = idx;
				colLabel.Text = $"Column: {pick} ({ColLetter(idx)})";
			};
			grid.Columns.Add(new System.Windows.Controls.DataGridTextColumn
			{
				Header = button,
				Binding = new System.Windows.Data.Binding($"[{idx}]"),
				Width = new DataGridLength(1.0, DataGridLengthUnitType.Auto),
				MinWidth = 70.0,
				MaxWidth = 280.0
			});
		}
		grid.SelectionChanged += delegate
		{
			List<int> list3 = Selected();
			if (list3.Count == 0)
			{
				rowLabel.Text = "Rows: all";
			}
			else
			{
				string value = ColLetter((pickedColumnIndex >= 0) ? pickedColumnIndex : 0);
				rowLabel.Text = $"Row range: {value}{list3.Min() + 1}:{value}{list3.Max() + 1}  ({list3.Count} rows)";
			}
		};
		TextBlock element = new TextBlock
		{
			Text = $"{System.IO.Path.GetFileName(text)} — {list2.Count} rows, {list.Count} columns" + ((list2.Count > preview.Count) ? $" (preview {preview.Count})" : "") + "\nClick a COLUMN HEADER → Send column   •   Select (drag/Ctrl/Shift) ROWS → Row range   •   deselect = send all",
			Foreground = Brush("#90A4B4"),
			FontSize = 12.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
			TextWrapping = TextWrapping.Wrap
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "Apply",
			Padding = new Thickness(18.0, 6.0, 18.0, 6.0),
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			IsDefault = true
		};
		System.Windows.Controls.Button element2 = new System.Windows.Controls.Button
		{
			Content = "Cancel",
			Padding = new Thickness(18.0, 6.0, 18.0, 6.0),
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			IsCancel = true
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Right
		};
		stackPanel.Children.Add(element2);
		stackPanel.Children.Add(button2);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Left
		};
		stackPanel2.Children.Add(colLabel);
		stackPanel2.Children.Add(rowLabel);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		grid2.Children.Add(stackPanel2);
		grid2.Children.Add(stackPanel);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(14.0)
		};
		DockPanel.SetDock(element, Dock.Top);
		DockPanel.SetDock(grid2, Dock.Bottom);
		dockPanel.Children.Add(element);
		dockPanel.Children.Add(grid2);
		dockPanel.Children.Add(grid);
		Window win = new Window
		{
			Title = "Pick column / rows to send over COM",
			Width = 860.0,
			Height = 580.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this),
			Background = Brush("#0B1220"),
			Content = dockPanel
		};
		button2.Click += delegate
		{
			if (pickedColumn != null)
			{
				node.Parameters["sendColumn"] = pickedColumn;
			}
			List<int> list3 = Selected();
			string value = ColLetter((pickedColumnIndex >= 0) ? pickedColumnIndex : 0);
			node.Parameters["rowRange"] = ((list3.Count == 0) ? "" : $"{value}{list3.Min() + 1}:{value}{list3.Max() + 1}");
			win.DialogResult = true;
		};
		if (win.ShowDialog() == true)
		{
			UpdatePropertiesPanel(node);
		}
		static string ColLetter(int index)
		{
			index++;
			string text2 = "";
			while (index > 0)
			{
				index--;
				text2 = (char)(65 + index % 26) + text2;
				index /= 26;
			}
			return text2;
		}
		string P(string k, string d = "")
		{
			if (node.Parameters.TryGetValue(k, out object value))
			{
				return value?.ToString() ?? d;
			}
			return d;
		}
		List<int> Selected()
		{
			return (from object it in grid.SelectedItems
				select preview.IndexOf((List<string>)it) into x
				where x >= 0
				select x).ToList();
		}
	}

	private ToggleButton BuildToggleField(StepNodeViewModel node, string key, string label)
	{
		EnsureParam(node, key, "false");
		TrackHelpField(key, label);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		ToggleButton toggleButton = new ToggleButton();
		object? obj = node.Parameters[key];
		toggleButton.IsChecked = obj != null && obj.ToString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
		toggleButton.Tag = key;
		ToggleButton toggleButton2 = toggleButton;
		try
		{
			toggleButton2.Style = (Style)System.Windows.Application.Current.FindResource("MaterialDesignSwitchToggleButton");
		}
		catch
		{
		}
		toggleButton2.Checked += delegate(object s, RoutedEventArgs _)
		{
			if (s is ToggleButton { Tag: string tag })
			{
				node.Parameters[tag] = "true";
				if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
				{
					workflowEditorViewModel.IsDirty = true;
				}
			}
		};
		toggleButton2.Unchecked += delegate(object s, RoutedEventArgs _)
		{
			if (s is ToggleButton { Tag: string tag })
			{
				node.Parameters[tag] = "false";
				if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
				{
					workflowEditorViewModel.IsDirty = true;
				}
			}
		};
		stackPanel.Children.Add(toggleButton2);
		stackPanel.Children.Add(new TextBlock
		{
			Text = label,
			Foreground = Brush("#90A4AE"),
			FontSize = 11.0,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		});
		ParamsPanel.Children.Add(stackPanel);
		return toggleButton2;
	}

	private StackPanel MovePropertyControlsToPanel(int startIndex)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(12.0, 4.0, 0.0, 4.0)
		};
		while (ParamsPanel.Children.Count > startIndex)
		{
			UIElement element = ParamsPanel.Children[startIndex];
			ParamsPanel.Children.RemoveAt(startIndex);
			stackPanel.Children.Add(element);
		}
		ParamsPanel.Children.Add(stackPanel);
		return stackPanel;
	}

	private void BuildStoryLinesEditor(StepNodeViewModel node)
	{
		EnsureParam(node, "storyLines", "[]");
		AddLabel("Story lines");
		List<StoryLineSetting> lines = DeserializeStoryLines(node.Parameters["storyLines"]?.ToString());
		StackPanel editor = new StackPanel
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
		};
		Render();
		ParamsPanel.Children.Add(editor);
		void Render()
		{
			editor.Children.Clear();
			for (int i = 0; i < lines.Count; i++)
			{
				StoryLineSetting line = lines[i];
				Grid grid = new Grid
				{
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
				};
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = GridLength.Auto
				});
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				});
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = GridLength.Auto
				});
				System.Windows.Controls.CheckBox checkBox = new System.Windows.Controls.CheckBox
				{
					IsChecked = line.Enabled,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
					ToolTip = "Check to show this line"
				};
				checkBox.Checked += delegate
				{
					line.Enabled = true;
					Save();
				};
				checkBox.Unchecked += delegate
				{
					line.Enabled = false;
					Save();
				};
				System.Windows.Controls.TextBox text = new System.Windows.Controls.TextBox
				{
					Text = line.Text,
					AcceptsReturn = true,
					TextWrapping = TextWrapping.Wrap,
					Foreground = System.Windows.Media.Brushes.White,
					CaretBrush = System.Windows.Media.Brushes.White,
					Background = Brush("#0D1117"),
					MinHeight = 38.0,
					Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
					ToolTip = $"Line {i + 1}"
				};
				text.TextChanged += delegate
				{
					line.Text = text.Text;
					Save();
				};
				System.Windows.Controls.Button remove = new System.Windows.Controls.Button
				{
					Content = "Delete",
					Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
					Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
					VerticalAlignment = VerticalAlignment.Center,
					Tag = line
				};
				remove.Click += delegate
				{
					lines.Remove((StoryLineSetting)remove.Tag);
					Save();
					Render();
				};
				Grid.SetColumn(checkBox, 0);
				Grid.SetColumn(text, 1);
				Grid.SetColumn(remove, 2);
				grid.Children.Add(checkBox);
				grid.Children.Add(text);
				grid.Children.Add(remove);
				editor.Children.Add(grid);
			}
			System.Windows.Controls.Button button = new System.Windows.Controls.Button
			{
				Content = "+ Add line",
				HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
				Padding = new Thickness(12.0, 5.0, 12.0, 5.0)
			};
			button.Click += delegate
			{
				lines.Add(new StoryLineSetting());
				Save();
				Render();
			};
			editor.Children.Add(button);
		}
		void Save()
		{
			node.Parameters["storyLines"] = JsonSerializer.Serialize(lines);
		}
	}

	private static List<StoryLineSetting> DeserializeStoryLines(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return new List<StoryLineSetting>();
		}
		try
		{
			return JsonSerializer.Deserialize<List<StoryLineSetting>>(json) ?? new List<StoryLineSetting>();
		}
		catch (JsonException)
		{
			return new List<StoryLineSetting>();
		}
	}

	private void ExitSettingsToCurrentStep(WorkflowEditorViewModel viewModel)
	{
		StepNodeViewModel stepNodeViewModel = viewModel.SelectedNode ?? viewModel.Nodes.FirstOrDefault((StepNodeViewModel node) => node.IsCurrent);
		foreach (StepNodeViewModel node in viewModel.Nodes)
		{
			node.IsRenaming = false;
			node.IsSelected = false;
		}
		if (stepNodeViewModel != null)
		{
			SetCurrentNode(viewModel, stepNodeViewModel);
		}
		viewModel.SelectedNode = null;
		_potentialDragNode = null;
		UpdatePropertiesPanel(null);
		Focus();
	}

	private void BuildBrowseField(StepNodeViewModel node, string key, string label, bool open, string? filter = null, string? defaultExtension = null)
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		System.Windows.Controls.TextBox tb = MakeTextBox(node, key);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "...",
			Width = 32.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(4.0),
			Background = Brush("#334155"),
			Foreground = Brush("#90A4AE"),
			BorderBrush = Brush("#475569")
		};
		button.Click += delegate
		{
			if (open)
			{
				Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
				{
					Filter = (filter ?? "All Files (*.*)|*.*")
				};
				if (openFileDialog.ShowDialog() == true)
				{
					tb.Text = openFileDialog.FileName;
					node.Parameters[key] = openFileDialog.FileName;
				}
			}
			else
			{
				Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
				{
					Filter = (filter ?? "All Files (*.*)|*.*"),
					DefaultExt = (defaultExtension ?? ""),
					AddExtension = !string.IsNullOrWhiteSpace(defaultExtension)
				};
				if (saveFileDialog.ShowDialog() == true)
				{
					tb.Text = saveFileDialog.FileName;
					node.Parameters[key] = saveFileDialog.FileName;
				}
			}
		};
		Grid.SetColumn(tb, 0);
		Grid.SetColumn(button, 1);
		grid.Children.Add(tb);
		grid.Children.Add(button);
		ParamsPanel.Children.Add(grid);
	}

	private System.Windows.Controls.TextBox BuildEmailRecipientsField(StepNodeViewModel node, string key, string label)
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		System.Windows.Controls.TextBox tb = MakeTextBox(node, key, multiline: true);
		tb.MinHeight = 85.0;
		tb.MinLines = 3;
		tb.MaxLines = 10;
		tb.TextWrapping = TextWrapping.Wrap;
		tb.AcceptsReturn = true;
		tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		tb.PreviewKeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				int selectionStart = tb.SelectionStart;
				string text = tb.Text ?? "";
				string text2 = text.Substring(0, Math.Min(selectionStart, text.Length));
				int num = Math.Min(tb.SelectionLength, text.Length - selectionStart);
				string text3 = text.Substring(selectionStart + num);
				int num2 = text2.LastIndexOfAny(new char[2] { '\r', '\n' });
				string text4 = ((num2 >= 0) ? text2.Substring(num2 + 1) : text2).TrimEnd();
				if (!string.IsNullOrWhiteSpace(text4) && !text4.EndsWith(';') && !text4.EndsWith(','))
				{
					string text5 = ((num2 >= 0) ? text2.Substring(0, num2 + 1) : "");
					string text6 = text5 + text4 + ";" + Environment.NewLine + text3;
					int selectionStart2 = text5.Length + text4.Length + 1 + Environment.NewLine.Length;
					tb.Text = text6;
					tb.SelectionStart = selectionStart2;
					node.Parameters[key] = text6;
					node.RaiseSummaryChanged();
					e.Handled = true;
				}
			}
		};
		ParamsPanel.Children.Add(tb);
		return tb;
	}

	private System.Windows.Controls.TextBox BuildEmailBodyField(StepNodeViewModel node)
	{
		EnsureParam(node, "body", "");
		TrackHelpField("body", "Body (HTML)");
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 4.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock element = new TextBlock
		{
			Text = "Body (HTML)",
			Foreground = Brush("#B0BEC5"),
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(element, 0);
		grid.Children.Add(element);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Children = 
				{
					(UIElement)new PackIcon
					{
						Kind = PackIconKind.ArrowExpand,
						Width = 14.0,
						Height = 14.0,
						VerticalAlignment = VerticalAlignment.Center,
						Margin = new Thickness(0.0, 0.0, 4.0, 0.0)
					},
					(UIElement)new TextBlock
					{
						Text = Loc.T("Mở rộng", "Expand", "확대"),
						FontSize = 11.0,
						VerticalAlignment = VerticalAlignment.Center
					}
				}
			},
			Padding = new Thickness(8.0, 2.0, 8.0, 2.0),
			Height = 26.0,
			Background = Brush("#243852"),
			Foreground = Brush("#00E5FF"),
			BorderBrush = Brush("#3B5A7D"),
			BorderThickness = new Thickness(1.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			ToolTip = Loc.T("Mở rộng cửa sổ soạn thảo HTML toàn màn hình", "Expand full HTML editor window", "HTML 편집기 전체 창 열기")
		};
		Grid.SetColumn(button, 1);
		grid.Children.Add(button);
		ParamsPanel.Children.Add(grid);
		System.Windows.Controls.TextBox bodyBox = MakeTextBox(node, "body", multiline: true);
		bodyBox.MinHeight = 160.0;
		bodyBox.MinLines = 8;
		bodyBox.MaxLines = 30;
		bodyBox.AcceptsReturn = true;
		bodyBox.AcceptsTab = true;
		bodyBox.TextWrapping = TextWrapping.Wrap;
		bodyBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		bodyBox.FontFamily = new System.Windows.Media.FontFamily("Consolas, Segoe UI");
		bodyBox.FontSize = 12.0;
		button.Click += delegate
		{
			ShowHtmlEditor(node, bodyBox);
		};
		ParamsPanel.Children.Add(bodyBox);
		return bodyBox;
	}

	private void BuildMultiFileBrowseField(StepNodeViewModel node, string key, string label)
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		System.Windows.Controls.TextBox tb = MakeTextBox(node, key);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "...",
			Width = 32.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(4.0),
			Background = Brush("#334155"),
			Foreground = Brush("#90A4AE"),
			BorderBrush = Brush("#475569")
		};
		button.Click += delegate
		{
			Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = "All Files (*.*)|*.*",
				Multiselect = true
			};
			if (openFileDialog.ShowDialog() == true)
			{
				string text = string.Join(";", openFileDialog.FileNames);
				tb.Text = text;
				node.Parameters[key] = text;
			}
		};
		Grid.SetColumn(tb, 0);
		Grid.SetColumn(button, 1);
		grid.Children.Add(tb);
		grid.Children.Add(button);
		ParamsPanel.Children.Add(grid);
	}

	private void BuildBrowseFileOrFolderField(StepNodeViewModel node, string key, string label)
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		System.Windows.Controls.TextBox tb = MakeTextBox(node, key);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udcc4",
			Width = 32.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(4.0),
			Background = Brush("#334155"),
			Foreground = Brush("#90A4AE"),
			BorderBrush = Brush("#475569"),
			ToolTip = "Choose a File"
		};
		button.Click += delegate
		{
			Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
			{
				Filter = "All Files (*.*)|*.*"
			};
			if (openFileDialog.ShowDialog() == true)
			{
				tb.Text = openFileDialog.FileName;
				node.Parameters[key] = openFileDialog.FileName;
			}
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udcc1",
			Width = 32.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(4.0),
			Background = Brush("#334155"),
			Foreground = Brush("#90A4AE"),
			BorderBrush = Brush("#475569"),
			ToolTip = "Choose a Folder"
		};
		button2.Click += delegate
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = "Choose a Folder"
			};
			if (openFolderDialog.ShowDialog() == true)
			{
				tb.Text = openFolderDialog.FolderName;
				node.Parameters[key] = openFolderDialog.FolderName;
			}
		};
		Grid.SetColumn(tb, 0);
		Grid.SetColumn(button, 1);
		Grid.SetColumn(button2, 2);
		grid.Children.Add(tb);
		grid.Children.Add(button);
		grid.Children.Add(button2);
		ParamsPanel.Children.Add(grid);
	}

	private void BuildBrowseFolderField(StepNodeViewModel node, string key, string label)
	{
		EnsureParam(node, key, "");
		TrackHelpField(key, label);
		AddLabel(label);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		System.Windows.Controls.TextBox tb = MakeTextBox(node, key);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udcc1",
			Width = 32.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(4.0),
			Background = Brush("#334155"),
			Foreground = Brush("#90A4AE"),
			BorderBrush = Brush("#475569")
		};
		button.Click += delegate
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog
			{
				Title = "Choose a save folder"
			};
			if (openFolderDialog.ShowDialog() == true)
			{
				tb.Text = openFolderDialog.FolderName;
				node.Parameters[key] = openFolderDialog.FolderName;
			}
		};
		Grid.SetColumn(tb, 0);
		Grid.SetColumn(button, 1);
		grid.Children.Add(tb);
		grid.Children.Add(button);
		ParamsPanel.Children.Add(grid);
	}

	private void BuildInfo(string text)
	{
		ParamsPanel.Children.Add(new TextBlock
		{
			Text = text,
			Foreground = Brush("#90A4AE"),
			FontSize = 11.0,
			FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New"),
			LineHeight = 17.0,
			LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
			Margin = new Thickness(0.0, 6.0, 0.0, 6.0),
			TextWrapping = TextWrapping.Wrap,
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			Background = Brush("#0E1A2A")
		});
	}

	private void BuildSep()
	{
		ParamsPanel.Children.Add(new Separator
		{
			Background = Brush("#334155"),
			Margin = new Thickness(0.0, 10.0, 0.0, 6.0)
		});
	}

	private void AddLabel(string text)
	{
		ParamsPanel.Children.Add(new TextBlock
		{
			Text = text,
			Foreground = Brush("#ECEFF1"),
			FontSize = 12.5,
			FontWeight = FontWeights.SemiBold,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 10.0, 0.0, 4.0)
		});
	}

	private void AddHint(string text)
	{
		ParamsPanel.Children.Add(new TextBlock
		{
			Text = text,
			Foreground = Brush("#B0BEC5"),
			FontSize = 11.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 2.0, 0.0, 6.0)
		});
	}

	private static System.Windows.Controls.TextBox MakeTextBox(StepNodeViewModel node, string key, bool multiline = false)
	{
		object value;
		System.Windows.Controls.TextBox textBox = new System.Windows.Controls.TextBox
		{
			Text = ((!node.Parameters.TryGetValue(key, out value)) ? "" : (value?.ToString() ?? "")),
			Foreground = Brush("White"),
			Background = Brush("#1E293B"),
			BorderBrush = Brush("#A0AAB5"),
			CaretBrush = Brush("#00E5FF"),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontSize = 12.5,
			Tag = key,
			FontWeight = FontWeights.Medium,
			BorderThickness = new Thickness(1.0)
		};
		textBox.GotFocus += delegate(object s, RoutedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox textBox2)
			{
				textBox2.BorderBrush = Brush("#00E5FF");
			}
		};
		textBox.LostFocus += delegate(object s, RoutedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox textBox2)
			{
				textBox2.BorderBrush = Brush("#A0AAB5");
			}
		};
		if (multiline)
		{
			textBox.AcceptsReturn = true;
			textBox.MinLines = 3;
			textBox.MaxLines = 10;
			textBox.TextWrapping = TextWrapping.Wrap;
			textBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		}
		textBox.TextChanged += delegate(object s, TextChangedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox { Tag: string tag } textBox2)
			{
				node.Parameters[tag] = textBox2.Text;
				node.RaiseSummaryChanged();
			}
		};
		return textBox;
	}

	private static System.Windows.Controls.Button MakeButton(string text, string bg, string fg)
	{
		bool flag = text.Equals("Teach", StringComparison.OrdinalIgnoreCase) || text.Contains("Teach", StringComparison.OrdinalIgnoreCase);
		if (flag)
		{
			bg = "#1E1416";
			fg = "#FCA5A5";
		}
		else
		{
			if (fg == "#2196F3")
			{
				fg = "#00E5FF";
			}
			if (fg == "#AB47BC")
			{
				fg = "#EA80FC";
			}
		}
		TextBlock content = new TextBlock
		{
			Text = text,
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			FontSize = 11.5,
			FontWeight = FontWeights.Bold
		};
		System.Windows.Controls.Button btn = new System.Windows.Controls.Button
		{
			Content = content,
			Background = Brush(bg),
			Foreground = Brush(fg),
			BorderBrush = (flag ? Brush("#F87171") : Brush(fg)),
			BorderThickness = (flag ? new Thickness(1.0) : new Thickness(1.5)),
			Padding = new Thickness(6.0, 6.0, 6.0, 6.0),
			Margin = new Thickness(0.0, 10.0, 0.0, 4.0),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
			Cursor = System.Windows.Input.Cursors.Hand
		};
		if (flag)
		{
			btn.MouseEnter += delegate
			{
				btn.Background = Brush("#2A1619");
				btn.BorderBrush = Brush("#FCA5A5");
			};
			btn.MouseLeave += delegate
			{
				btn.Background = Brush("#1E1416");
				btn.BorderBrush = Brush("#F87171");
			};
		}
		return btn;
	}

	private static void EnsureParam(StepNodeViewModel node, string key, string def)
	{
		if (!node.Parameters.ContainsKey(key))
		{
			node.Parameters[key] = def;
		}
	}

	private async Task TeachClickContinuesAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState previousState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		ElementSpyCapture spy = new ElementSpyCapture
		{
			LiveHighlight = true,
			IsContinuousMode = true
		};
		StepNodeViewModel originalNode = node;
		StepNodeViewModel currentNode = node;
		StepNodeViewModel previousNode = null;
		WorkflowEditorViewModel editor = base.DataContext as WorkflowEditorViewModel;
		DateTime lastClickTime = DateTime.UtcNow;
		int lastCapturedX = int.MinValue;
		int lastCapturedY = int.MinValue;
		DateTime lastCaptureTime = DateTime.MinValue;
		int lastDoubleClickX = int.MinValue;
		int lastDoubleClickY = int.MinValue;
		DateTime lastDoubleClickTime = DateTime.MinValue;
		spy.ElementCaptured = delegate(CapturedTarget captured)
		{
			base.Dispatcher.Invoke(delegate
			{
				DateTime utcNow = DateTime.UtcNow;
				string capturedElementLabel = GetCapturedElementLabel(captured);
				if (Math.Abs(captured.X - lastDoubleClickX) > 4 || Math.Abs(captured.Y - lastDoubleClickY) > 4 || !((utcNow - lastDoubleClickTime).TotalMilliseconds <= 900.0))
				{
					if (previousNode != null && Math.Abs(captured.X - lastCapturedX) <= 4 && Math.Abs(captured.Y - lastCapturedY) <= 4 && (utcNow - lastCaptureTime).TotalMilliseconds <= 500.0)
					{
						previousNode.StepType = StepType.DoubleClick;
						previousNode.Name = GetStepDisplayName(StepType.DoubleClick) + " (" + capturedElementLabel + ")";
						previousNode.Parameters["elementName"] = capturedElementLabel;
						previousNode.Parameters["_delayAfterMs"] = "300";
						previousNode.RaiseSummaryChanged();
						lastCaptureTime = DateTime.MinValue;
						lastDoubleClickX = captured.X;
						lastDoubleClickY = captured.Y;
						lastDoubleClickTime = utcNow;
						lastClickTime = utcNow;
						if (editor != null)
						{
							editor.IsDirty = true;
							editor.SyncToWorkflow();
							if (editor.SelectedNode == previousNode)
							{
								UpdatePropertiesPanel(previousNode);
							}
						}
					}
					else
					{
						if (previousNode != null)
						{
							previousNode.Parameters["_delayAfterMs"] = Math.Max(0, (int)(utcNow - lastClickTime).TotalMilliseconds).ToString();
						}
						lastClickTime = utcNow;
						lastCapturedX = captured.X;
						lastCapturedY = captured.Y;
						lastCaptureTime = utcNow;
						if (editor != null && currentNode != node && !editor.Nodes.Contains(currentNode))
						{
							int num = editor.Nodes.IndexOf(previousNode ?? node);
							if (num >= 0)
							{
								editor.Nodes.Insert(num + 1, currentNode);
							}
							else
							{
								editor.Nodes.Add(currentNode);
							}
						}
						currentNode.Parameters["x"] = captured.X.ToString();
						currentNode.Parameters["y"] = captured.Y.ToString();
						currentNode.Parameters["selectorType"] = "Coordinate";
						currentNode.Parameters["elementName"] = capturedElementLabel;
						if (!string.IsNullOrWhiteSpace(captured.ClassName))
						{
							currentNode.Parameters["className"] = captured.ClassName;
						}
						if (captured.ProcessId > 0)
						{
							currentNode.Parameters["processId"] = captured.ProcessId.ToString();
						}
						if (!string.IsNullOrWhiteSpace(captured.WindowTitle))
						{
							currentNode.Parameters["windowTitle"] = captured.WindowTitle;
						}
						if (!string.IsNullOrWhiteSpace(captured.FrameworkId))
						{
							currentNode.Parameters["frameworkId"] = captured.FrameworkId;
						}
						if (captured.HasUiaIdentity)
						{
							if (!string.IsNullOrWhiteSpace(captured.AutomationId))
							{
								currentNode.Parameters["automationId"] = captured.AutomationId;
							}
							if (!string.IsNullOrWhiteSpace(captured.ControlType))
							{
								currentNode.Parameters["controlType"] = captured.ControlType;
							}
						}
						currentNode.Name = GetStepDisplayName(StepType.ClickContinues) + " (" + capturedElementLabel + ")";
						currentNode.RaiseSummaryChanged();
						string text = LocalizationService.Instance.T("Đã click", "Clicked", "클릭됨") + ": " + capturedElementLabel;
						spy.ShowClickFeedback(captured.X, captured.Y, text);
						if (editor != null)
						{
							editor.IsDirty = true;
							editor.SyncToWorkflow();
							if (editor.SelectedNode == currentNode)
							{
								UpdatePropertiesPanel(currentNode);
							}
						}
						Dictionary<string, object> dictionary = new Dictionary<string, object>(StepNodeViewModel.GetDefaultParameters(StepType.ClickContinues));
						foreach (KeyValuePair<string, object> parameter in originalNode.Parameters)
						{
							string key = parameter.Key;
							bool flag;
							if (key != null)
							{
								switch (key.Length)
								{
								case 1:
								{
									char c = key[0];
									if (c != 'x' && c != 'y')
									{
										break;
									}
									goto IL_072b;
								}
								case 11:
								{
									char c = key[0];
									if (c != 'c')
									{
										if (c != 'e' || !(key == "elementName"))
										{
											break;
										}
									}
									else if (!(key == "controlType"))
									{
										break;
									}
									goto IL_072b;
								}
								case 12:
								{
									char c = key[0];
									if (c != 'a')
									{
										if (c != 's' || !(key == "selectorType"))
										{
											break;
										}
									}
									else if (!(key == "automationId"))
									{
										break;
									}
									goto IL_072b;
								}
								case 9:
									if (!(key == "className"))
									{
										break;
									}
									goto IL_072b;
								case 6:
									{
										if (!(key == "target"))
										{
											break;
										}
										goto IL_072b;
									}
									IL_072b:
									flag = true;
									goto IL_0733;
								}
							}
							flag = false;
							goto IL_0733;
							IL_0733:
							if (!flag)
							{
								dictionary[parameter.Key] = parameter.Value;
							}
						}
						dictionary["selectorType"] = "Coordinate";
						previousNode = currentNode;
						currentNode = new StepNodeViewModel
						{
							StepType = StepType.ClickContinues,
							Name = WorkflowEditorViewModel.GetDefaultName(StepType.ClickContinues),
							Location = new System.Windows.Point(previousNode.Location.X, previousNode.Location.Y + 80.0),
							Parameters = dictionary
						};
					}
				}
			});
		};
		spy.ShowDialog();
		mainWindow.WindowState = previousState;
		mainWindow.Activate();
		UpdatePropertiesPanel(editor?.SelectedNode);
	}

	private async Task TeachMouseScrollAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState previousState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		UnifiedRecorderBar recorder = new UnifiedRecorderBar
		{
			Owner = null
		};
		TaskCompletionSource<object?> recorderClosed = new TaskCompletionSource<object>();
		recorder.Closed += delegate
		{
			recorderClosed.TrySetResult(null);
		};
		recorder.Show();
		await recorderClosed.Task;
		mainWindow.WindowState = previousState;
		mainWindow.Activate();
		recorder.RestoreExternalWindowFocus();
		RecordedStepData recordedStepData = recorder.RecordedSteps.LastOrDefault(delegate(RecordedStepData step)
		{
			StepType type = step.Type;
			return (type == StepType.MouseScroll || type == StepType.DragDrop) ? true : false;
		});
		if (recorder.IsCancelled || recordedStepData == null)
		{
			return;
		}
		node.Parameters.Clear();
		foreach (KeyValuePair<string, object> parameter in recordedStepData.Parameters)
		{
			node.Parameters[parameter.Key] = parameter.Value;
		}
		if (!node.Parameters.ContainsKey("screenshotData") && double.TryParse(node.Parameters.GetValueOrDefault("x")?.ToString(), out var result) && double.TryParse(node.Parameters.GetValueOrDefault("y")?.ToString(), out var result2))
		{
			string value = CaptureAndZoomOutRegionToBase64(result, result2);
			if (!string.IsNullOrEmpty(value))
			{
				node.Parameters["screenshotData"] = value;
			}
		}
		node.Parameters["scrollMode"] = ((recordedStepData.Type == StepType.MouseScroll) ? "Wheel" : "DragScrollbar");
		string text = node.Parameters.GetValueOrDefault("elementName")?.ToString();
		node.Name = (string.IsNullOrWhiteSpace(text) ? GetStepDisplayName(StepType.MouseScroll) : (GetStepDisplayName(StepType.MouseScroll) + " (" + text + ")"));
		node.RaiseSummaryChanged();
		if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
		{
			workflowEditorViewModel.IsDirty = true;
			workflowEditorViewModel.SyncToWorkflow();
		}
		UpdatePropertiesPanel(node);
	}

	private static string GetCapturedElementLabel(CapturedTarget captured)
	{
		return GetTargetLabel(captured.ElementName, captured.AutomationId, captured.ClassName) ?? $"x={captured.X}, y={captured.Y}";
	}

	private static string? GetTargetLabel(params string?[] candidates)
	{
		foreach (string text in candidates)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				string text2 = VietnameseTelexDecoder.CleanUnicodeText(text).Trim();
				if (!string.IsNullOrWhiteSpace(text2) && !text2.Equals("DirectUIHWND", StringComparison.OrdinalIgnoreCase) && !text2.Equals("nexacontentsbox", StringComparison.OrdinalIgnoreCase) && UiaTreeSearch.HasMeaningfulName(text2))
				{
					return text2;
				}
			}
		}
		return null;
	}

	private static SolidColorBrush Brush(string hex)
	{
		try
		{
			return (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
		}
		catch
		{
			return new SolidColorBrush(Colors.Gray);
		}
	}

	private async Task TeachTargetAsync(StepNodeViewModel node)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		ElementSpyCapture obj = new ElementSpyCapture
		{
			LiveHighlight = true
		};
		obj.ShowDialog();
		CapturedTarget result = obj.Result;
		if (result != null)
		{
			_ = (double)result.X;
			_ = (double)result.Y;
			System.Drawing.Rectangle boundingRect = result.BoundingRect;
			double num = Math.Max(1.0, SystemParameters.VirtualScreenWidth);
			double num2 = Math.Max(1.0, SystemParameters.VirtualScreenHeight);
			bool flag = (double)boundingRect.Width >= num * 0.7 && (double)boundingRect.Height >= num2 * 0.7;
			bool num3 = string.Equals(result.HoverName, "(no text)", StringComparison.OrdinalIgnoreCase) || string.Equals(result.HoverName, "(UI element container)", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(result.HoverName) || !UiaTreeSearch.HasMeaningfulName(result.ElementName);
			bool flag2 = UiaTreeSearch.HasMeaningfulName(result.ElementName);
			bool flag3 = !string.IsNullOrWhiteSpace(result.AutomationId);
			double num4;
			double num5;
			if (!num3 && !flag && (flag2 || flag3))
			{
				node.Parameters["selectorType"] = "UIAutomation";
				node.Parameters["elementName"] = result.ElementName ?? "";
				node.Parameters["automationId"] = result.AutomationId ?? "";
				node.Parameters["controlType"] = result.ControlType ?? "";
				node.Parameters["className"] = result.ClassName ?? "";
				node.Parameters["processId"] = result.ProcessId > 0 ? result.ProcessId.ToString() : "";
				node.Parameters["windowTitle"] = result.WindowTitle ?? "";
				node.Parameters["frameworkId"] = result.FrameworkId ?? "";
				num4 = result.X;
				num5 = result.Y;
			}
			else
			{
				node.Parameters["selectorType"] = "Coordinate";
				node.Parameters["elementName"] = "";
				node.Parameters["automationId"] = "";
				node.Parameters["controlType"] = "";
				node.Parameters["className"] = "";
				node.Parameters["processId"] = "";
				node.Parameters["windowTitle"] = "";
				node.Parameters["frameworkId"] = "";
				num4 = result.X;
				num5 = result.Y;
			}
			node.Parameters["x"] = ((int)num4).ToString();
			node.Parameters["y"] = ((int)num5).ToString();
			string value = CaptureAndZoomOutRegionToBase64(num4, num5);
			if (!string.IsNullOrEmpty(value))
			{
				node.Parameters["screenshotData"] = value;
			}
			string capturedElementLabel = GetCapturedElementLabel(result);
			if (!string.IsNullOrWhiteSpace(capturedElementLabel) && capturedElementLabel != "(no text)")
			{
				node.Name = WorkflowEditorViewModel.GetDefaultName(node.StepType) + " (" + capturedElementLabel + ")";
			}
			else
			{
				node.Name = $"{WorkflowEditorViewModel.GetDefaultName(node.StepType)} ({(int)num4}, {(int)num5})";
			}
			node.RaiseSummaryChanged();
		}
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		UpdatePropertiesPanel(node);
	}

	private async Task TeachHttpStreamTargetAsync(StepNodeViewModel node, bool windowOnly = false)
	{
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState prevState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		ElementSpyCapture obj = new ElementSpyCapture
		{
			LiveHighlight = true
		};
		obj.ShowDialog();
		CapturedTarget result = obj.Result;
		if (result != null)
		{
			if (windowOnly)
			{
				node.Parameters["streamTargetPositionMode"] = "Caret";
				node.Parameters["streamX"] = "";
				node.Parameters["streamY"] = "";
			}
			else
			{
				node.Parameters["streamTargetPositionMode"] = "Coordinate";
				node.Parameters["streamX"] = result.X.ToString();
				node.Parameters["streamY"] = result.Y.ToString();
			}
			nint num = Win32Api.WindowFromPoint(new Win32Api.POINT
			{
				X = result.X,
				Y = result.Y
			});
			if (num != IntPtr.Zero)
			{
				nint ancestor = Win32Api.GetAncestor(num, 2u);
				string windowTitle = Win32Api.GetWindowTitle((ancestor != IntPtr.Zero) ? ancestor : num);
				if (!string.IsNullOrWhiteSpace(windowTitle) && !windowTitle.Equals("AutoMake", StringComparison.OrdinalIgnoreCase))
				{
					node.Parameters["streamTargetWindow"] = windowTitle;
				}
			}
			string value = CaptureAndZoomOutRegionToBase64(result.X, result.Y);
			if (!string.IsNullOrEmpty(value))
			{
				node.Parameters["streamScreenshot"] = value;
			}
			if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
			{
				workflowEditorViewModel.IsDirty = true;
				workflowEditorViewModel.SyncToWorkflow();
			}
		}
		mainWindow.WindowState = prevState;
		mainWindow.Activate();
		UpdatePropertiesPanel(node);
	}

	private static async Task ShowCountdownAsync(int seconds)
	{
		TextBlock label = new TextBlock
		{
			Text = seconds.ToString(),
			FontSize = 48.0,
			FontWeight = FontWeights.Bold,
			Foreground = (SolidColorBrush)new BrushConverter().ConvertFrom("#2196F3"),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock element = new TextBlock
		{
			Text = "Preparing the element to click...",
			FontSize = 12.0,
			Foreground = (SolidColorBrush)new BrushConverter().ConvertFrom("#90A4AE"),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(label);
		stackPanel.Children.Add(element);
		Window win = new Window
		{
			Width = 220.0,
			Height = 110.0,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = (SolidColorBrush)new BrushConverter().ConvertFrom("#E0101820"),
			Topmost = true,
			ShowInTaskbar = false,
			ShowActivated = false,
			Content = stackPanel
		};
		Rect workArea = SystemParameters.WorkArea;
		win.Left = workArea.Right - win.Width - 20.0;
		win.Top = workArea.Bottom - win.Height - 20.0;
		win.Show();
		for (int i = seconds; i >= 1; i--)
		{
			label.Text = i.ToString();
			await Task.Delay(1000);
		}
		win.Close();
	}

	private void TemplateBtn_Click(object sender, RoutedEventArgs e)
	{
		object dataContext = base.DataContext;
		WorkflowEditorViewModel vm = dataContext as WorkflowEditorViewModel;
		if (vm == null || !(sender is System.Windows.Controls.Button placementTarget))
		{
			return;
		}
		ContextMenu contextMenu = new ContextMenu();
		string text = null;
		foreach (WorkflowTemplate template2 in vm.Templates)
		{
			if (template2.Category != text)
			{
				if (text != null)
				{
					contextMenu.Items.Add(new Separator());
				}
				contextMenu.Items.Add(new MenuItem
				{
					Header = template2.Category,
					IsEnabled = false,
					FontWeight = FontWeights.Bold,
					Foreground = Brush("#2196F3")
				});
				text = template2.Category;
			}
			WorkflowTemplate template = template2;
			MenuItem menuItem = new MenuItem
			{
				Header = template.Name,
				ToolTip = template.Description
			};
			menuItem.Click += delegate
			{
				if (System.Windows.MessageBox.Show("Load template \"" + template.Name + "\"?\nWorkflow hiện tại sẽ bị thay thế.", "Xác nhận", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
				{
					vm.LoadTemplate(template);
				}
			};
			contextMenu.Items.Add(menuItem);
		}
		contextMenu.PlacementTarget = placementTarget;
		contextMenu.Placement = PlacementMode.Bottom;
		contextMenu.IsOpen = true;
	}

	private async void RecordBtn_Click(object sender, RoutedEventArgs e)
	{
		object dataContext = base.DataContext;
		if (!(dataContext is WorkflowEditorViewModel vm))
		{
			return;
		}
		Window mainWindow = System.Windows.Application.Current.MainWindow;
		WindowState previousState = mainWindow.WindowState;
		mainWindow.WindowState = WindowState.Minimized;
		await Task.Delay(300);
		int nextGetDataNumber = WorkflowEditorViewModel.GetNextGetDataNumber(vm.Nodes);
		UnifiedRecorderBar recorder = new UnifiedRecorderBar
		{
			Owner = null,
			CurrentStepPrefix = $"GetData{nextGetDataNumber}"
		};
		TaskCompletionSource<object?> recorderClosed = new TaskCompletionSource<object>();
		recorder.Closed += delegate
		{
			recorderClosed.TrySetResult(null);
		};
		recorder.Show();
		await recorderClosed.Task;
		mainWindow.WindowState = previousState;
		mainWindow.Activate();
		recorder.RestoreExternalWindowFocus();
		if (recorder.IsCancelled || recorder.RecordedSteps.Count == 0)
		{
			return;
		}
		await Task.Delay(300);
		vm.IsDirty = true;
		StepNodeViewModel stepNodeViewModel = vm.Nodes.LastOrDefault();
		double x = stepNodeViewModel?.Location.X ?? 300.0;
		double num = ((stepNodeViewModel != null) ? (stepNodeViewModel.Location.Y + 80.0) : 100.0);
		int num2 = 0;
		for (int num3 = 0; num3 < recorder.RecordedSteps.Count; num3++)
		{
			RecordedStepData recordedStepData = recorder.RecordedSteps[num3];
			if (recordedStepData.Type == StepType.MouseMove && ((num3 > 0 && recorder.RecordedSteps[num3 - 1].Type == StepType.MouseScroll) || (num3 + 1 < recorder.RecordedSteps.Count && recorder.RecordedSteps[num3 + 1].Type == StepType.MouseScroll)))
			{
				continue;
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>(recordedStepData.Parameters);
			string name = WorkflowEditorViewModel.GetDefaultName(recordedStepData.Type);
			string targetLabel = GetTargetLabel(dictionary.GetValueOrDefault("elementName")?.ToString(), dictionary.GetValueOrDefault("automationId")?.ToString(), dictionary.GetValueOrDefault("className")?.ToString());
			if (recordedStepData.Type == StepType.HotKey)
			{
				string text = StepNodeViewModel.FormatHotKeyLabel(dictionary.GetValueOrDefault("modifiers")?.ToString(), dictionary.GetValueOrDefault("key")?.ToString());
				if (!string.IsNullOrWhiteSpace(text))
				{
					name = WorkflowEditorViewModel.GetDefaultName(recordedStepData.Type) + " (" + text + ")";
				}
			}
			else if (recordedStepData.Type == StepType.MouseScroll)
			{
				dictionary["scrollMode"] = "Wheel";
				if (!string.IsNullOrWhiteSpace(targetLabel))
				{
					name = "Mouse Scroll (" + targetLabel + ")";
				}
			}
			else
			{
				StepType type = recordedStepData.Type;
				bool flag = (((uint)type <= 2u || type == StepType.ClickContinues) ? true : false);
				if (flag && !string.IsNullOrWhiteSpace(targetLabel))
				{
					name = WorkflowEditorViewModel.GetDefaultName(recordedStepData.Type) + " (" + targetLabel + ")";
				}
				else if (recordedStepData.Type == StepType.MouseMove)
				{
					string text2 = ((!string.IsNullOrWhiteSpace(targetLabel)) ? targetLabel : $"{dictionary.GetValueOrDefault("x")}, {dictionary.GetValueOrDefault("y")}");
					name = "Mouse Move (" + text2 + ")";
				}
				else if (recordedStepData.Type == StepType.ReadScreenText)
				{
					name = ((!string.IsNullOrWhiteSpace(targetLabel)) ? ("GetData (" + targetLabel + ")") : ((!recordedStepData.Parameters.TryGetValue("stepName", out object value) || value == null || string.IsNullOrWhiteSpace(value.ToString())) ? $"GetData{WorkflowEditorViewModel.GetNextGetDataNumber(vm.Nodes)}" : value.ToString()));
				}
				else if (recordedStepData.Type == StepType.OpenEdge)
				{
					string text3 = dictionary.GetValueOrDefault("url")?.ToString();
					name = ((!string.IsNullOrWhiteSpace(text3)) ? ("Open Edge (" + text3 + ")") : "Open Edge");
				}
				else if (recordedStepData.Type == StepType.MaximizeWindow)
				{
					string text4 = dictionary.GetValueOrDefault("windowTitle")?.ToString();
					name = ((!string.IsNullOrWhiteSpace(text4)) ? ("Maximize Window (" + text4 + ")") : "Maximize Window");
				}
				else if (recordedStepData.Type == StepType.WaitForImage)
				{
					dictionary.Remove("screenshotData");
					name = ((!string.IsNullOrWhiteSpace(targetLabel)) ? ("Wait For Image (" + targetLabel + ")") : ((!recordedStepData.Parameters.TryGetValue("elementName", out object value2) || value2 == null || string.IsNullOrWhiteSpace(value2.ToString())) ? "Wait For Image" : $"Wait For Image ({value2})"));
				}
			}
			StepNodeViewModel stepNodeViewModel2 = new StepNodeViewModel
			{
				StepType = recordedStepData.Type,
				Name = name,
				Location = new System.Windows.Point(x, num),
				Parameters = dictionary
			};
			vm.Nodes.Add(stepNodeViewModel2);
			stepNodeViewModel2.RaiseSummaryChanged();
			num += 160.0;
			num2++;
		}
		vm.SyncToWorkflow();
	}

	private void BuildSetDataForm(StepNodeViewModel node)
	{
		EnsureParam(node, "outputMode", "Paste");
		EnsureParam(node, "windowTitle", "");
		EnsureParam(node, "delayMs", "200");
		TrackHelpField("outputMode", Loc.T("Phương thức xuất", "Output Mode", "출력 모드"));
		TrackHelpField("windowTitle", Loc.T("Tiêu đề cửa sổ cần focus", "Target Window Title", "대상 창 제목"));
		TrackHelpField("delayMs", Loc.T("Độ trễ giữa các biến (ms)", "Delay between items (ms)", "항목 간 지연 (ms)"));
		TrackHelpField("setDataItems", Loc.T("Danh sách biến cần xuất", "Variables to Output", "출력할 변수 목록"));
		TrackHelpField("dataType", Loc.T("Loại dữ liệu", "Data Type", "데이터 유형"));
		TrackHelpField("actionAfter", Loc.T("Sau khi dán", "Action After", "붙여넣기 후 동작"));
		TrackHelpField("imageResizeMode", Loc.T("Chế độ chỉnh cỡ ảnh", "Image Resize Mode", "이미지 크기 조정 모드"));
		AddSectionHeader(Loc.T("\ud83d\udce4 SetData — Xuất / Dán dữ liệu", "\ud83d\udce4 SetData — Output / Paste Data", "\ud83d\udce4 SetData — 데이터 출력/붙여넣기"));
		BuildCombo(node, "outputMode", Loc.T("Phương thức xuất", "Output Mode", "출력 모드"), new string[4] { "Paste", "Type", "CopyToClipboard", "ShowPopup" });
		BuildField(node, "windowTitle", Loc.T("Tiêu đề cửa sổ (để trống = hiện tại)", "Target Window Title (empty = current)", "대상 창 제목 (비워두면 현재 창)"));
		BuildField(node, "delayMs", Loc.T("Độ trễ giữa các biến (ms, mặc định: 200)", "Delay between items (ms, default: 200)", "항목 간 지연 (ms, 기본값: 200)"));
		BuildSep();
		string json = node.Parameters.GetValueOrDefault("setDataItems")?.ToString();
		List<SetDataItem> items = SetDataItem.DeserializeList(json);
		if (items.Count == 0)
		{
			string variableName = node.Parameters.GetValueOrDefault("variableName")?.ToString() ?? "{{GetData_Table1}}";
			string dataType = node.Parameters.GetValueOrDefault("dataType")?.ToString() ?? "Auto";
			string actionAfter = ((node.Parameters.GetValueOrDefault("pressEnter")?.ToString() == "true") ? "Enter" : "None");
			string imageResizeMode = node.Parameters.GetValueOrDefault("imageResizeMode")?.ToString() ?? "Original";
			int result;
			int imageScalePercent = (int.TryParse(node.Parameters.GetValueOrDefault("imageScalePercent")?.ToString(), out result) ? result : 100);
			int result2;
			int imageWidth = (int.TryParse(node.Parameters.GetValueOrDefault("imageWidth")?.ToString(), out result2) ? result2 : 0);
			int result3;
			int imageHeight = (int.TryParse(node.Parameters.GetValueOrDefault("imageHeight")?.ToString(), out result3) ? result3 : 0);
			bool imageKeepAspectRatio = node.Parameters.GetValueOrDefault("imageKeepAspectRatio")?.ToString() != "false";
			items.Add(new SetDataItem
			{
				VariableName = variableName,
				DataType = dataType,
				ActionAfter = actionAfter,
				ImageResizeMode = imageResizeMode,
				ImageScalePercent = imageScalePercent,
				ImageWidth = imageWidth,
				ImageHeight = imageHeight,
				ImageKeepAspectRatio = imageKeepAspectRatio
			});
			node.Parameters["setDataItems"] = SetDataItem.SerializeList(items);
		}
		string[] representativeVars = new string[3] { "{{GetData_Table1}}", "{{GetData_Data1}}", "{{GetData_Image1}}" };
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock element = new TextBlock
		{
			Text = Loc.T($"\ud83d\udccb Danh sách biến xuất ({items.Count})", $"\ud83d\udccb Variables to Output ({items.Count})", $"\ud83d\udccb 출력 변수 ({items.Count})"),
			FontSize = 12.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#38BDF8"),
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(element, 0);
		grid.Children.Add(element);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = Loc.T("➕ Thêm biến", "➕ Add Variable", "➕ 변수 추가"),
			Background = Brush("#0284C7"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold
		};
		button.Click += delegate
		{
			string variableName2 = representativeVars.FirstOrDefault((string v) => !items.Any((SetDataItem i) => i.VariableName == v)) ?? representativeVars[0];
			items.Add(new SetDataItem
			{
				VariableName = variableName2,
				DataType = "Auto",
				ActionAfter = "Enter"
			});
			SaveItems();
			UpdatePropertiesPanel(node);
		};
		Grid.SetColumn(button, 1);
		grid.Children.Add(button);
		ParamsPanel.Children.Add(grid);
		for (int num = 0; num < items.Count; num++)
		{
			int idx = num;
			SetDataItem item = items[idx];
			Border border = new Border
			{
				Background = Brush("#1E293B"),
				BorderBrush = Brush("#64748B"),
				BorderThickness = new Thickness(1.2),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(10.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			StackPanel stackPanel = new StackPanel();
			Grid grid2 = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			};
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			Border border2 = new Border
			{
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#38BDF8"),
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(6.0, 2.0, 6.0, 2.0),
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			border2.Child = new TextBlock
			{
				Text = $"#{idx + 1}",
				Foreground = Brush("#38BDF8"),
				FontWeight = FontWeights.Bold,
				FontSize = 10.0
			};
			Grid.SetColumn(border2, 0);
			grid2.Children.Add(border2);
			TextBlock itemTitle = new TextBlock
			{
				Text = item.VariableName,
				Foreground = Brush("#F1F5F9"),
				FontWeight = FontWeights.SemiBold,
				FontSize = 11.0,
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis
			};
			Grid.SetColumn(itemTitle, 1);
			grid2.Children.Add(itemTitle);
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal
			};
			if (idx > 0)
			{
				System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
				{
					Content = "▲",
					Width = 24.0,
					Height = 20.0,
					Padding = new Thickness(0.0),
					Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
					Background = Brush("#334155"),
					Foreground = System.Windows.Media.Brushes.White,
					FontSize = 9.0,
					ToolTip = "Move Up"
				};
				button2.Click += delegate
				{
					List<SetDataItem> list = items;
					int index = idx;
					List<SetDataItem> list2 = items;
					int index2 = idx - 1;
					SetDataItem value = items[idx - 1];
					SetDataItem value2 = items[idx];
					list[index] = value;
					list2[index2] = value2;
					SaveItems();
					UpdatePropertiesPanel(node);
				};
				stackPanel2.Children.Add(button2);
			}
			if (idx < items.Count - 1)
			{
				System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
				{
					Content = "▼",
					Width = 24.0,
					Height = 20.0,
					Padding = new Thickness(0.0),
					Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
					Background = Brush("#334155"),
					Foreground = System.Windows.Media.Brushes.White,
					FontSize = 9.0,
					ToolTip = "Move Down"
				};
				button3.Click += delegate
				{
					List<SetDataItem> list = items;
					int index = idx;
					List<SetDataItem> list2 = items;
					int index2 = idx + 1;
					SetDataItem value = items[idx + 1];
					SetDataItem value2 = items[idx];
					list[index] = value;
					list2[index2] = value2;
					SaveItems();
					UpdatePropertiesPanel(node);
				};
				stackPanel2.Children.Add(button3);
			}
			if (items.Count > 1)
			{
				System.Windows.Controls.Button button4 = new System.Windows.Controls.Button
				{
					Content = "❌",
					Width = 24.0,
					Height = 20.0,
					Padding = new Thickness(0.0),
					Background = Brush("#7F1D1D"),
					Foreground = System.Windows.Media.Brushes.White,
					FontSize = 8.0,
					ToolTip = "Delete variable"
				};
				button4.Click += delegate
				{
					items.RemoveAt(idx);
					SaveItems();
					UpdatePropertiesPanel(node);
				};
				stackPanel2.Children.Add(button4);
			}
			Grid.SetColumn(stackPanel2, 2);
			grid2.Children.Add(stackPanel2);
			stackPanel.Children.Add(grid2);
			TextBlock element2 = new TextBlock
			{
				Text = Loc.T("Biến dữ liệu:", "Variable to Output:", "출력할 변수:"),
				Foreground = Brush("#94A3B8"),
				FontSize = 10.0,
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			};
			stackPanel.Children.Add(element2);
			System.Windows.Controls.TextBox vBox = new System.Windows.Controls.TextBox
			{
				Text = item.VariableName,
				Foreground = Brush("#F1F5F9"),
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#3B82F6"),
				CaretBrush = Brush("#60A5FA"),
				Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
				FontSize = 11.0,
				FontFamily = new System.Windows.Media.FontFamily("Consolas")
			};
			vBox.TextChanged += delegate
			{
				item.VariableName = vBox.Text;
				itemTitle.Text = vBox.Text;
				SaveItems();
			};
			stackPanel.Children.Add(vBox);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 6.0)
			};
			string[] array = representativeVars;
			foreach (string repVar in array)
			{
				TextBlock tb = new TextBlock
				{
					Text = repVar,
					Foreground = Brush("#38BDF8"),
					FontSize = 10.0,
					FontWeight = FontWeights.Medium,
					FontFamily = new System.Windows.Media.FontFamily("Consolas"),
					Margin = new Thickness(0.0, 0.0, 12.0, 2.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = Loc.T("Bấm để chọn", "Click to select", "선택하려면 클릭")
				};
				tb.MouseEnter += delegate
				{
					tb.TextDecorations = TextDecorations.Underline;
				};
				tb.MouseLeave += delegate
				{
					tb.TextDecorations = null;
				};
				tb.MouseLeftButtonDown += delegate
				{
					vBox.Text = repVar;
					item.VariableName = repVar;
					itemTitle.Text = repVar;
					SaveItems();
				};
				wrapPanel.Children.Add(tb);
			}
			stackPanel.Children.Add(wrapPanel);
			Grid grid3 = new Grid
			{
				Margin = new Thickness(0.0, 2.0, 0.0, 6.0)
			};
			grid3.ColumnDefinitions.Add(new ColumnDefinition());
			grid3.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(8.0)
			});
			grid3.ColumnDefinitions.Add(new ColumnDefinition());
			StackPanel stackPanel3 = new StackPanel();
			stackPanel3.Children.Add(new TextBlock
			{
				Text = Loc.T("Loại dữ liệu:", "Data Type:", "데이터 유형:"),
				Foreground = Brush("#94A3B8"),
				FontSize = 10.0,
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			});
			System.Windows.Controls.ComboBox dtCb = new System.Windows.Controls.ComboBox
			{
				ItemsSource = new string[4] { "Auto", "Table", "Image", "Text" },
				SelectedItem = item.DataType,
				Foreground = System.Windows.Media.Brushes.White,
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
				FontSize = 10.5
			};
			stackPanel3.Children.Add(dtCb);
			Grid.SetColumn(stackPanel3, 0);
			grid3.Children.Add(stackPanel3);
			StackPanel stackPanel4 = new StackPanel();
			stackPanel4.Children.Add(new TextBlock
			{
				Text = Loc.T("Sau khi dán:", "Action After:", "붙여넣기 후:"),
				Foreground = Brush("#94A3B8"),
				FontSize = 10.0,
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			});
			System.Windows.Controls.ComboBox actCb = new System.Windows.Controls.ComboBox
			{
				ItemsSource = new string[4] { "None", "Enter", "Tab", "Space" },
				SelectedItem = item.ActionAfter,
				Foreground = System.Windows.Media.Brushes.White,
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
				FontSize = 10.5
			};
			actCb.SelectionChanged += delegate
			{
				item.ActionAfter = actCb.SelectedItem?.ToString() ?? "None";
				SaveItems();
			};
			stackPanel4.Children.Add(actCb);
			Grid.SetColumn(stackPanel4, 2);
			grid3.Children.Add(stackPanel4);
			stackPanel.Children.Add(grid3);
			StackPanel imgBox = new StackPanel
			{
				Margin = new Thickness(0.0, 2.0, 0.0, 4.0)
			};
			TextBlock element3 = new TextBlock
			{
				Text = Loc.T("\ud83d\uddbc\ufe0f Kích thước ảnh:", "\ud83d\uddbc\ufe0f Image Resize:", "\ud83d\uddbc\ufe0f 이미지 크기:"),
				Foreground = Brush("#38BDF8"),
				FontSize = 10.0,
				FontWeight = FontWeights.SemiBold,
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			};
			imgBox.Children.Add(element3);
			System.Windows.Controls.ComboBox rzModeCb = new System.Windows.Controls.ComboBox
			{
				ItemsSource = new string[3] { "Original", "ScalePercent", "CustomPixels" },
				SelectedItem = item.ImageResizeMode,
				Foreground = System.Windows.Media.Brushes.White,
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(6.0, 3.0, 6.0, 3.0),
				FontSize = 10.0
			};
			imgBox.Children.Add(rzModeCb);
			StackPanel scalePnl = new StackPanel
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
			};
			scalePnl.Children.Add(new TextBlock
			{
				Text = Loc.T("Tỷ lệ thu phóng (%):", "Scale (%):", "배율 (%):"),
				Foreground = Brush("#94A3B8"),
				FontSize = 9.5
			});
			System.Windows.Controls.TextBox scaleTb = new System.Windows.Controls.TextBox
			{
				Text = item.ImageScalePercent.ToString(),
				Foreground = System.Windows.Media.Brushes.White,
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
				FontSize = 10.0
			};
			scaleTb.TextChanged += delegate
			{
				if (int.TryParse(scaleTb.Text, out var result4))
				{
					item.ImageScalePercent = result4;
				}
				SaveItems();
			};
			scalePnl.Children.Add(scaleTb);
			imgBox.Children.Add(scalePnl);
			StackPanel pxPnl = new StackPanel
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
			};
			pxPnl.Children.Add(new TextBlock
			{
				Text = Loc.T("Rộng x Cao (px - để trống = tự tính):", "Width x Height (px - empty = auto):", "가로 x 세로 (px - 비워두면 자동):"),
				Foreground = Brush("#94A3B8"),
				FontSize = 9.5
			});
			Grid grid4 = new Grid();
			grid4.ColumnDefinitions.Add(new ColumnDefinition());
			grid4.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(6.0)
			});
			grid4.ColumnDefinitions.Add(new ColumnDefinition());
			System.Windows.Controls.TextBox wTb = new System.Windows.Controls.TextBox
			{
				Text = ((item.ImageWidth > 0) ? item.ImageWidth.ToString() : ""),
				Foreground = System.Windows.Media.Brushes.White,
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
				FontSize = 10.0
			};
			wTb.TextChanged += delegate
			{
				item.ImageWidth = (int.TryParse(wTb.Text, out var result4) ? result4 : 0);
				SaveItems();
			};
			System.Windows.Controls.TextBox hTb = new System.Windows.Controls.TextBox
			{
				Text = ((item.ImageHeight > 0) ? item.ImageHeight.ToString() : ""),
				Foreground = System.Windows.Media.Brushes.White,
				Background = Brush("#0F172A"),
				BorderBrush = Brush("#334155"),
				Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
				FontSize = 10.0
			};
			hTb.TextChanged += delegate
			{
				item.ImageHeight = (int.TryParse(hTb.Text, out var result4) ? result4 : 0);
				SaveItems();
			};
			Grid.SetColumn(wTb, 0);
			Grid.SetColumn(hTb, 2);
			grid4.Children.Add(wTb);
			grid4.Children.Add(hTb);
			pxPnl.Children.Add(grid4);
			System.Windows.Controls.CheckBox checkBox = new System.Windows.Controls.CheckBox
			{
				Content = Loc.T("Giữ tỷ lệ (Keep Aspect Ratio)", "Keep Aspect Ratio", "가로세로 비율 유지"),
				IsChecked = item.ImageKeepAspectRatio,
				Foreground = Brush("#E2E8F0"),
				FontSize = 10.0,
				Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
			};
			checkBox.Checked += delegate
			{
				item.ImageKeepAspectRatio = true;
				SaveItems();
			};
			checkBox.Unchecked += delegate
			{
				item.ImageKeepAspectRatio = false;
				SaveItems();
			};
			pxPnl.Children.Add(checkBox);
			imgBox.Children.Add(pxPnl);
			rzModeCb.SelectionChanged += delegate
			{
				UpdateItemResize();
			};
			dtCb.SelectionChanged += delegate
			{
				item.DataType = dtCb.SelectedItem?.ToString() ?? "Auto";
				UpdateItemResize();
			};
			UpdateItemResize();
			stackPanel.Children.Add(imgBox);
			border.Child = stackPanel;
			ParamsPanel.Children.Add(border);
			void UpdateItemResize()
			{
				string text = rzModeCb.SelectedItem?.ToString() ?? "Original";
				item.ImageResizeMode = text;
				string text2 = dtCb.SelectedItem?.ToString() ?? "Auto";
				bool flag = text2 == "Image" || text2 == "Auto" || item.VariableName.Contains("Image", StringComparison.OrdinalIgnoreCase);
				imgBox.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
				scalePnl.Visibility = ((!flag || !(text == "ScalePercent")) ? Visibility.Collapsed : Visibility.Visible);
				pxPnl.Visibility = ((!flag || !(text == "CustomPixels")) ? Visibility.Collapsed : Visibility.Visible);
				SaveItems();
			}
		}
		void SaveItems()
		{
			node.Parameters["setDataItems"] = SetDataItem.SerializeList(items);
			if (items.Count > 0)
			{
				node.Parameters["variableName"] = items[0].VariableName;
				node.Parameters["dataType"] = items[0].DataType;
				node.Parameters["pressEnter"] = ((items[0].ActionAfter == "Enter") ? "true" : "false");
				node.Parameters["imageResizeMode"] = items[0].ImageResizeMode;
				node.Parameters["imageScalePercent"] = items[0].ImageScalePercent.ToString();
				node.Parameters["imageWidth"] = ((items[0].ImageWidth > 0) ? items[0].ImageWidth.ToString() : "");
				node.Parameters["imageHeight"] = ((items[0].ImageHeight > 0) ? items[0].ImageHeight.ToString() : "");
				node.Parameters["imageKeepAspectRatio"] = (items[0].ImageKeepAspectRatio ? "true" : "false");
			}
			if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
			{
				workflowEditorViewModel.IsDirty = true;
			}
			node.RaiseSummaryChanged();
		}
	}

	private void BuildHttpRequestForm(StepNodeViewModel node)
	{
		EnsureParam(node, "_curlImport", "");
		EnsureParam(node, "url", "");
		EnsureParam(node, "method", "GET");
		EnsureParam(node, "authType", "None");
		EnsureParam(node, "authValue", "");
		EnsureParam(node, "authHeader", "X-API-Key");
		EnsureParam(node, "contentType", "application/json");
		EnsureParam(node, "body", "");
		EnsureParam(node, "headers", "");
		EnsureParam(node, "outputBody", "responseBody");
		EnsureParam(node, "outputStatus", "responseStatus");
		EnsureParam(node, "responseJsonPath", "");
		EnsureParam(node, "jsonPathOutput", "apiResult");
		EnsureParam(node, "resultMode", "AutoExtract");
		EnsureParam(node, "timeoutMs", "60000");
		EnsureParam(node, "showProcessingPopup", "true");
		EnsureParam(node, "enableStreaming", "false");
		EnsureParam(node, "streamMode", "PasteRichFormat");
		EnsureParam(node, "streamTargetWindow", "");
		EnsureParam(node, "streamTokenJsonPath", "");
		EnsureParam(node, "streamDelayMs", "0");
		EnsureParam(node, "parseMode", (!node.Parameters.TryGetValue("resultMode", out object value)) ? "AutoExtract" : (value?.ToString() ?? "AutoExtract"));
		EnsureParam(node, "outputVariable", (!node.Parameters.TryGetValue("jsonPathOutput", out object value2)) ? "apiResult" : (value2?.ToString() ?? "apiResult"));
		EnsureParam(node, "jsonPaths", (!node.Parameters.TryGetValue("responseJsonPath", out object value3)) ? "" : (value3?.ToString() ?? ""));
		EnsureParam(node, "fieldNames", "text, answer, result, content, output");
		EnsureParam(node, "regexPattern", "");
		EnsureParam(node, "regexGroup", "1");
		EnsureParam(node, "pythonCode", "# input_text = raw response\n# data = JSON parsed into dict/list\n# Assign the final result to the variable result\nresult = data[\"outputs\"][0][\"outputs\"][0][\"results\"][\"message\"][\"text\"]");
		EnsureParam(node, "pythonExecutable", "python");
		EnsureParam(node, "pythonTimeoutSeconds", "30");
		EnsureParam(node, "input_value", "");
		string text = node.Parameters["input_value"]?.ToString() ?? "";
		if (string.IsNullOrEmpty(text))
		{
			Match match = Regex.Match(node.Parameters["body"]?.ToString() ?? "", "\"input_value\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.Singleline);
			if (!match.Success && !string.IsNullOrWhiteSpace(node.Parameters["_curlImport"]?.ToString()))
			{
				match = Regex.Match(node.Parameters["_curlImport"].ToString(), "\"input_value\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.Singleline);
			}
			if (match.Success)
			{
				try
				{
					text = Regex.Unescape(match.Groups[1].Value);
				}
				catch
				{
					text = match.Groups[1].Value;
				}
				node.Parameters["input_value"] = text;
			}
		}
		string text2 = node.Parameters["_curlImport"]?.ToString() ?? "";
		if (string.IsNullOrWhiteSpace(node.Parameters["url"]?.ToString()) && !string.IsNullOrWhiteSpace(text2))
		{
			string text3 = node.Parameters["authValue"]?.ToString() ?? "";
			ResetCurlParameters(node, text3);
			ApplyCurlToNode(text2, node);
			if (!string.IsNullOrWhiteSpace(text3))
			{
				ApplyQuickApiKey(node, text3);
			}
		}
		AddSectionHeader(Loc.T("⚡ Thiết lập nhanh", "⚡ Quick setup", "⚡ 빠른 설정"));
		TrackHelpField("_curlImport", Loc.T("Lệnh CURL", "CURL command", "CURL 명령"));
		TrackHelpField("authValue", Loc.T("API Key / Token xác thực", "API Key / Auth Token", "API 키 / 인증 토큰"));
		TrackHelpField("input_value", Loc.T("Nội dung đầu vào (Prompt / input_value)", "Input Value / Prompt", "입력 값 / 프롬프트"));
		AddLabel(Loc.T("Lệnh CURL", "CURL command", "CURL 명령"));
		PasswordBox keyBox = null;
		System.Windows.Controls.TextBox inputBox = null;
		bool isSyncing = false;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		TextBlock parseStatus = new TextBlock
		{
			Foreground = Brush("#66BB6A"),
			FontSize = 10.0,
			Margin = new Thickness(0.0, 4.0, 0.0, 8.0),
			TextWrapping = TextWrapping.Wrap
		};
		System.Windows.Controls.TextBox curlBox = new System.Windows.Controls.TextBox
		{
			Text = text2,
			Foreground = Brush("#E0E0E0"),
			Background = Brush("#0A0F1A"),
			BorderBrush = Brush("#2196F3"),
			CaretBrush = Brush("#2196F3"),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontSize = 11.0,
			FontFamily = new System.Windows.Media.FontFamily("Consolas"),
			AcceptsReturn = true,
			MinLines = 3,
			MaxLines = 8,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Tag = "_curlImport",
			ToolTip = Loc.T("Dán lệnh CURL để tự động điền cấu hình", "Paste a CURL command to auto-configure the request", "CURL 명령을 붙여넣어 요청을 자동 구성합니다")
		};
		stackPanel.Children.Add(CreateTemplateBtn(Loc.T("⚡ Chat Cơ bản", "⚡ Standard Chat", "⚡ 기본 챗"), Loc.T("Mẫu CURL AI service cơ bản (input_value)", "Standard AI service CURL template", "기본 AI service CURL 템플릿"), delegate
		{
			string text9 = keyBox?.Password ?? "";
			string text10 = ((!string.IsNullOrWhiteSpace(text9)) ? text9 : "<your api key>");
			string text11 = EscapeJsonVal(inputBox?.Text ?? "hello world!");
			curlBox.Text = "curl --request POST \\\n  --url \u0027https://api.example.com/v1/chat\u0027 \\\n  --header \u0027Content-Type: application/json\u0027 \\\n  --header \"x-api-key: " + text10 + "\" \\\n  --data \u0027{\n    \"input_type\": \"chat\",\n    \"output_type\": \"chat\",\n    \"input_value\": \"" + text11 + "\"\n  }\u0027";
		}));
		stackPanel.Children.Add(CreateTemplateBtn(Loc.T("\ud83e\udde0 Chat mở rộng", "\ud83e\udde0 Advanced Chat", "\ud83e\udde0 고급 채팅"), Loc.T("Mẫu CURL mở rộng (input_value + input_value và context)", "Extended CURL template with input_value and context", "고급 채팅 프롬프트가 포함된 확장 CURL 템플릿"), delegate
		{
			string text9 = keyBox?.Password ?? "";
			string text10 = ((!string.IsNullOrWhiteSpace(text9)) ? text9 : "<your api key>");
			string text11 = EscapeJsonVal(inputBox?.Text ?? "hello world!");
			curlBox.Text = "curl --request POST \\\n  --url \u0027https://api.example.com/v1/chat\u0027 \\\n  --header \u0027Content-Type: application/json\u0027 \\\n  --header \"x-api-key: " + text10 + "\" \\\n  --data \u0027{\n    \"input_type\": \"chat\",\n    \"output_type\": \"chat\",\n    \"input_value\": \"" + text11 + "\",\n    \"context\": \"Summarize the input and suggest next steps\"\n  }\u0027";
		}));
		ParamsPanel.Children.Add(stackPanel);
		curlBox.TextChanged += delegate(object s, TextChangedEventArgs _)
		{
			if (s is System.Windows.Controls.TextBox textBox)
			{
				node.Parameters["_curlImport"] = textBox.Text;
				string text9 = keyBox?.Password ?? "";
				ResetCurlParameters(node, text9);
				if (string.IsNullOrWhiteSpace(textBox.Text))
				{
					parseStatus.Text = Loc.T("Dán lệnh CURL để tự động điền URL, Method, Headers và Body.", "Paste CURL to auto-fill URL, method, headers and body.", "CURL을 붙여넣으면 URL, 메소드, 헤더 및 본문이 자동 완성됩니다.");
				}
				else
				{
					ApplyCurlToNode(textBox.Text, node);
					if (!string.IsNullOrWhiteSpace(text9))
					{
						ApplyQuickApiKey(node, text9);
					}
					if (!isSyncing && inputBox != null)
					{
						Match match2 = Regex.Match(textBox.Text, "\"input_value\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.Singleline);
						if (match2.Success)
						{
							isSyncing = true;
							try
							{
								string text10;
								try
								{
									text10 = Regex.Unescape(match2.Groups[1].Value);
								}
								catch
								{
									text10 = match2.Groups[1].Value;
								}
								inputBox.Text = text10;
								node.Parameters["input_value"] = text10;
							}
							finally
							{
								isSyncing = false;
							}
						}
					}
					string text11 = node.Parameters["method"]?.ToString() ?? "GET";
					string value4 = node.Parameters["url"]?.ToString() ?? "";
					parseStatus.Text = (string.IsNullOrWhiteSpace(value4) ? Loc.T("CURL chưa có URL hợp lệ.", "CURL has no valid URL yet.", "CURL에 유효한 URL이 없습니다.") : Loc.T("Đã phân tích CURL: " + text11 + ", URL hợp lệ.", "CURL parsed: " + text11 + ", valid URL.", "CURL 분석 완료: " + text11 + ", 유효한 URL."));
				}
			}
		};
		ParamsPanel.Children.Add(curlBox);
		ParamsPanel.Children.Add(parseStatus);
		AddLabel(Loc.T("API Key / Token xác thực", "API Key / Auth Token", "API 키 / 인증 토큰"));
		keyBox = new PasswordBox
		{
			Password = (node.Parameters["authValue"]?.ToString() ?? ""),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontSize = 11.0,
			ToolTip = Loc.T("Tự động nhận diện Bearer hoặc API Key từ CURL. Có thể dùng {{apiKey}} thay cho key thô.", "Auto-detects Bearer or API Key from CURL. You can use {{apiKey}}.", "CURL에서 Bearer 또는 API Key를 자동 감지합니다. {{apiKey}}를 사용할 수 있습니다.")
		};
		try
		{
			keyBox.Style = (Style)System.Windows.Application.Current.FindResource("MaterialDesignOutlinedPasswordBox");
		}
		catch
		{
		}
		keyBox.PasswordChanged += delegate
		{
			ApplyQuickApiKey(node, keyBox.Password);
		};
		ParamsPanel.Children.Add(keyBox);
		AddLabel(Loc.T("Nội dung đầu vào (Prompt / input_value)", "Input Value / Prompt", "입력 값 / 프롬프트"));
		inputBox = new System.Windows.Controls.TextBox
		{
			Text = text,
			Foreground = Brush("#F1F5F9"),
			Background = Brush("#0F172A"),
			BorderBrush = Brush("#3B82F6"),
			CaretBrush = Brush("#60A5FA"),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			FontSize = 11.0,
			FontFamily = new System.Windows.Media.FontFamily("Consolas"),
			AcceptsReturn = true,
			MinLines = 3,
			MaxLines = 8,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Tag = "input_value",
			ToolTip = Loc.T("Nhập nội dung/prompt hoặc {{biến}} — tự động đồng bộ vào input_value của CURL", "Enter prompt or {{variable}} — auto-syncs into CURL input_value", "프롬프트 또는 {{변수}} 입력 — CURL input_value에 자동 동기화")
		};
		inputBox.TextChanged += delegate
		{
			if (!isSyncing)
			{
				SyncInputValueToCurl(inputBox.Text);
			}
		};
		ParamsPanel.Children.Add(inputBox);
		BuildSep();
		AddSectionHeader(Loc.T("\ud83e\udde9 Bóc tách kết quả (Response Parsing)", "\ud83e\udde9 Response Parsing", "\ud83e\udde9 응답 파싱"));
		System.Windows.Controls.ComboBox parseModeCombo = BuildCombo(node, "parseMode", Loc.T("Chế độ bóc tách", "Parse mode", "파싱 모드"), new string[6] { "AutoExtract", "JsonPaths", "FieldNames", "Regex", "Python", "RawResponse" });
		BuildField(node, "outputVariable", Loc.T("Tên biến lưu kết quả (mặc định: apiResult)", "Variable to store parsed result (default: apiResult)", "결과 저장 변수 (기본값: apiResult)"));
		int count = ParamsPanel.Children.Count;
		BuildField(node, "jsonPaths", Loc.T("Các đường dẫn JSON Path dự phòng (mỗi dòng một đường dẫn)", "Fallback JSON Paths — one path per line", "대체 JSON Path (한 줄에 하나씩)"), multiline: true);
		StackPanel jsonPathPanel = MovePropertyControlsToPanel(count);
		int count2 = ParamsPanel.Children.Count;
		BuildField(node, "fieldNames", Loc.T("Các trường dữ liệu ưu tiên (phân cách bằng dấu phẩy)", "Preferred field names — comma separated", "우선 필드명 (쉼표로 구분)"));
		StackPanel fieldNamePanel = MovePropertyControlsToPanel(count2);
		int count3 = ParamsPanel.Children.Count;
		BuildField(node, "regexPattern", Loc.T("Mẫu Regular Expression", "Regex pattern", "정규식 패턴"), multiline: true);
		BuildField(node, "regexGroup", Loc.T("Nhóm Regex cần lấy (0 = toàn bộ, 1 = nhóm đầu)", "Result group to take (0 = whole match, 1 = first group)", "가져올 정규식 그룹 (0 = 전체, 1 = 첫 번째)"));
		StackPanel regexPanel = MovePropertyControlsToPanel(count3);
		int count4 = ParamsPanel.Children.Count;
		BuildField(node, "pythonCode", Loc.T("Mã Python — gán kết quả cuối cho 'result'", "Python code — assign final result to 'result'", "Python 코드 — 최종 결과를 'result'에 할당"), multiline: true);
		BuildField(node, "pythonExecutable", Loc.T("Lệnh hoặc đường dẫn Python (mặc định: python)", "Python command or path (default: python)", "Python 명령 또는 경로 (기본값: python)"));
		BuildField(node, "pythonTimeoutSeconds", Loc.T("Thời gian chờ Python (giây)", "Python timeout (seconds)", "Python 제한 시간 (초)"));
		StackPanel pythonPanel = MovePropertyControlsToPanel(count4);
		parseModeCombo.SelectionChanged += delegate
		{
			UpdateParseModePanels();
			string text9 = parseModeCombo.SelectedItem?.ToString();
			if (text9 != null)
			{
				node.Parameters["resultMode"] = text9;
			}
		};
		UpdateParseModePanels();
		BuildSep();
		AddSectionHeader(Loc.T("\ud83c\udfaf  Vị trí nhả dữ liệu & Hành động kết quả", "\ud83c\udfaf  Target Output & Action", "\ud83c\udfaf  대상 출력 위치 및 동작"));
		EnsureParam(node, "streamMode", "PasteRichFormat");
		EnsureParam(node, "streamTargetPositionMode", "Caret");
		EnsureParam(node, "streamX", "");
		EnsureParam(node, "streamY", "");
		EnsureParam(node, "streamScreenshot", "");
		System.Windows.Controls.ComboBox modeCombo = BuildCombo(node, "streamMode", Loc.T("Hành động nhả dữ liệu", "Output Action", "출력 동작"), new string[4] { "PasteRichFormat", "TypeText", "LivePopup", "None" });
		int count5 = ParamsPanel.Children.Count;
		BuildCombo(node, "streamTargetPositionMode", Loc.T("Vị trí nhả dữ liệu trong ứng dụng", "Target Insertion Position", "애플리케이션 내 출력 위치"), new string[2] { "Caret", "Coordinate" });
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal,
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		};
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = Loc.T("\ud83c\udfaf Soi Cửa sổ (Dán tại con trỏ nhấp nháy)", "\ud83c\udfaf Teach Window (Paste at Caret)", "\ud83c\udfaf 대상 창 지정 (커서 위치 붙여넣기)"),
			Background = Brush("#0D9488"),
			BorderBrush = Brush("#14B8A6"),
			BorderThickness = new Thickness(1.0),
			Foreground = System.Windows.Media.Brushes.White,
			Cursor = System.Windows.Input.Cursors.Hand,
			Padding = new Thickness(10.0, 6.0, 10.0, 6.0),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		button.Click += async delegate
		{
			await TeachHttpStreamTargetAsync(node, windowOnly: true);
		};
		stackPanel2.Children.Add(button);
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = Loc.T("\ud83c\udfaf Soi Tọa độ click", "\ud83c\udfaf Teach Coordinates", "\ud83c\udfaf 클릭 좌표 지정"),
			Background = Brush("#1E4E91"),
			BorderBrush = Brush("#2196F3"),
			BorderThickness = new Thickness(1.0),
			Foreground = System.Windows.Media.Brushes.White,
			Cursor = System.Windows.Input.Cursors.Hand,
			Padding = new Thickness(10.0, 6.0, 10.0, 6.0),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0
		};
		button2.Click += async delegate
		{
			await TeachHttpStreamTargetAsync(node);
		};
		stackPanel2.Children.Add(button2);
		ParamsPanel.Children.Add(stackPanel2);
		string text4 = node.Parameters.GetValueOrDefault("streamX")?.ToString();
		string text5 = node.Parameters.GetValueOrDefault("streamY")?.ToString();
		string text6 = node.Parameters.GetValueOrDefault("streamTargetWindow")?.ToString();
		string text7 = node.Parameters.GetValueOrDefault("streamScreenshot")?.ToString();
		string text8 = node.Parameters.GetValueOrDefault("streamTargetPositionMode")?.ToString() ?? "Caret";
		if (!string.IsNullOrEmpty(text4) || !string.IsNullOrEmpty(text6))
		{
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 2.0, 0.0, 6.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			if (!string.IsNullOrEmpty(text7))
			{
				Border border = new Border
				{
					Width = 64.0,
					Height = 44.0,
					BorderBrush = Brush("#38BDF8"),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(4.0),
					Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
				};
				try
				{
					byte[] buffer = Convert.FromBase64String(text7);
					BitmapImage bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.StreamSource = new MemoryStream(buffer);
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.EndInit();
					border.Child = new System.Windows.Controls.Image
					{
						Source = bitmapImage,
						Stretch = Stretch.UniformToFill
					};
				}
				catch
				{
				}
				Grid.SetColumn(border, 0);
				grid.Children.Add(border);
			}
			StackPanel stackPanel3 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			if (text8.Equals("Caret", StringComparison.OrdinalIgnoreCase))
			{
				stackPanel3.Children.Add(new TextBlock
				{
					Text = Loc.T("\ud83d\udccd Vị trí: Tại con trỏ văn bản đang nhấp nháy (Không click tọa độ)", "\ud83d\udccd Position: At current blinking cursor (No coordinate click)", "\ud83d\udccd 위치: 현재 깜빡이는 커서 위치 (좌표 클릭 없음)"),
					Foreground = Brush("#34D399"),
					FontSize = 10.0,
					FontWeight = FontWeights.Bold
				});
			}
			else if (!string.IsNullOrEmpty(text4) && !string.IsNullOrEmpty(text5))
			{
				stackPanel3.Children.Add(new TextBlock
				{
					Text = Loc.T("\ud83d\udccd Vị trí: Click tọa độ X=" + text4 + ", Y=" + text5, "\ud83d\udccd Position: Click X=" + text4 + ", Y=" + text5, "\ud83d\udccd 위치: 좌표 클릭 X=" + text4 + ", Y=" + text5),
					Foreground = Brush("#38BDF8"),
					FontSize = 10.0,
					FontWeight = FontWeights.Bold
				});
			}
			if (!string.IsNullOrEmpty(text6))
			{
				stackPanel3.Children.Add(new TextBlock
				{
					Text = Loc.T("Cửa sổ: " + text6, "Window: " + text6, "창: " + text6),
					Foreground = Brush("#94A3B8"),
					FontSize = 10.0,
					TextTrimming = TextTrimming.CharacterEllipsis
				});
			}
			if (!string.IsNullOrEmpty(text4) || !string.IsNullOrEmpty(text5))
			{
				System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
				{
					Content = Loc.T("\ud83e\uddf9 Xóa tọa độ click (Chuyển sang con trỏ nhấp nháy)", "\ud83e\uddf9 Clear coordinates (Switch to Caret)", "\ud83e\uddf9 클릭 좌표 삭제 (커서 위치로 전환)"),
					Background = System.Windows.Media.Brushes.Transparent,
					BorderBrush = Brush("#475569"),
					BorderThickness = new Thickness(1.0),
					Foreground = Brush("#CBD5E1"),
					Cursor = System.Windows.Input.Cursors.Hand,
					Padding = new Thickness(6.0, 2.0, 6.0, 2.0),
					FontSize = 9.5,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
					Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
				};
				button3.Click += delegate
				{
					node.Parameters["streamX"] = "";
					node.Parameters["streamY"] = "";
					node.Parameters["streamTargetPositionMode"] = "Caret";
					if (base.DataContext is WorkflowEditorViewModel workflowEditorViewModel)
					{
						workflowEditorViewModel.IsDirty = true;
						workflowEditorViewModel.SyncToWorkflow();
					}
					UpdatePropertiesPanel(node);
				};
				stackPanel3.Children.Add(button3);
			}
			Grid.SetColumn(stackPanel3, 1);
			grid.Children.Add(stackPanel3);
			ParamsPanel.Children.Add(grid);
		}
		BuildField(node, "streamTargetWindow", Loc.T("Cửa sổ đích cần nhả dữ liệu (để trống = cửa sổ hiện tại)", "Target window to output into (empty = active window)", "출력할 대상 창 (비워두면 현재 창)"));
		StackPanel targetPanel = MovePropertyControlsToPanel(count5);
		modeCombo.SelectionChanged += delegate
		{
			string text9 = modeCombo.SelectedItem?.ToString();
			if (text9 != null)
			{
				node.Parameters["streamMode"] = text9;
			}
			UpdateTargetVisibility();
		};
		UpdateTargetVisibility();
		BuildSep();
		AddSectionHeader(Loc.T("⚡  Tùy chọn Real-time AI Streaming (Server-Sent Events)", "⚡  Real-time AI Streaming Option (SSE)", "⚡  실시간 AI 스트리밍 옵션 (SSE)"));
		ToggleButton toggleButton = BuildToggleField(node, "enableStreaming", Loc.T("Bật nhận luồng dữ liệu thời gian thực (Server-Sent Events)", "Enable real-time response streaming (Server-Sent Events)", "실시간 스트리밍 활성화 (Server-Sent Events)"));
		int count6 = ParamsPanel.Children.Count;
		BuildField(node, "streamTokenJsonPath", Loc.T("JSON Path trích xuất token (để trống = Tự nhận diện)", "Token JSON Path (empty = Auto-detect)", "토큰 JSON Path (비워두면 자동 감지)"));
		BuildField(node, "streamDelayMs", Loc.T("Tốc độ gõ chữ / Độ trễ giữa các ký tự (ms, mặc định: 0 - tốc độ bình thường)", "Typing speed / Delay between characters (ms, default: 0 - normal speed)", "타이핑 속도 / 문자 간 지연 (ms, 기본값: 0 - 정상 속도)"));
		StackPanel ssePanel = MovePropertyControlsToPanel(count6);
		toggleButton.Checked += delegate
		{
			UpdateSseVisibility();
		};
		toggleButton.Unchecked += delegate
		{
			UpdateSseVisibility();
		};
		UpdateSseVisibility();
		BuildToggleField(node, "showProcessingPopup", "Show circular AI Processing loading popup");
		System.Windows.Controls.Button button4 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udc41 Test AI Processing Popup",
			Height = 26.0,
			Padding = new Thickness(12.0, 2.0, 12.0, 2.0),
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Background = Brush("#1D4ED8"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 4.0, 0.0, 8.0),
			ToolTip = "Click to test the circular AI Processing loading orb preview"
		};
		button4.Click += delegate
		{
			object value4;
			string method = ((!node.Parameters.TryGetValue("method", out value4)) ? "POST" : (value4?.ToString() ?? "POST"));
			object value5;
			string url = ((!node.Parameters.TryGetValue("url", out value5)) ? "https://api.openai.com/v1/chat/completions" : (value5?.ToString() ?? "https://api.openai.com/v1/chat/completions"));
			HttpProcessingPopup p = HttpProcessingPopup.TryCreate(method, url, "AI Processing", 2000);
			if (p != null)
			{
				Task.Run(async delegate
				{
					await Task.Delay(1500);
					p.ReportResult(200, isSuccess: true, 1500L);
					await p.WaitForCompletionAsync(2000);
					p.Dispose();
				});
			}
		};
		ParamsPanel.Children.Add(button4);
		int count7 = ParamsPanel.Children.Count;
		AddSectionHeader("\ud83c\udf10  Request");
		BuildField(node, "url", "URL  (supports {{variables}})");
		BuildCombo(node, "method", "HTTP Method", new string[5] { "GET", "POST", "PUT", "PATCH", "DELETE" });
		BuildSep();
		AddSectionHeader("\ud83d\udd11  Authentication");
		BuildCombo(node, "authType", "Authentication type", new string[4] { "None", "BearerToken", "ApiKey", "BasicAuth" });
		BuildField(node, "authHeader", "Header name  (only used with ApiKey, default: X-API-Key)");
		BuildSep();
		AddSectionHeader("\ud83d\udce6  Body & Headers");
		BuildCombo(node, "contentType", "Content-Type", new string[4] { "application/json", "application/x-www-form-urlencoded", "text/plain", "text/xml" });
		BuildField(node, "body", "Request Body  (JSON / form data — supports {{variables}})", multiline: true);
		BuildField(node, "headers", "Extra Headers  (JSON): {\"X-Version\":\"2\", \"Accept-Language\":\"vi\"}");
		BuildSep();
		AddSectionHeader("\ud83d\udce4  Output");
		BuildField(node, "outputBody", "Save response body to variable");
		BuildField(node, "outputStatus", "Save HTTP status code to variable");
		BuildField(node, "timeoutMs", "Timeout (s hoặc ms) — vd: 60s, 60000ms, 100");
		StackPanel stackPanel4 = new StackPanel();
		while (ParamsPanel.Children.Count > count7)
		{
			UIElement element = ParamsPanel.Children[count7];
			ParamsPanel.Children.RemoveAt(count7);
			stackPanel4.Children.Add(element);
		}
		ParamsPanel.Children.Add(new Expander
		{
			Header = "Advanced settings",
			IsExpanded = false,
			Content = stackPanel4,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Foreground = Brush("#90A4AE")
		});
		if (string.IsNullOrWhiteSpace(text2))
		{
			parseStatus.Text = "Paste CURL to auto-fill URL, method, headers and body.";
			return;
		}
		parseStatus.Text = $"CURL parsed: {node.Parameters["method"]}, valid URL.";
		static System.Windows.Controls.Button CreateTemplateBtn(string label, string tooltip, Action onClick)
		{
			System.Windows.Controls.Button button5 = new System.Windows.Controls.Button();
			button5.Content = label;
			button5.Height = 22.0;
			button5.Padding = new Thickness(8.0, 0.0, 8.0, 0.0);
			button5.FontSize = 10.0;
			button5.FontWeight = FontWeights.SemiBold;
			button5.Background = Brush("#1E293B");
			button5.Foreground = Brush("#90CAF9");
			button5.BorderBrush = Brush("#334155");
			button5.BorderThickness = new Thickness(1.0);
			button5.Cursor = System.Windows.Input.Cursors.Hand;
			button5.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
			button5.ToolTip = tooltip;
			button5.Click += delegate
			{
				onClick();
			};
			return button5;
		}
		static string EscapeJsonVal(string raw)
		{
			if (string.IsNullOrEmpty(raw))
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder();
			foreach (char c in raw)
			{
				switch (c)
				{
				case '\\':
					stringBuilder.Append("\\\\");
					break;
				case '"':
					stringBuilder.Append("\\\"");
					break;
				case '\n':
					stringBuilder.Append("\\n");
					break;
				case '\t':
					stringBuilder.Append("\\t");
					break;
				default:
					stringBuilder.Append(c);
					break;
				case '\r':
					break;
				}
			}
			return stringBuilder.ToString();
		}
		void SyncInputValueToCurl(string val)
		{
			if (isSyncing)
			{
				return;
			}
			isSyncing = true;
			try
			{
				node.Parameters["input_value"] = val;
				string text9 = curlBox.Text.Trim();
				string escapedVal = EscapeJsonVal(val);
				string text10 = keyBox?.Password ?? "";
				string text11 = ((!string.IsNullOrWhiteSpace(text10)) ? text10 : "<your api key>");
				if (string.IsNullOrWhiteSpace(text9))
				{
					string text12 = "curl --request POST \\\n  --url \u0027https://api.example.com/v1/chat\u0027 \\\n  --header \u0027Content-Type: application/json\u0027 \\\n  --header \"x-api-key: " + text11 + "\" \\\n  --data \u0027{\n    \"input_type\": \"chat\",\n    \"output_type\": \"chat\",\n    \"input_value\": \"" + escapedVal + "\"\n  }\u0027";
					curlBox.Text = text12;
				}
				else
				{
					Regex regex = new Regex("\"input_value\"\\s*:\\s*\"(?:\\\\.|[^\"\\\\])*\"", RegexOptions.Singleline);
					if (regex.IsMatch(text9))
					{
						curlBox.Text = regex.Replace(text9, "\"input_value\": \"" + escapedVal + "\"", 1);
					}
					else
					{
						Regex regex2 = new Regex("--data\\s+['\"]\\{([^}]+)\\}['\"]", RegexOptions.Singleline);
						if (regex2.IsMatch(text9))
						{
							curlBox.Text = regex2.Replace(text9, delegate(Match m)
							{
								string value4 = m.Groups[1].Value.TrimEnd();
								return $"--data '{{\n{value4},\n    \"input_value\": \"{escapedVal}\"\n  }}'";
							});
						}
					}
				}
			}
			finally
			{
				isSyncing = false;
			}
		}
		void UpdateParseModePanels()
		{
			string text9 = parseModeCombo.SelectedItem?.ToString();
			jsonPathPanel.Visibility = ((!(text9 == "JsonPaths")) ? Visibility.Collapsed : Visibility.Visible);
			fieldNamePanel.Visibility = ((!(text9 == "FieldNames")) ? Visibility.Collapsed : Visibility.Visible);
			regexPanel.Visibility = ((!(text9 == "Regex")) ? Visibility.Collapsed : Visibility.Visible);
			pythonPanel.Visibility = ((!(text9 == "Python")) ? Visibility.Collapsed : Visibility.Visible);
		}
		void UpdateSseVisibility()
		{
			bool flag = node.Parameters.GetValueOrDefault("enableStreaming")?.ToString() == "true";
			ssePanel.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		}
		void UpdateTargetVisibility()
		{
			string text9 = node.Parameters.GetValueOrDefault("streamMode")?.ToString() ?? "PasteRichFormat";
			bool flag = ((text9 == "PasteRichFormat" || text9 == "TypeText") ? true : false);
			bool flag2 = flag;
			targetPanel.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private static void ApplyQuickApiKey(StepNodeViewModel node, string key)
	{
		node.Parameters["authValue"] = key;
		if (!string.IsNullOrWhiteSpace(key) && node.Parameters["authType"]?.ToString() == "None")
		{
			node.Parameters["authType"] = "BearerToken";
		}
	}

	private static void ResetCurlParameters(StepNodeViewModel node, string key)
	{
		node.Parameters["url"] = "";
		node.Parameters["method"] = "GET";
		node.Parameters["body"] = "";
		node.Parameters["headers"] = "";
		node.Parameters["contentType"] = "application/json";
		node.Parameters["authType"] = (string.IsNullOrWhiteSpace(key) ? "None" : "BearerToken");
		node.Parameters["authHeader"] = "X-API-Key";
		node.Parameters["authValue"] = key;
	}

	private void AddSectionHeader(string text)
	{
		ParamsPanel.Children.Add(new TextBlock
		{
			Text = text,
			Foreground = Brush("#00E5FF"),
			FontSize = 12.0,
			FontWeight = FontWeights.Bold,
			Margin = new Thickness(0.0, 12.0, 0.0, 6.0)
		});
	}

	private static void ApplyCurlToNode(string curlText, StepNodeViewModel node)
	{
		List<string> list = TokenizeCurl(curlText.Replace("\\\r\n", " ").Replace("\\\n", " ").Replace("^\r\n", " ")
			.Replace("^\n", " "));
		if (list.Count == 0)
		{
			return;
		}
		int i = 0;
		if (list[0].Equals("curl", StringComparison.OrdinalIgnoreCase) || list[0].Equals("curl.exe", StringComparison.OrdinalIgnoreCase))
		{
			i = 1;
		}
		string text = null;
		string text2 = "";
		string value = "";
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		for (; i < list.Count; i++)
		{
			string text3 = list[i];
			if ((text3 == "-X" || text3 == "--request") ? true : false)
			{
				if (++i < list.Count)
				{
					text2 = list[i].ToUpperInvariant();
				}
				continue;
			}
			if ((text3 == "-H" || text3 == "--header") ? true : false)
			{
				if (++i < list.Count)
				{
					string text4 = list[i];
					int num = text4.IndexOf(':');
					if (num > 0)
					{
						dictionary[text4.Substring(0, num).Trim()] = text4.Substring(num + 1).Trim();
					}
				}
				continue;
			}
			bool flag;
			switch (text3)
			{
			case "-d":
			case "--data":
			case "--data-raw":
			case "--data-binary":
			case "--data-urlencode":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				if (++i < list.Count)
				{
					value = list[i];
				}
				if (string.IsNullOrEmpty(text2))
				{
					text2 = "POST";
				}
			}
			else if ((text3 == "-u" || text3 == "--user") ? true : false)
			{
				if (++i < list.Count)
				{
					node.Parameters["authType"] = "BasicAuth";
					node.Parameters["authValue"] = list[i];
				}
			}
			else if (text3 == "--url")
			{
				if (++i < list.Count)
				{
					text = list[i];
				}
			}
			else if (!text3.StartsWith('-') && text == null)
			{
				text = text3;
			}
		}
		if (text != null)
		{
			node.Parameters["url"] = text;
		}
		node.Parameters["method"] = (string.IsNullOrEmpty(text2) ? "GET" : text2);
		node.Parameters["body"] = value;
		if (dictionary.TryGetValue("Authorization", out var value2))
		{
			dictionary.Remove("Authorization");
			if (value2.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
			{
				node.Parameters["authType"] = "BearerToken";
				node.Parameters["authValue"] = value2.Substring(7).Trim();
			}
			else if (value2.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					node.Parameters["authType"] = "BasicAuth";
					node.Parameters["authValue"] = Encoding.UTF8.GetString(Convert.FromBase64String(value2.Substring(6).Trim()));
				}
				catch
				{
					node.Parameters["authType"] = "ApiKey";
					node.Parameters["authValue"] = value2;
				}
			}
			else
			{
				node.Parameters["authType"] = "ApiKey";
				node.Parameters["authHeader"] = "Authorization";
				node.Parameters["authValue"] = value2;
			}
		}
		else
		{
			string[] array = new string[6] { "X-API-Key", "X-API-KEY", "api-key", "apikey", "x-auth-token", "X-Auth-Token" };
			foreach (string text5 in array)
			{
				if (dictionary.TryGetValue(text5, out var value3))
				{
					dictionary.Remove(text5);
					node.Parameters["authType"] = "ApiKey";
					node.Parameters["authHeader"] = text5;
					node.Parameters["authValue"] = value3;
					break;
				}
			}
		}
		if (dictionary.TryGetValue("Content-Type", out var value4))
		{
			dictionary.Remove("Content-Type");
			node.Parameters["contentType"] = value4.Split(';')[0].Trim();
		}
		if (dictionary.Count > 0)
		{
			node.Parameters["headers"] = JsonSerializer.Serialize(dictionary, new JsonSerializerOptions
			{
				WriteIndented = false
			});
		}
	}

	private static List<string> TokenizeCurl(string text)
	{
		List<string> list = new List<string>();
		int i = 0;
		StringBuilder stringBuilder = new StringBuilder();
		while (i < text.Length)
		{
			for (; i < text.Length && char.IsWhiteSpace(text[i]); i++)
			{
			}
			if (i >= text.Length)
			{
				break;
			}
			stringBuilder.Clear();
			char c = text[i];
			if (c == '\'')
			{
				i++;
				while (i < text.Length && text[i] != '\'')
				{
					stringBuilder.Append(text[i++]);
				}
				if (i < text.Length)
				{
					i++;
				}
			}
			else if (c == '"')
			{
				i++;
				while (i < text.Length && text[i] != '"')
				{
					if (text[i] == '\\' && i + 1 < text.Length && text[i + 1] == '"')
					{
						i++;
						stringBuilder.Append(text[i++]);
					}
					else
					{
						stringBuilder.Append(text[i++]);
					}
				}
				if (i < text.Length)
				{
					i++;
				}
			}
			else
			{
				while (i < text.Length && !char.IsWhiteSpace(text[i]))
				{
					stringBuilder.Append(text[i++]);
				}
			}
			if (stringBuilder.Length > 0)
			{
				list.Add(stringBuilder.ToString());
			}
		}
		return list;
	}

	private void FlowSearchBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			SelectNextFlowSearchMatch();
			e.Handled = true;
		}
	}

	private void FlowSearchNext_Click(object sender, RoutedEventArgs e)
	{
		SelectNextFlowSearchMatch();
	}

	private void SelectNextFlowSearchMatch()
	{
		if (!(base.DataContext is WorkflowEditorViewModel workflowEditorViewModel))
		{
			return;
		}
		string text = FlowSearchBox.Text?.Trim();
		if (string.IsNullOrWhiteSpace(text) || workflowEditorViewModel.Nodes.Count == 0)
		{
			return;
		}
		int num = ((workflowEditorViewModel.SelectedNode == null) ? (-1) : workflowEditorViewModel.Nodes.IndexOf(workflowEditorViewModel.SelectedNode));
		for (int i = 1; i <= workflowEditorViewModel.Nodes.Count; i++)
		{
			int index = (num + i + workflowEditorViewModel.Nodes.Count) % workflowEditorViewModel.Nodes.Count;
			StepNodeViewModel node = workflowEditorViewModel.Nodes[index];
			if (!MatchesFlowSearch(node, text))
			{
				continue;
			}
			foreach (StepNodeViewModel node2 in workflowEditorViewModel.Nodes)
			{
				node2.IsSelected = false;
			}
			node.IsSelected = true;
			workflowEditorViewModel.SelectedNode = node;
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				StepList.UpdateLayout();
				if (StepList.ItemContainerGenerator.ContainerFromItem(node) is FrameworkElement frameworkElement)
				{
					frameworkElement.BringIntoView();
				}
			});
			break;
		}
	}

	private static bool MatchesFlowSearch(StepNodeViewModel node, string query)
	{
		if (!contains(node.Name, query) && !contains(node.StepType.ToString(), query))
		{
			return contains(node.Summary, query);
		}
		return true;
		static bool contains(string? text, string value)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text.Contains(value, StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}
	}

	static WorkflowEditorView()
	{
		Dictionary<string, (string, string)> dictionary = new Dictionary<string, (string, string)>();
		dictionary["_timeout"] = ("Thời gian tối đa (ms) để step hoàn thành.\nVới action click theo phần tử (UIAutomation): cũng là thời gian tối đa để TÌM phần tử — để trống dùng mặc định 5000ms. Đặt nhỏ (vd 1500) để step chắc sẽ fail không phải chờ lâu.", "1500  →  tìm tối đa 1.5 giây rồi báo lỗi ngay");
		dictionary["_retryCount"] = ("Số lần tự động thử lại nếu step thất bại.\nMỗi lần thử cách nhau ~500ms.", "3");
		dictionary["_delayAfterMs"] = ("Dừng N ms sau khi step chạy xong, trước khi sang bước tiếp theo.\nDùng để chờ UI cập nhật hoặc animation kết thúc.", "500  →  nghỉ nửa giây");
		dictionary["_continueOnError"] = ("Bật để workflow tiếp tục bước tiếp theo dù step này thất bại.\nThường kết hợp với biến kết quả (imageFound, v.v.) và IF.", "");
		dictionary["x"] = ("Tọa độ X (pixel tính từ cạnh trái màn hình).\nDùng {{biến}} nếu tọa độ được lấy từ bước trước (WaitForImage, Find Element).", "640\n{{foundX}}  ←  từ WaitForImage");
		dictionary["y"] = ("Tọa độ Y (pixel tính từ cạnh trên màn hình).\nDùng {{biến}} nếu tọa độ được lấy từ bước trước.", "400\n{{foundY}}  ←  từ WaitForImage");
		dictionary["clickType"] = ("Kiểu click:\n• Left  — click chuột trái thông thường\n• Right — click chuột phải (mở context menu)\n• Double — double click", "Left");
		dictionary["waitBeforeMs"] = ("Dừng N ms trước khi thực hiện click.\nDùng khi cần chờ animation / hover effect trước khi click.", "200");
		dictionary["delta"] = ("Số bước cuộn chuột.\nDương (+) = cuộn lên, âm (-) = cuộn xuống.", "3  →  cuộn lên 3 bước\n-5  →  cuộn xuống 5 bước");
		dictionary["direction"] = ("Hướng cuộn: Vertical (trên/dưới) hoặc Horizontal (trái/phải).", "Vertical");
		dictionary["text"] = ("Văn bản cần gõ. Hỗ trợ:\n• Biến: {{username}}\n• Phím đặc biệt: {ENTER} {TAB} {BACKSPACE} {DELETE}\n• Ký tự Unicode bình thường", "Xin chào {{fullName}}\n{{email}}{TAB}{{password}}{ENTER}");
		dictionary["clearFirst"] = ("Bật để xóa toàn bộ nội dung field trước khi gõ.\nDùng khi field đã có dữ liệu từ trước.", "true");
		dictionary["pressEnter"] = ("Bật để tự động nhấn phím Enter (Return) sau khi nhập xong văn bản.", "false");
		dictionary["typingDelayMs"] = ("Độ trễ (ms) giữa mỗi ký tự khi gõ.\n0 = gõ tức thì (nhanh nhưng có thể mất ký tự với app chậm).\n30–50 = an toàn cho hầu hết app.", "30");
		dictionary["key"] = ("Tên phím cần nhấn.\nDùng tên chuẩn Windows: Enter, Tab, Escape, Delete, BackSpace,\nF1–F12, Home, End, PageUp, PageDown, Space, Insert.", "Enter\nTab\nF5");
		dictionary["modifiers"] = ("Phím bổ trợ kết hợp cùng key.\nHỗ trợ: Ctrl, Alt, Shift (kết hợp bằng +).", "Ctrl\nAlt+Shift\nCtrl+Alt");
		dictionary["path"] = ("Đường dẫn đầy đủ đến file .exe hoặc tên lệnh.\nHỗ trợ biến môi trường: %USERPROFILE%, %APPDATA%, v.v.", "C:\\Program Files\\Zalo\\Zalo.exe\nnotepad.exe");
		dictionary["arguments"] = ("Tham số truyền vào khi chạy Macro hoặc khởi động ứng dụng.\n• Với Macro: Phân tách bằng dấu phẩy nếu hàm VBA có tham số; nếu là Sub bình thường (Sub TenMacro()) thì ĐỂ TRỐNG HOÀN TOÀN.\n• Với OpenApp: Tham số dòng lệnh khi mở app.", "Để trống (với Sub rỗng)\n10, \"Report\"\n--minimized");
		dictionary["macroName"] = ("Tên Macro (Sub hoặc Function) trong file Excel cần chạy.\nLấy đúng tên sau từ khóa Sub hoặc Function trong mã VBA (ví dụ: RP_ROOM_SEV hoặc Module1.RP_ROOM_SEV).", "RP_ROOM_SEV\nModule1.ExportData");
		dictionary["outputPidVariable"] = ("Tên biến lưu Process ID (PID) và ID định danh cửa sổ sau khi mở ứng dụng (mặc định appPid).\nBiến này có thể dùng lại trong Close App (điền {{appPid}} hoặc appPid) để đóng đúng ứng dụng này.", "appPid\nppt1\nexcelPid");
		dictionary["ProcessName"] = ("Tên tiến trình ứng dụng cần đóng (không cần đuôi .exe).\nVí dụ: chrome, excel, notepad, POWERPNT.", "notepad\nchrome\nPOWERPNT");
		dictionary["ProcessId"] = ("Mã tiến trình (PID) hoặc biến PID (như {{appPid}}, {{ppt1}} hoặc gõ thẳng ppt1).\nHệ thống sẽ tự động tìm đúng cửa sổ của tiến trình này để đóng êm (WM_CLOSE) mà không ảnh hưởng đến các file khác.", "{{appPid}}\nppt1\n12345");
		dictionary["WindowTitle"] = ("Tiêu đề cửa sổ hoặc tên file cần đóng (tùy chọn).\nDùng khi mở nhiều file cùng chung tiến trình (như 2 file PPT) và muốn chỉ đóng đúng file này.", "BaoCao.pptx\nLayout\n{{fileName}}");
		dictionary["ForceKill"] = ("Bật để cưỡng chế tắt ngay toàn bộ tiến trình khỏi hệ thống (Kill cứng).\nMặc định tắt (false) để đóng êm giống nút X, tránh mất dữ liệu hoặc đóng nhầm các file khác.", "false  →  đóng êm\ntrue  →  diệt tiến trình");
		dictionary["KillProcessTree"] = ("Bật để diệt cả các tiến trình con phụ thuộc bên dưới.", "false");
		dictionary["Timeout"] = ("Thời gian chờ tối đa (ms) để tiến trình thoát.", "5000");
		dictionary["windowTitle"] = ("Tiêu đề cửa sổ cần tìm.\nKhớp một phần (không cần khớp toàn bộ).\nHỗ trợ biến {{tên}}.", "Zalo\nMicrosoft Edge\n{{appTitle}}");
		dictionary["waitAfterMs"] = ("Chờ thêm N ms sau khi cửa sổ xuất hiện.\nĐảm bảo UI đã load xong trước khi thao tác tiếp.", "2000");
		dictionary["provider"] = ("Database provider used by this action.", "SQL Server\nOracle\nMySQL\nPostgreSQL\nMongoDB");
		dictionary["connectionString"] = ("Server and connection options. Do not include User or Password here.", "Server=localhost;TrustServerCertificate=True\nData Source=localhost:1521/ORCL\nlocalhost (MySQL)\nHost=localhost;Port=5432 (PostgreSQL)\nmongodb://localhost:27017");
		dictionary["userName"] = ("Database login user.", "sa\nSYSTEM\nroot");
		dictionary["password"] = ("Stored in Windows Credential Manager instead of the Job file.", "Enter the password, then leave the field to save");
		dictionary["databaseName"] = ("SQL Server/MySQL/PostgreSQL/MongoDB database name, or Oracle Data Source/service.", "MyDatabase\nlocalhost:1521/ORCL");
		dictionary["tableName"] = ("Table or schema.table used by the {{table}} token in SQL Command. MongoDB: collection name.", "Users\ndbo.Users\nHR.EMPLOYEES\norders (MongoDB collection)");
		dictionary["sqlCommand"] = ("SQL command to execute. MongoDB: filter JSON (empty = all documents). Use Expand to edit in a larger window.", "SELECT Id, Name FROM Users\n{ \"status\": \"active\" }  (MongoDB)");
		dictionary["resultMode"] = ("Table stores the current in-memory table. Column extracts one selected column.", "Table\nColumn");
		dictionary["selectedColumns"] = ("Comma-separated columns to keep. Leave empty to keep all returned columns.", "Id, Name, Status");
		dictionary["columnName"] = ("Column to extract in Column mode.", "Email");
		dictionary["columnValueMode"] = ("FirstValue returns the first row. AllValues returns a JSON array.", "FirstValue\nAllValues");
		dictionary["tableTitle"] = ("In-memory table title used by later table actions.", "Customer List");
		dictionary["outputMode"] = ("Phương thức xuất dữ liệu:\n• Paste: Dán trực tiếp (Ctrl+V) vào con trỏ/cửa sổ đang mở (chuẩn từng ô Excel, ảnh Teams/Word).\n• Type: Mô phỏng gõ phím từng ký tự.\n• CopyToClipboard: Chỉ copy dữ liệu vào Clipboard.\n• ShowPopup: Mở cửa sổ popup hiển thị nội dung.", "Paste\nType\nCopyToClipboard\nShowPopup");
		dictionary["setDataItems"] = ("Danh sách các biến cần dán/xuất dữ liệu. Bấm '+ Add Variable' để thêm nhiều biến dán tuần tự.\nMỗi biến có thể cấu hình riêng loại dữ liệu (Auto/Table/Image/Text), phím kết thúc (Enter/Tab), và chỉnh kích thước ảnh.", "{{GetData_Table1}}\n{{GetData_Data1}}\n{{GetData_Image1}}");
		dictionary["actionAfter"] = ("Phím tự động bấm sau khi dán biến:\n• None: Không bấm phím gì.\n• Enter: Tự động xuống dòng.\n• Tab: Chuyển sang ô Excel hoặc trường form tiếp theo.\n• Space: Thêm dấu cách.", "None\nEnter\nTab\nSpace");
		dictionary["imageResizeMode"] = ("Chế độ chỉnh kích thước ảnh:\n• Original: Giữ nguyên kích thước gốc.\n• ScalePercent: Thu phóng theo tỷ lệ % (vd: 50, 75, 150).\n• CustomPixels: Kích thước Width x Height cố định.", "Original\nScalePercent\nCustomPixels");
		dictionary["_curlImport"] = ("Lệnh CURL chứa đầy đủ URL, method, headers và body. Dán vào đây để app tự động điền cấu hình.\nCó sẵn template: '⚡ Chat Cơ bản' và '\ud83e\udde0 Chat mở rộng'.", "curl --request POST 'https://...'");
		dictionary["authValue"] = ("Khóa API Key, Bearer Token hoặc token xác thực gửi kèm request. Tự động nhận diện từ lệnh CURL. Có thể dùng biến {{apiKey}}.", "your-api-key\n{{apiKey}}");
		dictionary["input_value"] = ("Nội dung đầu vào, câu lệnh prompt hoặc câu hỏi gửi lên AI. Hỗ trợ biến như {{GetData1_Data1}} hoặc {{GetData1_Table1}}.\nTự động đồng bộ 2 chiều vào CURL và Request Body.", "Phân tích dữ liệu công đoạn PAOI cho tôi dựa trên data: {{GetData1_Text1}}");
		dictionary["parseMode"] = ("Chế độ bóc tách phản hồi API:\n• AutoExtract: Tự động trích xuất nội dung trả lời (OpenAI, Claude, Ollama, generic results.message.text).\n• JsonPaths: Thử lần lượt các JSON path dự phòng từ trên xuống dưới.\n• FieldNames: Tìm theo tên trường ưu tiên (text, answer, content, result...).\n• Regex: Lấy theo biểu thức chính quy Regex.\n• Python: Chạy script Python tùy biến.\n• RawResponse: Giữ nguyên toàn bộ phản hồi thô.", "AutoExtract\nJsonPaths\nPython");
		dictionary["outputVariable"] = ("Tên biến lưu kết quả nội dung đã bóc tách (mặc định: apiResult).\nDùng {{apiResult}} ở các bước sau để dán vào email/văn bản, ghi file, hoặc so sánh điều kiện IF.", "apiResult\n→ {{apiResult}}");
		dictionary["jsonPaths"] = ("Danh sách JSON path dự phòng (mỗi dòng một path), thử lần lượt từ trên xuống dưới cho đến khi tìm thấy.", "outputs[0].outputs[0].results.message.text\nchoices[0].message.content");
		dictionary["fieldNames"] = ("Các tên trường dữ liệu ưu tiên để bóc tách nội dung, phân cách bằng dấu phẩy.", "text, answer, message, content, result");
		dictionary["regexPattern"] = ("Mẫu biểu thức chính quy (Regex) dùng để trích xuất nội dung từ phản hồi của API.", "Final Answer:\\s*(.+)\n\"content\":\"([^\"]+)\"");
		dictionary["regexGroup"] = ("Số thứ tự nhóm (capturing group) trong regex cần lấy kết quả (0 = toàn bộ chuỗi khớp, 1 = nhóm đầu tiên trong ngoặc đơn).", "1\n0");
		dictionary["pythonCode"] = ("Mã Python tùy biến để lọc và xử lý JSON phản hồi. Dữ liệu thô ở biến input_text và dạng dict/list ở biến data. Gán kết quả cuối cùng vào biến 'result'.", "result = data[\"outputs\"][0][\"outputs\"][0][\"results\"][\"message\"][\"text\"]");
		dictionary["pythonExecutable"] = ("Lệnh hoặc đường dẫn đến trình thông dịch Python trên máy tính (mặc định: python).", "python\nC:\\Python311\\python.exe");
		dictionary["pythonTimeoutSeconds"] = ("Thời gian tối đa (giây) cho phép script Python thực thi trước khi ngắt (mặc định: 30s).", "30\n60");
		dictionary["streamMode"] = ("Hành động nhả dữ liệu kết quả từ AI:\n• PasteRichFormat (Khuyên dùng): Tự động chuyển Markdown thành Bảng kẻ ô chuẩn Word/Excel, gạch đầu dòng, in đậm và xuống dòng khi dán vào Word, Teams, Excel, Web!\n• TypeText: Gõ từng phím vào ứng dụng đích theo thời gian thực.\n• LivePopup: Xem trên cửa sổ nổi Dark-theme.\n• None: Chỉ lưu vào biến kết quả mà không dán/gõ ra ngoài.", "PasteRichFormat\nTypeText\nLivePopup\nNone");
		dictionary["streamTargetPositionMode"] = ("Vị trí nhả dữ liệu trong ứng dụng đích:\n• Caret (Khuyên dùng): Tiếp tục dán/gõ ngay tại con trỏ văn bản đang nhấp nháy trong cửa sổ đích, KHÔNG click tọa độ để tránh làm lệch vị trí con trỏ.\n• Coordinate: Click chuột vào tọa độ X, Y cụ thể đã dạy trước khi dán/gõ.", "Caret\nCoordinate");
		dictionary["streamTargetWindow"] = ("Tiêu đề cửa sổ cần nhả dữ liệu (Zalo, Word, Teams, Notepad...). Để trống = dán vào cửa sổ đang active. Bấm nút '\ud83c\udfaf Soi Cửa sổ' để tự động nhận diện.", "Zalo\nDocument1 - Word");
		dictionary["enableStreaming"] = ("Bật chế độ nhận luồng dữ liệu thời gian thực (Server-Sent Events - SSE).\nLưu ý: Với 'PasteRichFormat', nên TẮT để server AI phản hồi nhanh nhất (10s thay vì 60s) và không bao giờ bị timeout. Chỉ bật khi dùng 'TypeText' muốn nhìn chữ chạy từng token.", "true / false");
		dictionary["streamTokenJsonPath"] = ("JSON Path dùng để trích xuất token từ từng gói SSE streaming. Để trống để hệ thống tự động nhận diện (hỗ trợ OpenAI delta.content, Langflow add_message text...).", "choices[0].delta.content\ndata.text");
		dictionary["streamDelayMs"] = ("Độ trễ gõ phím giữa các ký tự (ms) khi dùng TypeText. Đặt 0 để gõ với tốc độ bình thường (không bị giật lag).", "0  →  bình thường\n15  →  15ms/ký tự");
		dictionary["showProcessingPopup"] = ("Hiển thị popup quả cầu AI Processing 3D phát sáng trong lúc chờ phản hồi từ server, tự động đóng khi hoàn thành.", "true / false");
		dictionary["outputBody"] = ("Tên biến lưu toàn bộ nội dung phản hồi thô (raw response) từ API.\nVí dụ: {\"id\":123,\"name\":\"Hieu\"}.\nNếu là JSON, có thể truy xuất từng trường: {{responseBody.id}}, {{responseBody.name}}.", "responseBody\n→ {{responseBody}}");
		dictionary["outputStatus"] = ("Tên biến lưu mã trạng thái HTTP (200, 400, 401, 404, 500...).\nDùng với bước IF để kiểm tra thành công: {{responseStatus}} == '200'.", "responseStatus\n→ IF: {{responseStatus}} == '200'");
		dictionary["outputPath"] = ("Đường dẫn lưu file ảnh (.png).\nĐể trống → tự động lưu vào thư mục output/ với tên theo thời gian.", "C:\\screenshots\\step_{{stepIndex}}.png");
		dictionary["outputVariable"] = ("Tên biến lưu giá trị kết quả.\nDùng {{tên_biến}} ở bước sau để đọc lại.", "screenshotPath\nocrText\nfileContent");
		dictionary["exportToFile"] = ("Bật để ghi trực tiếp kết quả nhận dạng ra file Excel hoặc TXT.", "true / false");
		dictionary["fileFormat"] = ("Định dạng file xuất kết quả nhận dạng.", "xlsx\ntxt");
		dictionary["fileVariable"] = ("Tên biến lưu đường dẫn đầy đủ của file đã tạo.", "ocrFile\nbarcodeFile");
		dictionary["imageData"] = ("Ảnh mẫu đã được dạy (lưu dạng base64).\nBấm nút 'Teach Image' để chụp vùng ảnh từ màn hình.", "(bấm Teach Image để chụp)");
		dictionary["threshold"] = ("Ngưỡng độ tương đồng (0.0 – 1.0).\n• 0.95+ : rất chính xác, dễ miss nếu ảnh thay đổi nhỏ\n• 0.85  : cân bằng, khuyến nghị mặc định\n• 0.70- : dễ false positive", "0.85  →  khuyến nghị\n0.92  →  khi cần chính xác cao");
		dictionary["pollingMs"] = ("Tần suất kiểm tra (ms) trong vòng lặp chờ.\nNhỏ hơn = phát hiện nhanh hơn nhưng tốn CPU hơn.", "500  →  kiểm tra mỗi 0.5 giây\n200  →  kiểm tra nhanh hơn");
		dictionary["foundVariable"] = ("Tên biến lưu kết quả tìm kiếm.\n'true' = tìm thấy, 'false' = timeout hết mà không tìm thấy.\nDùng với IF để phân nhánh.", "imageFound\nbtnVisible\nloadingDone");
		dictionary["outputVarX"] = ("Biến lưu tọa độ X tâm của ảnh tìm được.\nDùng ở bước Click sau để click đúng vị trí.", "foundX  →  rồi dùng {{foundX}} ở Click");
		dictionary["outputVarY"] = ("Biến lưu tọa độ Y tâm của ảnh tìm được.", "foundY  →  rồi dùng {{foundY}} ở Click");
		dictionary["offsetX"] = ("Dịch chuyển click X px từ tâm ảnh tìm được.\nDương = phải, âm = trái.\nDùng khi cần click lệch khỏi tâm ảnh.", "10  →  click lệch phải 10px");
		dictionary["offsetY"] = ("Dịch chuyển click Y px từ tâm ảnh tìm được.\nDương = xuống, âm = lên.", "-5  →  click lệch lên 5px");
		dictionary["condition"] = ("Biểu thức trả về true/false (hỗ trợ ==, !=, >, <, >=, <=, &&, ||).\nVí dụ so sánh thông dụng:\n  • Kiểm tra ảnh:  {{imageFound}} == 'true'\n  • Theo số giờ:   {{dtHour}} >= 8 && {{dtHour}} < 17\n  • Chuỗi giờ:     {{dtTime}} >= '08:00:00'\n  • Ngày cuối tuần:{{dtIsWeekend}} == 'true'\n  • Biến số học:   {{count}} > 0\n  • Trạng thái:    {{status}} == 'active'", "{{imageFound}} == 'true'\n{{dtHour}} >= 8 && {{dtHour}} < 17\n{{dtTime}} >= '08:00:00'\n{{status}} == 'active'");
		dictionary["expression"] = ("Biểu thức hoặc tên biến đánh giá trong Switch hoặc Math.\nTrong Switch:\n  • {{imageFound}}    → Nhánh Case true / false (từ WaitImage/WaitUntil)\n  • {{dtHour}}        → Nhánh Case 8, 12, 17 (theo ca làm việc)\n  • {{dtDayOfWeek}}   → Nhánh Case 'Thứ Hai', 'Thứ Sáu'\n  • {{dtIsWeekend}}   → Nhánh Case true (cuối tuần) hoặc false\n  • {{screenState}}   → Nhánh Case 'LOGIN', 'DASHBOARD'\nTrong Math: {{price}} * {{quantity}}", "{{imageFound}}\n{{dtHour}}\n{{dtDayOfWeek}}");
		dictionary["caseValue"] = ("Giá trị để nhánh Case so khớp với Switch (không phân biệt hoa/thường).\nVí dụ:\n  • true / false     (kết quả WaitImage, WaitUntil, cuối tuần)\n  • 8, 12, 17        (theo số giờ dtHour)\n  • Thứ Hai, Thứ Sáu (theo ngày trong tuần)\n  • OK, ERROR, LOGIN (theo trạng thái màn hình)", "true\nfalse\n8\nThứ Hai");
		dictionary["variableName"] = ("Tên biến cần tạo hoặc đọc.\nDùng {{tên_biến}} ở bước sau để lấy giá trị.\nTên biến không dùng dấu cách.", "currentRow\nuserName\ntotalCount");
		dictionary["value"] = ("Giá trị gán vào biến.\nHỗ trợ: biến khác {{x}}, chuỗi nối, số học cơ bản.", "{{firstName}} {{lastName}}\n{{count}} + 1\nhttps://example.com");
		dictionary["iterationVariable"] = ("Tên biến đếm vòng lặp (bắt đầu từ 1).\nDùng {{tên}} trong các bước con để biết đang ở vòng nào.", "i\nrowIndex\nloopCount");
		dictionary["count"] = ("Số lần lặp (chỉ dùng với loopType = Count).\nHỗ trợ biến {{tên}}.", "10\n{{rowCount}}");
		dictionary["loopType"] = ("Kiểu vòng lặp:\n• Count — lặp đúng N lần\n• WhileCondition — lặp đến khi điều kiện sai", "Count");
		dictionary["message"] = ("Nội dung ghi log. Hỗ trợ biến {{tên}}.\nHiện trong panel Log khi chạy job và ghi vào file log.", "Xử lý hàng {{rowIndex}} / {{total}}\nKết quả: {{result}}");
		dictionary["level"] = ("Mức độ log:\n• Info — thông tin bình thường (xanh)\n• Warning — cảnh báo (vàng)\n• Error — lỗi (đỏ)", "Info");
		dictionary["filePath"] = ("Đường dẫn file. Hỗ trợ:\n• Đường dẫn tuyệt đối: C:\\data\\file.txt\n• Biến: {{inputFile}}\n• Tương đối từ thư mục job", "C:\\data\\input.txt\n{{jobFolder}}\\result.csv");
		dictionary["content"] = ("Nội dung cần ghi vào file. Hỗ trợ biến {{tên}} và ký tự xuống dòng \\n.", "Tên: {{name}}\nĐiểm: {{score}}");
		dictionary["encoding"] = ("Encoding của file.\n• utf-8 — Unicode chuẩn (khuyến nghị)\n• utf-8-bom — UTF-8 có BOM (Excel cần)\n• ansi — Windows-1252", "utf-8");
		dictionary["sheetName"] = ("Tên sheet trong file Excel.\nĐể trống = đọc sheet đầu tiên tự động.", "Sheet1\nData\n(trống = sheet đầu)");
		dictionary["hasHeader"] = ("Bật nếu hàng đầu tiên là tiêu đề cột.\nCột sẽ được đặt tên theo tiêu đề thay vì A, B, C...", "");
		dictionary["range"] = ("Vùng dữ liệu cần đọc (ký hiệu Excel).\nĐể trống = đọc toàn bộ sheet.", "A1:E20\nB2:D100\n(trống = toàn bộ)");
		dictionary["selector"] = ("Giá trị selector để tìm phần tử trên trang.\nPhải khớp với loại selector đã chọn ở ô trên.", "#login-btn  (CSS Id)\n.submit-form  (CSS Class)\n//button[@type='submit']  (XPath)");
		dictionary["selectorType"] = ("Cách xác định phần tử mục tiêu.\nVới thao tác chuột:\n• Coordinate — theo tọa độ X/Y màn hình\n• UIAutomation — theo thuộc tính control (AutomationId, Name...)\nVới web (Selenium):\n• CssSelector, XPath, Id, Name, LinkText, ClassName, TagName", "Coordinate  →  dùng X/Y\nUIAutomation  →  dùng AutomationId\nCssSelector  →  #username");
		dictionary["url"] = ("URL trang web cần mở/điều hướng, hoặc địa chỉ API endpoint (với HTTP Request).\nPhải có http:// hoặc https://. Hỗ trợ {{biến}}.", "https://example.com\nhttps://api.example.com/users/{{id}}");
		dictionary["method"] = ("HTTP method:\n• GET — lấy dữ liệu (không gửi body)\n• POST — gửi dữ liệu mới\n• PUT — cập nhật toàn bộ\n• PATCH — cập nhật một phần\n• DELETE — xóa", "GET\nPOST");
		dictionary["authType"] = ("Kiểu xác thực gửi kèm request:\n• None — không xác thực\n• BearerToken — thêm header Authorization: Bearer <token>\n• ApiKey — đặt key vào header có tên ở ô 'authHeader'\n• BasicAuth — nhập user:password, tự mã hóa Base64", "BearerToken\nApiKey\nBasicAuth");
		dictionary["authValue"] = ("Giá trị xác thực, tùy theo authType:\n• BearerToken → dán token\n• ApiKey → dán API key\n• BasicAuth → nhập dạng user:password\nHỗ trợ {{biến}}.", "{{token}}\nmy-api-key-123\nadmin:secret");
		dictionary["authHeader"] = ("Tên header chứa API key — CHỈ dùng khi authType = ApiKey.\nMặc định: X-API-Key.", "X-API-Key\nX-Auth-Token");
		dictionary["contentType"] = ("Kiểu nội dung của body (header Content-Type).\nĐặt khớp với định dạng body bạn gửi.", "application/json\napplication/x-www-form-urlencoded\ntext/plain");
		dictionary["headers"] = ("Header phụ dạng JSON object (ngoài phần xác thực ở trên).\nSai định dạng JSON sẽ làm step thất bại và báo lỗi rõ ràng.", "{\"Accept\": \"application/json\",\n \"X-Version\": \"2\"}");
		dictionary["body"] = ("Request body (cho POST/PUT/PATCH).\nDùng JSON, form data, hoặc text tùy API.\nBị bỏ qua nếu method là GET/HEAD.", "{\"name\": \"{{name}}\", \"email\": \"{{email}}\"}");
		dictionary["outputBody"] = ("Tên biến lưu toàn bộ nội dung phản hồi.\nNếu phản hồi là JSON object, mỗi key cấp 1 tự thành biến con {{tên.key}}.", "responseBody\n→ {{responseBody}}, {{responseBody.id}}, {{responseBody.token}}");
		dictionary["outputStatus"] = ("Tên biến lưu mã trạng thái HTTP (200, 404, 500...).\nDùng với IF để xử lý lỗi.", "responseStatus\n→ IF: {{responseStatus}} == '200'");
		dictionary["responseJsonPath"] = ("Đường dẫn lấy một giá trị trong response JSON. Hỗ trợ property và chỉ số mảng.", "$.outputs[0].outputs[0].results.message.text");
		dictionary["jsonPathOutput"] = ("Tên biến lưu giá trị đã lọc bởi Response JSON Path.", "apiResult\n→ {{apiResult}}");
		dictionary["timeoutMs"] = ("Thời gian chờ tối đa (ms) cho request, phải lớn hơn 0.\nHết giờ → step thất bại với lỗi timeout.", "30000  →  30 giây\n5000   →  5 giây");
		dictionary["command"] = ("Lệnh shell cần chạy. Chạy trong cmd.exe.\nDùng biến {{tên}} trong lệnh.", "ping google.com\npython script.py {{inputFile}}");
		dictionary["workingDirectory"] = ("Thư mục làm việc khi chạy lệnh.\nĐể trống = thư mục hiện tại của job.", "C:\\scripts");
		dictionary["waitForExit"] = ("Bật để chờ lệnh chạy xong mới sang bước tiếp.\nTắt để chạy nền (fire-and-forget).", "");
		dictionary["code"] = ("Code C# cần thực thi.\nCó thể dùng biến qua IVariableService injected.\nKết quả return sẽ lưu vào outputVariable.", "return DateTime.Now.ToString(\"yyyy-MM-dd\");");
		dictionary["milliseconds"] = ("Thời gian dừng (mili giây) trước khi sang bước tiếp.\n1000 ms = 1 giây.\nDùng khi cần chờ UI load, animation kết thúc, hoặc server phản hồi.", "500   →  nghỉ nửa giây\n2000  →  nghỉ 2 giây");
		dictionary["typingDelay"] = ("Độ trễ (ms) giữa mỗi ký tự khi gõ.\n• 0  — gõ tức thì (nhanh, có thể mất ký tự với app chậm)\n• 30–50 — an toàn cho hầu hết app\n• 100+ — dùng với app cũ phản hồi chậm", "30  →  khuyến nghị\n0   →  tốc độ tối đa");
		dictionary["imageFoundAction"] = ("Cách xử lý khi tìm thấy ảnh hoặc thỏa mãn điều kiện.\nContinue = chạy step kế tiếp.\nJump = nhảy đến Step Number chỉ định.\nStop = dừng workflow thành công.", "Continue\nJump\nStop");
		dictionary["jumpToStepOnFound"] = ("Số thứ tự step sẽ nhảy đến khi tìm thấy ảnh hoặc thỏa điều kiện (Step đầu tiên là số 1).", "5");
		dictionary["imageNotFoundAction"] = ("Cách xử lý khi ảnh không xuất hiện trước timeout hoặc điều kiện không thỏa mãn.\nFail = báo lỗi và dừng.\nContinue = bỏ qua lỗi, chạy step kế tiếp.\nJump = nhảy đến Step Number chỉ định.\nStop = dừng workflow thành công.", "Fail\nContinue\nJump\nStop");
		dictionary["jumpToStep"] = ("Số thứ tự step sẽ chạy tiếp khi chọn Jump. Step đầu tiên là số 1.", "12");
		dictionary["pollingInterval"] = ("Khoảng thời gian (ms) giữa mỗi lần kiểm tra.\nNhỏ = phát hiện nhanh hơn nhưng tốn CPU hơn.\nKhuyến nghị: 300–1000ms.", "500  →  kiểm tra mỗi 0.5 giây\n300  →  phát hiện nhanh hơn");
		dictionary["savePath"] = ("Đường dẫn lưu file ảnh chụp màn hình (.png).\nĐể trống → tự động tạo tên theo thời gian trong thư mục output/.\nHỗ trợ biến {{tên}}.", "C:\\screenshots\\step_{{stepIndex}}.png\n(trống = tự đặt tên)");
		dictionary["automationId"] = ("AutomationId của phần tử — ID do developer gán cho control.\nỔn định nhất: không đổi khi UI thay đổi kích thước hay ngôn ngữ.\nXem trong Accessibility Insights hoặc Inspect.exe.", "btnLogin\ntxtUsername\ncmbStatus");
		dictionary["elementName"] = ("Tên hiển thị của phần tử (thuộc tính Name trong UI Automation).\nThường là text của label, title của window, hoặc tooltip.\nKhớp gần đúng — không cần chính xác 100%.", "Đăng nhập\nOK\nClose");
		dictionary["controlType"] = ("Loại control theo Windows UI Automation:\nButton, Edit (TextBox), CheckBox, ComboBox, ListItem, MenuItem, Text, Window, Pane, ...\nĐể trống = tìm mọi loại control.", "Button\nEdit\nCheckBox");
		dictionary["className"] = ("Win32 class name của cửa sổ hoặc control.\nThường dùng để phân biệt các app có cùng title.\nXem trong Inspect.exe (Win SDK) hoặc Spy++.", "Chrome_WidgetWin_1  →  cửa sổ Chrome\nZaloMainWnd  →  cửa sổ chính Zalo\nEdit  →  ô nhập văn bản Win32");
		dictionary["logFolder"] = ("Thư mục lưu file log.\nĐể trống → chỉ hiện trong Run History, không tạo file.", "C:\\logs\n{{jobFolder}}\\reports");
		dictionary["logFileName"] = ("Tên file log (không cần đuôi — đuôi tự thêm theo định dạng).\nHỗ trợ biến: {{date}}, {{time}}, {{jobName}}.", "report_{{date}}\nlog_{{jobName}}_{{time}}");
		dictionary["logFormat"] = ("Định dạng file xuất ra:\n• txt  — văn bản thuần, mỗi dòng 1 record\n• csv  — bảng phân cách bằng dấu phẩy (mở bằng Excel)\n• xlsx — Excel có định dạng", "csv  →  dễ mở bằng Excel\nxlsx →  có định dạng màu sắc");
		dictionary["tableMode"] = ("Bật để tự nhận dạng nội dung dạng bảng.\nDùng khi message chứa dữ liệu từ OCR, JSON, hoặc danh sách.\nTắt → ghi nguyên text.", "");
		dictionary["appendMode"] = ("Bật → ghi thêm vào cuối file (không xóa dữ liệu cũ).\nTắt → ghi đè toàn bộ file mỗi lần chạy.", "");
		dictionary["browserType"] = ("Trình duyệt dùng để automation:\n• Chrome — Google Chrome (khuyến nghị, hỗ trợ tốt nhất)\n• Firefox — Mozilla Firefox\n• Edge — Microsoft Edge (dùng Chromium engine)", "Chrome");
		dictionary["headless"] = ("Bật để chạy trình duyệt ở chế độ ẩn (không hiện cửa sổ).\nNhanh hơn và không cần màn hình.\nLưu ý: một số trang detect và chặn headless browser.", "");
		dictionary["attribute"] = ("Tên thuộc tính HTML cần lấy giá trị.\nCác thuộc tính phổ biến: href, value, src, class, id, data-*", "href   →  link URL của thẻ <a>\nvalue  →  giá trị ô input\nclass  →  class CSS\nsrc    →  URL ảnh");
		dictionary["script"] = ("JavaScript cần chạy trong trang.\nKết quả của lệnh return sẽ lưu vào biến outputVariable.\nCó thể thao tác DOM trực tiếp.", "return document.title;\nreturn document.querySelector('#count').textContent;\ndocument.getElementById('btn').click();");
		dictionary["index"] = ("Chỉ số tab (bắt đầu từ 0).\n0 = tab đầu tiên, 1 = tab thứ hai, v.v.\nDùng khi workflow mở nhiều tab.", "0  →  tab đầu tiên\n1  →  tab thứ hai");
		dictionary["to"] = ("Địa chỉ email người nhận.\nNhiều người nhận: cách nhau bằng dấu chấm phẩy (;) hoặc dấu phẩy (,).\nHỗ trợ biến {{tên}}.", "admin@company.com\nuser@example.com; manager@example.com\n{{recipientEmail}}");
		dictionary["subject"] = ("Tiêu đề email. Hỗ trợ biến {{tên}}.", "Báo cáo tự động {{date}}\n[RPA] Job {{jobName}} hoàn thành");
		dictionary["attachments"] = ("Đường dẫn file đính kèm.\nNhiều file: cách nhau bằng dấu chấm phẩy (;).\nHỗ trợ biến {{tên}}.", "C:\\reports\\output.xlsx\n{{reportPath}}; {{logPath}}");
		dictionary["title"] = ("Tiêu đề của popup/dialog.\nHiện ở thanh tiêu đề phía trên.\nHỗ trợ biến {{tên}}.", "Xác nhận\nThông báo từ {{jobName}}");
		dictionary["theme"] = ("Giao diện màu sắc của popup:\n• dark    — nền tối, chữ trắng (mặc định)\n• cyber   — neon xanh lá\n• info    — xanh dương\n• success — xanh lá\n• warning — vàng cam\n• error   — đỏ", "success  →  thông báo thành công\nwarning  →  cảnh báo\nerror    →  thông báo lỗi");
		dictionary["showCloseButton"] = ("Bật để hiện nút ✕ ở góc trên phải cho phép người dùng tắt popup thủ công.\nNên bật khi có choices — người dùng có thể hủy.", "");
		dictionary["durationSeconds"] = ("Tự động đóng popup sau N giây.\n0 = chờ người dùng bấm (không tự đóng).\nDùng cho thông báo ngắn không cần phản hồi.", "0  →  chờ người dùng bấm\n3  →  tự đóng sau 3 giây");
		dictionary["scrollMode"] = ("Cách hiển thị nội dung popup:\n• Static — đứng yên\n• HorizontalLed — chạy từ phải sang trái\n• VerticalUp — chạy từ phía dưới lên trên", "HorizontalLed\nVerticalUp");
		dictionary["scrollSpeed"] = ("Tốc độ di chuyển nội dung tính bằng pixel mỗi giây. Giá trị hợp lệ: 10–500.", "30  →  chậm\n60  →  vừa\n120 →  nhanh");
		dictionary["scrollLoop"] = ("Bật để nội dung chạy lại liên tục. Tắt để chỉ chạy một lần.", "true / false");
		dictionary["direction"] = ("Hướng chạy của Scrolling Text Popup:\n• HorizontalLed — từ phải sang trái\n• VerticalUp — từ dưới lên", "HorizontalLed\nVerticalUp");
		dictionary["speed"] = ("Tốc độ chạy chữ tính bằng pixel mỗi giây. Giá trị hợp lệ: 10–500.", "30  →  chậm\n60  →  vừa\n120 →  nhanh");
		dictionary["fontSize"] = ("Cỡ chữ của popup chạy chữ. Giá trị hợp lệ: 12–72.", "24\n28\n36");
		dictionary["loop"] = ("Bật để chạy lặp liên tục. Tắt để popup tự đóng sau một lượt chạy.", "true / false");
		dictionary["choices"] = ("Danh sách nút lựa chọn, ngăn cách bằng dấu |.\nSau khi bấm, lựa chọn lưu vào biến resultVariable.\nDùng với IF để phân nhánh workflow.", "Có|Không\nTiếp tục|Dừng lại|Bỏ qua\nXác nhận|Hủy");
		dictionary["resultVariable"] = ("Tên biến lưu lựa chọn của người dùng (text của nút bấm).\nMặc định: {{popupResult}}.\nDùng với IF: {{popupResult}} == 'Có'", "userChoice\npopupResult");
		dictionary["sourceX"] = ("Tọa độ X của điểm bắt đầu kéo.", "200\n{{sourceX}}");
		dictionary["sourceY"] = ("Tọa độ Y của điểm bắt đầu kéo.", "300\n{{sourceY}}");
		dictionary["destinationX"] = ("Tọa độ X của điểm thả.", "900\n{{targetX}}");
		dictionary["destinationY"] = ("Tọa độ Y của điểm thả.", "500\n{{targetY}}");
		dictionary["durationMs"] = ("Thời gian di chuyển từ điểm nguồn đến điểm đích. Giá trị lớn giúp kéo mượt hơn.", "200\n500\n1000");
		dictionary["option"] = ("Tên hiển thị chính xác của mục cần chọn trong ComboBox/List.", "Completed\nĐồng ý");
		dictionary["state"] = ("Trạng thái cần đặt: Checked, Unchecked hoặc Toggle.", "Checked\nUnchecked\nToggle");
		dictionary["cell"] = ("Địa chỉ ô Excel theo dạng cột + dòng.", "A1\nC5\nAA20");
		dictionary["values"] = ("Các giá trị của dòng mới, ngăn cách bằng delimiter. Hỗ trợ {{biến}}.", "{{name}}|{{email}}|{{status}}");
		dictionary["delimiter"] = ("Ký tự phân cách dữ liệu. CSV thường dùng dấu phẩy hoặc chấm phẩy; tab nhập \\t.", ",\n;\n|\n\\t");
		dictionary["includeHeader"] = ("Bật để ghi tên cột ở dòng đầu của file đầu ra.", "true\nfalse");
		dictionary["readMode"] = ("Table = đọc cả bảng/range vào bộ nhớ (dùng cho Write Excel, Paste To Window…).\nCell = đọc đúng một ô vào biến.", "Table\nCell");
		dictionary["writeMode"] = ("Table = ghi cả bảng đang có trong bộ nhớ ra file.\nCell = ghi một giá trị vào một ô, giữ nguyên các ô khác.", "Table\nCell");
		dictionary["mode"] = ("Send = gửi dữ liệu qua cổng COM (một giá trị hoặc từng dòng bảng).\nListen = mở cổng rồi ĐỨNG CHỜ dữ liệu đến (cân, máy đo…).", "Send\nListen");
		dictionary["terminator"] = ("Ký tự báo hết một gói dữ liệu khi Listen. Thiết bị thường kết thúc bằng xuống dòng.\nNone = tự cắt gói khi im lặng 150ms sau byte cuối.", "CRLF\nLF\nNone");
		dictionary["listenTimeoutMs"] = ("Thời gian chờ tối đa (ms). Hết giờ mà không có dữ liệu → step Fail.\n0 = chờ vô hạn, dừng bằng nút Stop.", "0\n30000\n60000");
		dictionary["format"] = ("Định dạng ngày giờ kết quả (chuẩn .NET).", "yyyy-MM-dd HH:mm:ss\ndd/MM/yyyy\nHH:mm:ss\nyyyyMMdd_HHmmss");
		dictionary["years"] = ("Số năm cộng thêm. Số âm = trừ.", "1\n-2");
		dictionary["months"] = ("Số tháng cộng thêm. Số âm = trừ.", "1\n-6");
		dictionary["days"] = ("Số ngày cộng thêm. Số âm = trừ.", "7\n-1");
		dictionary["hours"] = ("Số giờ cộng thêm. Số âm = trừ.", "8\n-12");
		dictionary["minutes"] = ("Số phút cộng thêm. Số âm = trừ.", "30\n-15");
		dictionary["seconds"] = ("Số giây cộng thêm. Số âm = trừ.", "45\n-30");
		dictionary["fromValue"] = ("Thời điểm bắt đầu để tính khoảng cách. Trống = hiện tại.", "2026-12-25 08:30\n{{startTime}}");
		dictionary["toValue"] = ("Thời điểm kết thúc để tính khoảng cách. Trống = hiện tại.", "2026-12-26 10:00\n{{endTime}}");
		dictionary["unit"] = ("Đơn vị của kết quả trả về.", "Seconds\nMinutes\nHours\nDays\nMilliseconds");
		dictionary["targetTime"] = ("Mốc thời gian cần chờ đến.\nNhập HH:mm = hôm nay (đã qua thì chờ sang mai nếu bật tuỳ chọn), hoặc ngày giờ đầy đủ.", "07:30\n2026-12-25 08:00:00");
		dictionary["waitTomorrow"] = ("Nếu giờ HH:mm hôm nay đã qua thì tự động chờ đến ngày mai.", "true\nfalse");
		dictionary["timerName"] = ("Tên đồng hồ đo thời gian — StopwatchStart và StopwatchStop cùng tên tạo thành một cặp, nên đo được nhiều đoạn song song.", "timer\ntimerDocExcel");
		dictionary["expression"] = ("Biểu thức số học: +  -  *  /  % (chia lấy dư) và ngoặc ( ).\nDùng {{biến}} trực tiếp; số thập phân viết bằng dấu chấm.", "{{a}} + {{b}}\n({{price}} * {{qty}}) * 1.1\n{{stt}} % 2");
		dictionary["input"] = ("Chuỗi nguồn cần xử lý. Hỗ trợ {{biến}} — thường là kết quả OCR, serial, Excel.", "{{ocrText}}\n{{serialData}}\nABC-123-XYZ");
		dictionary["startIndex"] = ("Vị trí bắt đầu cắt: 1 = ký tự đầu; số âm = đếm từ cuối (-4 = 4 ký tự cuối).", "1\n5\n-4");
		dictionary["length"] = ("Số ký tự cần lấy. Để trống = lấy đến hết chuỗi.", "(trống)\n6");
		dictionary["search"] = ("Chuỗi con cần tìm/thay thế.", "-\nVND\n{{tuKhoa}}");
		dictionary["replaceWith"] = ("Chuỗi thay thế. Để trống = xoá chuỗi cần tìm.", "(trống)\n_\n{{giaTriMoi}}");
		dictionary["ignoreCase"] = ("Bật để không phân biệt chữ hoa/thường khi tìm.", "true\nfalse");
		dictionary["index"] = ("Lấy phần thứ mấy sau khi tách: 1 = phần đầu; -1 = phần cuối.", "1\n2\n-1");
		dictionary["trimMode"] = ("Cắt ở đâu: Both = hai đầu, Start = đầu chuỗi, End = cuối chuỗi.", "Both\nStart\nEnd");
		dictionary["trimChars"] = ("Các ký tự cần cắt bỏ. Để trống = cắt khoảng trắng.", "(trống)\n0\n#*");
		dictionary["caseMode"] = ("UPPER = IN HOA, lower = in thường, Capitalize = Viết Hoa Đầu Từ.", "UPPER\nlower\nCapitalize");
		dictionary["padSide"] = ("Đệm bên trái (Left) hay phải (Right).", "Left\nRight");
		dictionary["totalLength"] = ("Độ dài tổng của chuỗi sau khi đệm.", "6\n10");
		dictionary["padChar"] = ("Ký tự dùng để đệm (một ký tự).", "0\n \n*");
		dictionary["pattern"] = ("Mẫu regex .NET. Lấy phần khớp ĐẦU TIÊN.", "\\d{6}\n[A-Z]{2}-\\d+\n\\d{2}/\\d{2}/\\d{4}");
		dictionary["regexGroup"] = ("Group cần lấy trong mẫu: số thứ tự hoặc tên. Trống = cả phần khớp.", "(trống)\n1\nma");
		dictionary["transport"] = ("Đường truyền tới PLC.\n• TCP: qua LAN (FP7/FP-X có ET-LAN) — nhập IP + port.\n• Serial: qua cổng COM (RS232/485) — chọn COM + baud/parity.", "TCP\nSerial");
		dictionary["device"] = ("Thiết bị PLC Panasonic.\nWord: DT (data register), LD, FL — địa chỉ thập phân.\nBit: X/Y/R/L — ký tự cuối là bit (hex 0..F), phần còn lại là word thập phân (R10 = word 1, bit 0).", "DT100\nLD10\nR10\nX1A\nY0");
		dictionary["wordFormat"] = ("Cách hiểu giá trị word 16-bit.\n• Unsigned16: 0..65535\n• Signed16: -32768..32767\n• Int32: ghép 2 word (word thấp trước) thành số 32-bit\n• Hex: chuỗi 4 ký tự hex.", "Unsigned16\nSigned16\nInt32\nHex");
		dictionary["station"] = ("Số hiệu station trong khung MEWTOCOL (mặc định 1, dải 1–99).", "1\n2");
		dictionary["command"] = ("Lệnh MEWTOCOL tự gõ — chỉ phần sau %station. App tự thêm %station + BCC + CR.\n#RCSX0000 = đọc contact X0; #RDD0010000100 = đọc DT100; #RT = trạng thái PLC.", "#RCSX0000\n#RDD0010000100\n#RT");
		dictionary["ocrEngine"] = ("Tesseract = engine đi kèm app (offline, ổn định).\nWindowsOcr = engine có sẵn của Windows 10/11 — nhanh hơn nhiều, đọc chữ giao diện màn hình thường chính xác hơn; cần language pack tiếng Việt của Windows, thiếu thì tự fallback về Tesseract.", "Tesseract\nWindowsOcr");
		dictionary["decimals"] = ("Số chữ số thập phân để làm tròn kết quả. Để trống = giữ nguyên.", "0\n2");
		dictionary["tryJob"] = ("Tên Job chạy trong nhánh Try. Đây là Job chính cần được bảo vệ. Không cần nhập đuôi .json.", "XuLyDuLieu\n{{jobCanChay}}");
		dictionary["catchJob"] = ("Tên Job chạy khi Try có step thất bại. Để trống nếu không cần xử lý lỗi.", "GhiNhanLoi\nChupManHinhLoi");
		dictionary["finallyJob"] = ("Tên Job luôn chạy sau Try/Catch. Dùng để đóng ứng dụng, lưu log hoặc giải phóng tài nguyên.", "DongUngDung\nDonDepFileTam");
		dictionary["errorVariable"] = ("Tên biến nhận nội dung lỗi do Action tạo ra. Với Try/Catch, Catch Job có thể đọc biến này.", "lastError\ncmdError");
		dictionary["failedStepVariable"] = ("Tên biến nhận tên step đã thất bại trong Try Job.", "failedStep");
		dictionary["successVariable"] = ("Tên biến Boolean cho biết Try Job thành công hay không.", "trySucceeded");
		dictionary["triggerKey"] = ("Tên biến cụ thể cần đọc từ trigger data.\nĐể trống → đọc toàn bộ nội dung trigger, lưu vào outputVariable.\nDùng khi trigger gửi JSON chứa nhiều field.", "email\nphoneNumber\norderId");
		dictionary["defaultValue"] = ("Giá trị trả về nếu không tìm thấy triggerKey.\nDùng để tránh lỗi khi trigger thiếu field.", "(trống)\n0\nN/A");
		dictionary["delayMs"] = ("Dừng N ms trước khi thực hiện paste.\nDùng khi cần chờ cửa sổ đích focus xong.\nMặc định: 200ms.", "200  →  khuyến nghị\n500  →  nếu cửa sổ mở chậm");
		dictionary["tableFormat"] = ("Định dạng bảng khi paste dữ liệu dạng bảng:\n• Auto        — tự chọn định dạng phù hợp\n• TextArt     — vẽ bảng bằng ký tự ASCII (│ ─ ┼)\n• MarkdownTable — bảng Markdown (| col | col |)\n• FixedWidth  — căn cột theo độ rộng cố định\n• PlainText   — văn bản thuần không format\n• TSV         — tab-separated (dán thẳng vào Excel)", "Auto\nTSV  →  khi paste vào Excel\nMarkdownTable  →  khi paste vào Zalo/Slack");
		dictionary["fontName"] = ("Font chữ dùng khi paste văn bản có định dạng.\nĐể trống = dùng font mặc định của ứng dụng đích.\nMono font giúp bảng ASCII hiển thị đúng.", "Calibri\nCourier New  →  cho bảng ASCII\nArial");
		_paramHelp = dictionary;
		Dictionary<string, string> dictionary2 = new Dictionary<string, string>();
		dictionary2["_timeout"] = "Maximum time (ms) for the step to complete.\nOn timeout the step fails (or continues if 'Continue on error' is on).";
		dictionary2["_retryCount"] = "Number of automatic retries if the step fails.\nEach retry is ~500ms apart.";
		dictionary2["_delayAfterMs"] = "Pause N ms after the step finishes, before the next step.\nUseful to wait for the UI to update or an animation to end.";
		dictionary2["_continueOnError"] = "Turn on to let the workflow continue to the next step even if this step fails.\nUsually combined with a result variable (imageFound, etc.) and an IF.";
		dictionary2["x"] = "X coordinate (pixels from the left edge of the screen).\nUse {{variable}} when the coordinate comes from a previous step (WaitForImage, Find Element).";
		dictionary2["y"] = "Y coordinate (pixels from the top edge of the screen).\nUse {{variable}} when the coordinate comes from a previous step.";
		dictionary2["clickType"] = "Click type:\n• Left  — normal left click\n• Right — right click (opens context menu)\n• Double — double click";
		dictionary2["waitBeforeMs"] = "Pause N ms before performing the click.\nUse when you need to wait for an animation / hover effect first.";
		dictionary2["delta"] = "Mouse scroll amount.\nPositive (+) = scroll up, negative (-) = scroll down.";
		dictionary2["direction"] = "Scroll direction: Vertical (up/down) or Horizontal (left/right).";
		dictionary2["text"] = "Text to type. Supports:\n• Variables: {{username}}\n• Special keys: {ENTER} {TAB} {BACKSPACE} {DELETE}\n• Normal Unicode characters";
		dictionary2["clearFirst"] = "Turn on to clear the whole field before typing.\nUse when the field already has data.";
		dictionary2["pressEnter"] = "Turn on to automatically press Enter (Return) after the text typing is completed.";
		dictionary2["typingDelayMs"] = "Delay (ms) between each character while typing.\n0 = instant (fast but may drop characters in slow apps).\n30–50 = safe for most apps.";
		dictionary2["key"] = "Name of the key to press.\nUse standard Windows names: Enter, Tab, Escape, Delete, BackSpace,\nF1–F12, Home, End, PageUp, PageDown, Space, Insert.";
		dictionary2["modifiers"] = "Modifier keys combined with the main key.\nSupports: Ctrl, Alt, Shift (combine with +).";
		dictionary2["path"] = "Full path to the .exe file or a command name.\nSupports environment variables: %USERPROFILE%, %APPDATA%, etc.";
		dictionary2["arguments"] = "Parameters passed to Macro or application.\n• For Macro: Comma-separated arguments if VBA function takes parameters; if parameterless Sub (Sub MyMacro()), LEAVE COMPLETELY EMPTY.\n• For OpenApp: Command-line arguments.";
		dictionary2["macroName"] = "Name of the Macro (Sub or Function) in the Excel file. Use the exact name declared in VBA (e.g., RP_ROOM_SEV or Module1.RP_ROOM_SEV).";
		dictionary2["outputPidVariable"] = "Variable name to store the Process ID (PID) and window identifier after launch. Default is appPid. You can use {{appPid}} in Close App to close this specific app.";
		dictionary2["ProcessName"] = "Process name to terminate (without .exe). E.g., chrome, excel, notepad, POWERPNT.";
		dictionary2["ProcessId"] = "Process ID (PID) or variable (e.g., {{appPid}}, {{ppt1}}, or ppt1). Gracefully closes (WM_CLOSE) the specific window without terminating other files.";
		dictionary2["WindowTitle"] = "Window title or file name to close (optional). Used when multiple files share the same PID (like 2 PPT files) to target only this specific file.";
		dictionary2["ForceKill"] = "Enable to forcibly terminate the entire process (hard kill). Default is false for graceful close like clicking the X button.";
		dictionary2["KillProcessTree"] = "Enable to terminate the entire process tree including child processes.";
		dictionary2["Timeout"] = "Maximum timeout in milliseconds to wait for the process to exit.";
		dictionary2["windowTitle"] = "Title of the window to find.\nMatches partially (no need to match the whole title).\nSupports {{variable}}.";
		dictionary2["waitAfterMs"] = "Wait an extra N ms after the window appears.\nEnsures the UI has finished loading before the next action.";
		dictionary2["provider"] = "Database provider used by this action.";
		dictionary2["connectionString"] = "Server and connection options. Do not include User or Password here.";
		dictionary2["userName"] = "Database login user.";
		dictionary2["password"] = "Stored in Windows Credential Manager instead of the Job file.";
		dictionary2["databaseName"] = "Database name, or Oracle Data Source/service.";
		dictionary2["tableName"] = "Table or schema.table used by the {{table}} token in SQL Command.";
		dictionary2["sqlCommand"] = "SQL command to execute. Use Expand to edit it in a larger window.";
		dictionary2["resultMode"] = "Table stores the current in-memory table. Column extracts one selected column.";
		dictionary2["selectedColumns"] = "Comma-separated columns to keep. Leave empty to keep all returned columns.";
		dictionary2["columnName"] = "Column to extract in Column mode.";
		dictionary2["columnValueMode"] = "FirstValue returns the first row. AllValues returns a JSON array.";
		dictionary2["tableTitle"] = "In-memory table title used by later table actions.";
		dictionary2["outputMode"] = "Output mode:\n• Paste: Automatically pastes (Ctrl+V) into active cursor/window (preserves Excel cell grids, Word/Teams images).\n• Type: Simulates keyboard typing character by character.\n• CopyToClipboard: Only copies data to the Windows Clipboard.\n• ShowPopup: Opens a popup window displaying the content.";
		dictionary2["setDataItems"] = "List of variables to output or paste. Click '+ Add Variable' to add multiple variables to paste sequentially.\nEach variable supports custom data types (Auto/Table/Image/Text), trailing keys (Enter/Tab), and image resizing.";
		dictionary2["actionAfter"] = "Key to press automatically after pasting each item:\n• None: Do not press any key.\n• Enter: Press Enter (new line).\n• Tab: Press Tab (navigate to next Excel cell or form field).\n• Space: Press Space.";
		dictionary2["imageResizeMode"] = "Image resizing mode:\n• Original: Keep original size.\n• ScalePercent: Scale by percentage (e.g. 50, 75, 150).\n• CustomPixels: Specify exact Width x Height in pixels.";
		dictionary2["_curlImport"] = "CURL command containing full URL, method, headers and body. Paste here to auto-fill the entire step.\nIncludes built-in templates: 'Standard Chat' and 'Advanced Chat'.";
		dictionary2["authValue"] = "API Key, Bearer Token, or auth token for the request. Auto-detected from CURL. Supports {{apiKey}}.";
		dictionary2["input_value"] = "Input prompt or text sent to the AI. Supports variables {{GetData1_Data1}} or {{GetData1_Table1}}.\nAuto-syncs two-way into CURL and Request Body.";
		dictionary2["parseMode"] = "Response parsing mode:\n• AutoExtract: Automatically extracts AI answer text (supports OpenAI, Claude, Ollama, generic results.message.text).\n• JsonPaths: Tries fallback JSON paths top-to-bottom.\n• FieldNames: Finds preferred fields by name.\n• Regex: Extracts via regex pattern.\n• Python: Runs custom Python script.\n• RawResponse: Keeps raw API response.";
		dictionary2["outputVariable"] = "Variable that stores the parsed result (default: apiResult). Use {{apiResult}} in subsequent steps to paste, write, or evaluate in IF conditions.";
		dictionary2["jsonPaths"] = "Fallback JSON paths (one path per line), evaluated top-to-bottom until a value is found.";
		dictionary2["fieldNames"] = "Preferred field names to extract, comma-separated.";
		dictionary2["regexPattern"] = "Regular expression pattern to extract data from API response.";
		dictionary2["regexGroup"] = "Regex capturing group index (0 = full match, 1 = first group).";
		dictionary2["pythonCode"] = "Custom Python code to filter and parse response JSON. Assign final result to variable 'result'.";
		dictionary2["pythonExecutable"] = "Python command or path on the system (default: python).";
		dictionary2["pythonTimeoutSeconds"] = "Maximum execution time in seconds for Python script (default: 30s).";
		dictionary2["streamMode"] = "Action when delivering API output:\n• PasteRichFormat (Recommended): Converts Markdown to rich HTML tables, bullet lists, bold text, and newlines when pasting into Word/Teams/Excel/Web!\n• TypeText: Types keystrokes in real time directly into the target app.\n• LivePopup: Displays in a floating dark-theme window.\n• None: Only saves result to variable.";
		dictionary2["streamTargetPositionMode"] = "Insertion position in the target application:\n• Caret (Recommended): Outputs directly at current blinking cursor, without clicking or moving caret.\n• Coordinate: Clicks specific (X, Y) coordinates before outputting.";
		dictionary2["streamTargetWindow"] = "Title of target window to type/paste into (Word, Notepad, Teams...). Empty = active window. Click '\ud83c\udfaf Teach Window' to auto-capture.";
		dictionary2["enableStreaming"] = "Enable real-time response streaming (Server-Sent Events). For PasteRichFormat, keep this OFF for maximum 10s server speed and zero timeouts.";
		dictionary2["streamTokenJsonPath"] = "JSON Path to extract token from SSE stream chunks. Leave empty to auto-detect.";
		dictionary2["streamDelayMs"] = "Typing delay between characters (ms) in TypeText mode. Set to 0 for normal typing speed.";
		dictionary2["showProcessingPopup"] = "Displays a circular cyberpunk glowing AI Processing loading orb while waiting for response.";
		dictionary2["outputPath"] = "Path to save the image file (.png).\nLeave empty → auto-save into the output/ folder with a timestamped name.";
		dictionary2["outputVariable"] = "Name of the variable to store the result.\nUse {{var_name}} in later steps to read it back.";
		dictionary2["exportToFile"] = "Turn on to write the recognized result directly to an Excel or TXT file.";
		dictionary2["fileFormat"] = "Recognized result output format: xlsx or txt.";
		dictionary2["fileVariable"] = "Variable storing the full path of the generated file.";
		dictionary2["imageData"] = "The taught template image (stored as base64).\nClick 'Teach Image' to capture a screen region.";
		dictionary2["threshold"] = "Similarity threshold (0.0 – 1.0).\n• 0.95+ : very strict, may miss on small changes\n• 0.85  : balanced, recommended default\n• 0.70- : prone to false positives";
		dictionary2["pollingMs"] = "How often (ms) to check inside the wait loop.\nSmaller = detects faster but uses more CPU.";
		dictionary2["foundVariable"] = "Variable that stores the search result.\n'true' = found, 'false' = timed out without finding.\nUse with IF to branch.";
		dictionary2["outputVarX"] = "Variable storing the X coordinate of the found image's center.\nUse in a later Click step to click the right spot.";
		dictionary2["outputVarY"] = "Variable storing the Y coordinate of the found image's center.";
		dictionary2["offsetX"] = "Shift the click X px from the found image's center.\nPositive = right, negative = left.\nUse to click off-center.";
		dictionary2["offsetY"] = "Shift the click Y px from the found image's center.\nPositive = down, negative = up.";
		dictionary2["condition"] = "Expression that returns true/false.\nUse {{variable}} and operators: ==  !=  >  <  >=  <=  &&  ||\nString compare: use single quotes '...'";
		dictionary2["variableName"] = "Name of the variable to create or read.\nUse {{var_name}} in later steps to get its value.\nNo spaces in the name.";
		dictionary2["value"] = "Value assigned to the variable.\nSupports: other variables {{x}}, string concatenation, basic arithmetic.";
		dictionary2["iterationVariable"] = "Loop counter variable name (starts at 1).\nUse {{name}} in child steps to know the current iteration.";
		dictionary2["count"] = "Number of iterations (only with loopType = Count).\nSupports {{variable}}.";
		dictionary2["loopType"] = "Loop type:\n• Count — loop exactly N times\n• WhileCondition — loop until the condition is false";
		dictionary2["message"] = "Log content. Supports {{variable}}.\nShown in the Log panel during a job and written to the log file.";
		dictionary2["level"] = "Log level:\n• Info — normal info (blue)\n• Warning — warning (yellow)\n• Error — error (red)";
		dictionary2["filePath"] = "File path. Supports:\n• Absolute path: C:\\data\\file.txt\n• Variable: {{inputFile}}\n• Relative to the job folder";
		dictionary2["content"] = "Content to write to the file. Supports {{variable}} and the newline character \\n.";
		dictionary2["encoding"] = "File encoding.\n• utf-8 — standard Unicode (recommended)\n• utf-8-bom — UTF-8 with BOM (needed by Excel)\n• ansi — Windows-1252";
		dictionary2["sheetName"] = "Sheet name in the Excel file.\nLeave empty = read the first sheet automatically.";
		dictionary2["hasHeader"] = "Turn on if the first row is the column header.\nColumns are named by the header instead of A, B, C...";
		dictionary2["range"] = "Data range to read (Excel notation).\nLeave empty = read the whole sheet.";
		dictionary2["selector"] = "Selector value used to find the element on the page.\nMust match the selector type chosen above.";
		dictionary2["selectorType"] = "How to locate the target element.\nFor mouse actions:\n• Coordinate — by screen X/Y\n• UIAutomation — by control properties (AutomationId, Name...)\nFor web (Selenium):\n• CssSelector, XPath, Id, Name, LinkText, ClassName, TagName";
		dictionary2["url"] = "URL of the web page to open/navigate to, or the API endpoint (for HTTP Request).\nMust include http:// or https://. Supports {{variable}}.";
		dictionary2["method"] = "HTTP method:\n• GET — fetch data (no body)\n• POST — send new data\n• PUT — full update\n• PATCH — partial update\n• DELETE — delete";
		dictionary2["authType"] = "Authentication sent with the request:\n• None — no auth\n• BearerToken — adds header Authorization: Bearer <token>\n• ApiKey — puts the key into the header named in 'authHeader'\n• BasicAuth — enter user:password, auto Base64-encoded";
		dictionary2["authValue"] = "Auth value, depending on authType:\n• BearerToken → paste the token\n• ApiKey → paste the API key\n• BasicAuth → enter as user:password\nSupports {{variable}}.";
		dictionary2["authHeader"] = "Name of the header carrying the API key — ONLY used when authType = ApiKey.\nDefault: X-API-Key.";
		dictionary2["contentType"] = "Content type of the body (Content-Type header).\nSet it to match the format of the body you send.";
		dictionary2["headers"] = "Extra headers as a JSON object (besides the auth above).\nMalformed JSON fails the step with a clear error.";
		dictionary2["body"] = "Request body (for POST/PUT/PATCH).\nUse JSON, form data, or text depending on the API.\nIgnored when method is GET/HEAD.";
		dictionary2["outputBody"] = "Variable that stores the whole response body.\nIf the response is a JSON object, each top-level key becomes a sub-variable {{name.key}}.";
		dictionary2["outputStatus"] = "Variable that stores the HTTP status code (200, 404, 500...).\nUse with IF to handle errors.";
		dictionary2["responseJsonPath"] = "Path used to select one value from the JSON response. Supports properties and array indexes.";
		dictionary2["jsonPathOutput"] = "Variable that stores the value selected by Response JSON Path.";
		dictionary2["timeoutMs"] = "Maximum time (ms) to wait for the request; must be greater than 0.\nOn timeout the step fails with a timeout error.";
		dictionary2["command"] = "Shell command to run. Runs in cmd.exe.\nUse {{variable}} inside the command.";
		dictionary2["workingDirectory"] = "Working directory when running the command.\nLeave empty = the job's current folder.";
		dictionary2["waitForExit"] = "Turn on to wait for the command to finish before the next step.\nTurn off to run in the background (fire-and-forget).";
		dictionary2["code"] = "C# code to execute.\nCan use variables via the injected IVariableService.\nThe return value is stored in outputVariable.";
		dictionary2["milliseconds"] = "Pause time (milliseconds) before the next step.\n1000 ms = 1 second.\nUse to wait for the UI to load, an animation to end, or a server reply.";
		dictionary2["typingDelay"] = "Delay (ms) between each character while typing.\n• 0  — instant (fast, may drop characters in slow apps)\n• 30–50 — safe for most apps\n• 100+ — for old, slow-responding apps";
		dictionary2["pollingInterval"] = "Interval (ms) between each check.\nSmaller = detects faster but uses more CPU.\nRecommended: 300–1000ms.";
		dictionary2["savePath"] = "Path to save the screenshot file (.png).\nLeave empty → auto-create a timestamped name in the output/ folder.\nSupports {{variable}}.";
		dictionary2["automationId"] = "The element's AutomationId — an ID the developer assigns to a control.\nMost stable: unchanged when the UI resizes or changes language.\nFind it in Accessibility Insights or Inspect.exe.";
		dictionary2["elementName"] = "The element's display name (the Name property in UI Automation).\nUsually the label text, window title, or tooltip.\nFuzzy match — no need for 100% exact.";
		dictionary2["controlType"] = "Control type per Windows UI Automation:\nButton, Edit (TextBox), CheckBox, ComboBox, ListItem, MenuItem, Text, Window, Pane, ...\nLeave empty = match any control type.";
		dictionary2["className"] = "Win32 class name of the window or control.\nUsed to tell apart apps with the same title.\nFind it in Inspect.exe (Win SDK) or Spy++.";
		dictionary2["logFolder"] = "Folder to save the log file.\nLeave empty → only shown in Run History, no file created.";
		dictionary2["logFileName"] = "Log file name (no extension — it's added by format).\nSupports variables: {{date}}, {{time}}, {{jobName}}.";
		dictionary2["logFormat"] = "Output file format:\n• txt  — plain text, one record per line\n• csv  — comma-separated table (opens in Excel)\n• xlsx — formatted Excel";
		dictionary2["tableMode"] = "Turn on to auto-detect table-shaped content.\nUse when the message holds data from OCR, JSON, or a list.\nOff → write the raw text.";
		dictionary2["appendMode"] = "On → append to the end of the file (keep old data).\nOff → overwrite the whole file each run.";
		dictionary2["browserType"] = "Browser used for automation:\n• Chrome — Google Chrome (recommended, best supported)\n• Firefox — Mozilla Firefox\n• Edge — Microsoft Edge (Chromium engine)";
		dictionary2["headless"] = "Turn on to run the browser hidden (no window).\nFaster and needs no display.\nNote: some sites detect and block headless browsers.";
		dictionary2["attribute"] = "Name of the HTML attribute to read.\nCommon ones: href, value, src, class, id, data-*";
		dictionary2["script"] = "JavaScript to run in the page.\nThe return value is stored in outputVariable.\nCan manipulate the DOM directly.";
		dictionary2["index"] = "Tab index (starts at 0).\n0 = first tab, 1 = second tab, etc.\nUse when the workflow opens multiple tabs.";
		dictionary2["to"] = "Recipient email address.\nMultiple recipients: separate with a semicolon (;) or comma (,).\nSupports {{variable}}.";
		dictionary2["subject"] = "Email subject. Supports {{variable}}.";
		dictionary2["attachments"] = "Attachment file paths.\nMultiple files: separate with a semicolon (;).\nSupports {{variable}}.";
		dictionary2["title"] = "Popup/dialog title.\nShown in the top title bar.\nSupports {{variable}}.";
		dictionary2["theme"] = "Popup color theme:\n• dark    — dark background, white text\n• cyber   — neon\n• info    — blue\n• success — green\n• warning — amber\n• error   — red";
		dictionary2["showCloseButton"] = "Turn on to show a ✕ button at the top-right so the user can close the popup manually.\nRecommended with choices — lets the user cancel.";
		dictionary2["durationSeconds"] = "Auto-close the popup after N seconds.\n0 = wait for the user to click (no auto-close).\nUse for short notifications with no response needed.";
		dictionary2["scrollMode"] = "Popup content mode: Static, HorizontalLed (right to left), or VerticalUp (bottom to top).";
		dictionary2["scrollSpeed"] = "Content movement speed in pixels per second. Valid range: 10–500.";
		dictionary2["scrollLoop"] = "Turn on to repeat the scrolling content continuously.";
		dictionary2["direction"] = "Scrolling Text Popup direction: HorizontalLed (right to left) or VerticalUp (bottom to top).";
		dictionary2["speed"] = "Scrolling speed in pixels per second. Valid range: 10–500.";
		dictionary2["fontSize"] = "Scrolling text font size. Valid range: 12–72.";
		dictionary2["loop"] = "Turn on to repeat continuously. When off, the popup closes after one pass.";
		dictionary2["choices"] = "List of choice buttons, separated by |.\nWhen clicked, the choice is stored in resultVariable.\nUse with IF to branch the workflow.";
		dictionary2["resultVariable"] = "Variable storing the user's choice (the button's text).\nDefault: {{popupResult}}.\nUse with IF: {{popupResult}} == 'Yes'";
		dictionary2["sourceX"] = "X coordinate where dragging starts.";
		dictionary2["sourceY"] = "Y coordinate where dragging starts.";
		dictionary2["destinationX"] = "X coordinate where the item is dropped.";
		dictionary2["destinationY"] = "Y coordinate where the item is dropped.";
		dictionary2["durationMs"] = "Movement duration from source to destination. A larger value produces a smoother drag.";
		dictionary2["option"] = "Exact visible name of the option to select from a ComboBox or List.";
		dictionary2["state"] = "Target state: Checked, Unchecked, or Toggle.";
		dictionary2["cell"] = "Excel cell address in column-and-row format, such as A1 or C5.";
		dictionary2["values"] = "Values for the new row separated by delimiter. Supports {{variables}}.";
		dictionary2["delimiter"] = "Data separator. CSV commonly uses comma or semicolon; enter \\t for tab.";
		dictionary2["includeHeader"] = "Turn on to write column names as the first output row.";
		dictionary2["tryJob"] = "Job name executed in the Try branch. This is the main job being protected. The .json extension is not required.";
		dictionary2["catchJob"] = "Job name executed when a step in Try fails. Leave empty when no error handler is needed.";
		dictionary2["finallyJob"] = "Job name always executed after Try/Catch. Use it to close apps, save logs, or release resources.";
		dictionary2["errorVariable"] = "Variable name receiving error output produced by the action. A Catch job can read this variable.";
		dictionary2["failedStepVariable"] = "Variable name receiving the failed step name from the Try job.";
		dictionary2["successVariable"] = "Boolean variable indicating whether the Try job succeeded.";
		dictionary2["triggerKey"] = "Specific variable name to read from the trigger data.\nLeave empty → read the whole trigger content into outputVariable.\nUse when the trigger sends JSON with many fields.";
		dictionary2["defaultValue"] = "Value returned if triggerKey is not found.\nUse to avoid errors when the trigger is missing a field.";
		dictionary2["delayMs"] = "Pause N ms before performing the paste.\nUse to wait for the target window to gain focus.\nDefault: 200ms.";
		dictionary2["tableFormat"] = "Table format when pasting tabular data:\n• Auto        — pick a suitable format automatically\n• TextArt     — draw the table with ASCII chars (│ ─ ┼)\n• MarkdownTable — Markdown table (| col | col |)\n• FixedWidth  — align columns to fixed widths\n• PlainText   — plain text, no formatting\n• TSV         — tab-separated (paste straight into Excel)";
		dictionary2["fontName"] = "Font used when pasting formatted text.\nLeave empty = use the target app's default font.\nA mono font makes ASCII tables align correctly.";
		dictionary2["condition"] = "Condition expression that evaluates to true or false.\nSupports operators: ==  !=  >  <  >=  <=  && (AND)  || (OR)\nWrap strings in single quotes, e.g. 'active'\n\nCommon condition examples:\n• Image check (WaitImage):   {{imageFound}} == 'true'\n• Work hours (Date Time):    {{dtHour}} >= 8 && {{dtHour}} < 17\n• Time string comparison:    {{dtTime}} >= '08:00:00'\n• Weekend check (Date Time): {{dtIsWeekend}} == 'true'\n• Numeric comparison:        {{count}} > 0\n• String comparison:         {{status}} == 'active'";
		dictionary2["expression"] = "Expression or variable to evaluate in Switch or Math.\n\nIn Switch:\n• {{imageFound}}    → Case 'true' or 'false' (from WaitImage/WaitUntil)\n• {{dtHour}}        → Case 8, 12, 17 (work shifts during the day)\n• {{dtDayOfWeek}}   → Case 'Monday', 'Friday'\n• {{dtIsWeekend}}   → Case 'true' (weekend) or 'false' (workday)\n• {{screenState}}   → Case 'LOGIN', 'DASHBOARD', 'ERROR'\n\nIn Math: {{price}} * {{quantity}}";
		dictionary2["caseValue"] = "Value for this Case to match against the Switch expression (case-insensitive).\n\nExamples:\n• true / false     (results from WaitImage {{imageFound}}, WaitUntil, {{dtIsWeekend}})\n• 8, 12, 17        (hours from {{dtHour}})\n• Monday, Friday   (day of week from {{dtDayOfWeek}})\n• OK, ERROR, LOGIN (screen status)";
		dictionary2["loopType"] = "Loop execution mode:\n• Count — repeats exactly N times (counter: {{i}} starting from 0)\n• WhileCondition — repeats while the condition remains true\n\nExamples for While condition:\n• true                     → Infinite loop (exit via Break)\n• {{imageFound}} != 'true'  → Loop waiting for image to appear\n• {{dtHour}} < 17          → Loop until end of working hours\n• {{count}} < 10           → Loop by counter variable";
		dictionary2["iterationVariable"] = "Variable storing the loop index.\nDefault: i (Count mode starts from 0; While mode starts from 1).\nUse {{i}} inside loop steps to know the current iteration count.";
		_paramHelpEn = dictionary2;
	}
}
