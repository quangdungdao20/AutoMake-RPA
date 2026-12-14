using System;
using System.Collections.Generic;
using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Services;

internal static class HelpLocalization
{
	private static readonly Dictionary<string, string> VietnameseLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["_timeout"] = "Thời gian chờ tối đa (ms)",
		["_retryCount"] = "Số lần thử lại",
		["_delayAfterMs"] = "Delay sau khi chạy (ms)",
		["_continueOnError"] = "Tiếp tục khi lỗi",
		["x"] = "Tọa độ X",
		["y"] = "Tọa độ Y",
		["clickType"] = "Kiểu click",
		["waitBeforeMs"] = "Delay trước khi click (ms)",
		["delta"] = "Mức cuộn",
		["direction"] = "Hướng cuộn",
		["text"] = "Văn bản",
		["clearFirst"] = "Xóa trước khi nhập",
		["pressEnter"] = "Nhấn Enter sau khi nhập",
		["typingDelay"] = "Độ trễ gõ (ms)",
		["typingDelayMs"] = "Độ trễ giữa ký tự (ms)",
		["key"] = "Tên phím",
		["modifiers"] = "Phím bổ trợ",
		["path"] = "Đường dẫn",
		["arguments"] = "Tham số",
		["windowTitle"] = "Tiêu đề cửa sổ",
		["waitAfterMs"] = "Delay sau khi mở (ms)",
		["provider"] = "Nhà cung cấp cơ sở dữ liệu",
		["connectionString"] = "Chuỗi kết nối",
		["userName"] = "Tên người dùng",
		["password"] = "Mật khẩu",
		["databaseName"] = "Tên cơ sở dữ liệu",
		["tableName"] = "Tên bảng",
		["sqlCommand"] = "Lệnh SQL",
		["resultMode"] = "Kiểu kết quả",
		["selectedColumns"] = "Các cột được chọn",
		["columnName"] = "Tên cột",
		["columnValueMode"] = "Kiểu lấy giá trị",
		["tableTitle"] = "Tên bảng kết quả",
		["outputPath"] = "Đường dẫn xuất",
		["outputVariable"] = "Biến kết quả",
		["exportToFile"] = "Xuất ra file",
		["fileFormat"] = "Định dạng file",
		["fileVariable"] = "Biến đường dẫn file",
		["imageData"] = "Ảnh mẫu",
		["threshold"] = "Ngưỡng khớp",
		["pollingMs"] = "Chu kỳ kiểm tra (ms)",
		["foundVariable"] = "Biến kết quả tìm thấy",
		["outputVarX"] = "Biến lưu X",
		["outputVarY"] = "Biến lưu Y",
		["offsetX"] = "Độ lệch X",
		["offsetY"] = "Độ lệch Y",
		["condition"] = "Điều kiện",
		["expression"] = "Biểu thức / Biến kiểm tra",
		["caseValue"] = "Giá trị so khớp (Case Value)",
		["outputVarImage"] = "Biến lưu ảnh chụp",
		["variableName"] = "Tên biến",
		["value"] = "Giá trị",
		["iterationVariable"] = "Biến đếm vòng lặp",
		["count"] = "Số lần lặp",
		["loopType"] = "Kiểu vòng lặp",
		["message"] = "Nội dung",
		["level"] = "Mức log",
		["filePath"] = "Đường dẫn file",
		["content"] = "Nội dung ghi",
		["encoding"] = "Encoding",
		["sheetName"] = "Tên sheet",
		["hasHeader"] = "Dòng đầu là tiêu đề",
		["range"] = "Vùng dữ liệu",
		["selector"] = "Selector",
		["selectorType"] = "Kiểu selector",
		["url"] = "URL",
		["method"] = "Phương thức",
		["authType"] = "Kiểu xác thực",
		["authValue"] = "Giá trị xác thực",
		["authHeader"] = "Header xác thực",
		["contentType"] = "Content-Type",
		["headers"] = "Headers",
		["body"] = "Body",
		["outputBody"] = "Biến lưu body",
		["outputStatus"] = "Biến lưu status",
		["responseJsonPath"] = "JSON path phản hồi",
		["jsonPathOutput"] = "Biến kết quả JSON",
		["timeoutMs"] = "Timeout (ms)",
		["command"] = "Lệnh",
		["workingDirectory"] = "Thư mục làm việc",
		["waitForExit"] = "Chờ ứng dụng kết thúc",
		["code"] = "Mã lệnh",
		["milliseconds"] = "Thời gian chờ (ms)",
		["pollingInterval"] = "Chu kỳ kiểm tra (ms)",
		["savePath"] = "Đường dẫn lưu",
		["automationId"] = "AutomationId",
		["elementName"] = "Tên phần tử",
		["controlType"] = "ControlType",
		["className"] = "ClassName",
		["logFolder"] = "Thư mục log",
		["logFileName"] = "Tên file log",
		["logFormat"] = "Định dạng log",
		["tableMode"] = "Xuất dạng bảng",
		["appendMode"] = "Ghi nối tiếp",
		["browserType"] = "Loại trình duyệt",
		["headless"] = "Chạy ẩn",
		["attribute"] = "Tên thuộc tính",
		["script"] = "JavaScript",
		["index"] = "Chỉ số",
		["to"] = "Đến",
		["subject"] = "Tiêu đề",
		["attachments"] = "File đính kèm",
		["title"] = "Tiêu đề",
		["theme"] = "Chủ đề",
		["showCloseButton"] = "Hiện nút đóng",
		["durationSeconds"] = "Tự đóng sau (giây)",
		["scrollMode"] = "Kiểu cuộn",
		["scrollSpeed"] = "Tốc độ cuộn",
		["scrollLoop"] = "Lặp nội dung",
		["speed"] = "Tốc độ",
		["fontSize"] = "Cỡ chữ",
		["loop"] = "Lặp liên tục",
		["choices"] = "Các lựa chọn",
		["resultVariable"] = "Biến kết quả",
		["sourceX"] = "Điểm bắt đầu X",
		["sourceY"] = "Điểm bắt đầu Y",
		["destinationX"] = "Điểm thả X",
		["destinationY"] = "Điểm thả Y",
		["durationMs"] = "Thời gian kéo (ms)",
		["option"] = "Lựa chọn",
		["state"] = "Trạng thái",
		["cell"] = "Ô Excel",
		["values"] = "Các giá trị",
		["delimiter"] = "Dấu phân cách",
		["includeHeader"] = "Ghi tiêu đề cột",
		["tryJob"] = "Job Try",
		["catchJob"] = "Job Catch",
		["finallyJob"] = "Job Finally",
		["errorVariable"] = "Biến nội dung lỗi",
		["failedStepVariable"] = "Biến step lỗi",
		["successVariable"] = "Biến kết quả Try",
		["triggerKey"] = "Tên biến trigger",
		["defaultValue"] = "Giá trị mặc định",
		["delayMs"] = "Delay trước paste (ms)",
		["tableFormat"] = "Định dạng bảng",
		["fontName"] = "Font chữ",
		["autoPaste"] = "Tự động dán (Ctrl+V)",
		["macroName"] = "Tên Macro",
		["MacroName"] = "Tên Macro",
		["imageFoundAction"] = "Khi tìm thấy ảnh",
		["jumpToStepOnFound"] = "Bước nhảy đến (khi tìm thấy)",
		["imageNotFoundAction"] = "Khi không thấy ảnh",
		["jumpToStep"] = "Bước nhảy đến (khi không thấy)"
	};

	private static readonly Dictionary<string, string> KoreanLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["_timeout"] = "최대 시간(ms)",
		["_retryCount"] = "재시도 횟수",
		["_delayAfterMs"] = "실행 후 지연(ms)",
		["_continueOnError"] = "오류 시 계속",
		["x"] = "X 좌표",
		["y"] = "Y 좌표",
		["clickType"] = "클릭 유형",
		["waitBeforeMs"] = "클릭 전 지연(ms)",
		["delta"] = "스크롤 양",
		["direction"] = "스크롤 방향",
		["text"] = "입력 텍스트",
		["clearFirst"] = "입력 전 삭제",
		["pressEnter"] = "입력 후 Enter",
		["typingDelay"] = "입력 지연(ms)",
		["typingDelayMs"] = "문자 간 지연(ms)",
		["key"] = "키 이름",
		["modifiers"] = "보조 키",
		["path"] = "경로",
		["arguments"] = "인수",
		["windowTitle"] = "창 제목",
		["waitAfterMs"] = "실행 후 지연(ms)",
		["provider"] = "데이터베이스 공급자",
		["connectionString"] = "연결 문자열",
		["userName"] = "사용자 이름",
		["password"] = "암호",
		["databaseName"] = "데이터베이스 이름",
		["tableName"] = "테이블 이름",
		["sqlCommand"] = "SQL 명령",
		["resultMode"] = "결과 유형",
		["selectedColumns"] = "선택한 열",
		["columnName"] = "열 이름",
		["columnValueMode"] = "값 가져오기 방식",
		["tableTitle"] = "결과 테이블 이름",
		["outputPath"] = "출력 경로",
		["outputVariable"] = "결과 변수",
		["exportToFile"] = "파일로 내보내기",
		["fileFormat"] = "파일 형식",
		["fileVariable"] = "파일 경로 변수",
		["imageData"] = "템플릿 이미지",
		["threshold"] = "일치 임계값",
		["pollingMs"] = "검사 주기(ms)",
		["foundVariable"] = "검색 결과 변수",
		["outputVarX"] = "X 저장 변수",
		["outputVarY"] = "Y 저장 변수",
		["offsetX"] = "X 오프셋",
		["offsetY"] = "Y 오프셋",
		["condition"] = "조건",
		["variableName"] = "변수 이름",
		["value"] = "값",
		["iterationVariable"] = "반복 변수",
		["count"] = "반복 횟수",
		["loopType"] = "반복 유형",
		["message"] = "내용",
		["level"] = "로그 수준",
		["filePath"] = "파일 경로",
		["content"] = "기록할 내용",
		["encoding"] = "인코딩",
		["sheetName"] = "시트 이름",
		["hasHeader"] = "첫 행을 헤더로 사용",
		["range"] = "데이터 범위",
		["selector"] = "셀렉터",
		["selectorType"] = "셀렉터 유형",
		["url"] = "URL",
		["method"] = "메서드",
		["authType"] = "인증 유형",
		["authValue"] = "인증 값",
		["authHeader"] = "인증 헤더",
		["contentType"] = "Content-Type",
		["headers"] = "헤더",
		["body"] = "본문",
		["outputBody"] = "본문 저장 변수",
		["outputStatus"] = "상태 저장 변수",
		["responseJsonPath"] = "응답 JSON 경로",
		["jsonPathOutput"] = "JSON 결과 변수",
		["timeoutMs"] = "시간 초과(ms)",
		["command"] = "명령",
		["workingDirectory"] = "작업 폴더",
		["waitForExit"] = "앱 종료 대기",
		["code"] = "코드",
		["milliseconds"] = "대기 시간(ms)",
		["pollingInterval"] = "검사 주기(ms)",
		["savePath"] = "저장 경로",
		["automationId"] = "AutomationId",
		["elementName"] = "요소 이름",
		["controlType"] = "ControlType",
		["className"] = "ClassName",
		["logFolder"] = "로그 폴더",
		["logFileName"] = "로그 파일 이름",
		["logFormat"] = "로그 형식",
		["tableMode"] = "표로 내보내기",
		["appendMode"] = "끝에 추가",
		["browserType"] = "브라우저 유형",
		["headless"] = "숨김 실행",
		["attribute"] = "속성 이름",
		["script"] = "JavaScript",
		["index"] = "인덱스",
		["to"] = "받는 사람",
		["subject"] = "제목",
		["attachments"] = "첨부 파일",
		["title"] = "제목",
		["theme"] = "테마",
		["showCloseButton"] = "닫기 버튼 표시",
		["durationSeconds"] = "자동 닫기(초)",
		["scrollMode"] = "스크롤 방식",
		["scrollSpeed"] = "스크롤 속도",
		["scrollLoop"] = "내용 반복",
		["speed"] = "속도",
		["fontSize"] = "글꼴 크기",
		["loop"] = "계속 반복",
		["choices"] = "선택 항목",
		["resultVariable"] = "결과 변수",
		["sourceX"] = "시작 X",
		["sourceY"] = "시작 Y",
		["destinationX"] = "놓기 X",
		["destinationY"] = "놓기 Y",
		["durationMs"] = "드래그 시간(ms)",
		["option"] = "선택 옵션",
		["state"] = "상태",
		["cell"] = "Excel 셀",
		["values"] = "값 목록",
		["delimiter"] = "구분 기호",
		["includeHeader"] = "열 헤더 기록",
		["tryJob"] = "Try Job",
		["catchJob"] = "Catch Job",
		["finallyJob"] = "Finally Job",
		["errorVariable"] = "오류 변수",
		["failedStepVariable"] = "실패 단계 변수",
		["successVariable"] = "Try 결과 변수",
		["triggerKey"] = "트리거 변수 이름",
		["defaultValue"] = "기본값",
		["delayMs"] = "붙여넣기 전 지연(ms)",
		["tableFormat"] = "표 형식",
		["fontName"] = "글꼴",
		["autoPaste"] = "창에 자동 붙여넣기 (Ctrl+V)",
		["macroName"] = "매크로 이름",
		["MacroName"] = "매크로 이름",
		["imageFoundAction"] = "이미지 발견 시 동작",
		["jumpToStepOnFound"] = "이동할 스텝 번호 (발견 시)",
		["imageNotFoundAction"] = "이미지 미발견 시 동작",
		["jumpToStep"] = "이동할 스텝 번호 (미발견 시)"
	};

	private static readonly Dictionary<string, string> KoreanDescriptions;

	private static readonly Dictionary<string, (string Vi, string En, string Ko)> ActionLabels;

	private static readonly Dictionary<string, (string En, string Ko)> ActionDescriptions;

	private static readonly Dictionary<string, (string En, string Ko)> HelpPhraseTranslations;

	private static readonly Dictionary<string, (string En, string Ko)> HelpWordTranslations;

	public static string Label(string key, string original, AppLanguage language)
	{
		if (language == AppLanguage.Vi && VietnameseLabels.TryGetValue(key, out string value))
		{
			return value;
		}
		if (language == AppLanguage.Ko && KoreanLabels.TryGetValue(key, out string value2))
		{
			return value2;
		}
		return original;
	}

	public static string Description(string key, string vietnamese, string? english, AppLanguage language)
	{
		switch (language)
		{
		case AppLanguage.Ko:
		{
			if (KoreanDescriptions.TryGetValue(key, out string value))
			{
				return value;
			}
			string value2;
			return (KoreanLabels.TryGetValue(key, out value2) ? value2 : key) + " 값을 설정합니다. 작업 실행 시 이 값이 사용됩니다.";
		}
		case AppLanguage.En:
			if (string.IsNullOrWhiteSpace(english))
			{
				return "Configure the " + key + " value used by this action.";
			}
			return english;
		default:
			return vietnamese;
		}
	}

	public static string ActionLabel(StepType stepType, string original, AppLanguage language)
	{
		string key = StripOrdinal(original);
		if (!ActionLabels.TryGetValue(key, out (string, string, string) value))
		{
			return original;
		}
		return language switch
		{
			AppLanguage.En => value.Item2, 
			AppLanguage.Ko => value.Item3, 
			_ => value.Item1, 
		};
	}

	public static string ActionDescription(string actionLabel, string vietnamese, AppLanguage language)
	{
		if (language == AppLanguage.Vi)
		{
			return vietnamese;
		}
		string text = StripOrdinal(actionLabel);
		if (ActionDescriptions.TryGetValue(text, out (string, string) value))
		{
			if (language != AppLanguage.En)
			{
				return value.Item2;
			}
			return value.Item1;
		}
		(string, string, string) value2;
		string text2 = ((!ActionLabels.TryGetValue(text, out value2)) ? text : ((language == AppLanguage.En) ? value2.Item2 : value2.Item3));
		if (language != AppLanguage.En)
		{
			return text2 + " 작업을 실행합니다. Properties 패널에서 매개변수를 설정하세요.";
		}
		return "Runs the " + text2 + " action. Configure its parameters in the Properties panel.";
	}

	private static string StripOrdinal(string value)
	{
		string text = value.Trim();
		int num = text.IndexOf('.');
		if (num < 0 || !int.TryParse(text.Substring(0, num), out var _))
		{
			return text;
		}
		return text.Substring(num + 1).Trim();
	}

	public static string GroupLabel(string groupName, AppLanguage language)
	{
		(string, string, string) tuple;
		if (groupName.StartsWith("\ud83d\uddb1", StringComparison.Ordinal))
		{
			tuple = ("\ud83d\uddb1 Chuột & Click", "\ud83d\uddb1 Mouse & Click", "\ud83d\uddb1 마우스 및 클릭");
		}
		else if (groupName.StartsWith("⌨", StringComparison.Ordinal))
		{
			tuple = ("⌨ Bàn phím", "⌨ Keyboard", "⌨ 키보드");
		}
		else if (groupName.StartsWith("\ud83e\ude9f", StringComparison.Ordinal))
		{
			tuple = ("\ud83e\ude9f Cửa sổ & Ứng dụng", "\ud83e\ude9f Window & App", "\ud83e\ude9f 창 및 앱");
		}
		else if (groupName.StartsWith("\ud83d\uddbc", StringComparison.Ordinal))
		{
			tuple = ("\ud83d\uddbc Màn hình & Vision", "\ud83d\uddbc Screen & Vision", "\ud83d\uddbc 화면 및 Vision");
		}
		else if (groupName.StartsWith("⚙", StringComparison.Ordinal))
		{
			tuple = ("⚙ Logic & Điều khiển", "⚙ Logic & Control", "⚙ 로직 및 제어");
		}
		else if (groupName.StartsWith("\ud83d\udcc4", StringComparison.Ordinal))
		{
			tuple = ("\ud83d\udcc4 Dữ liệu & File", "\ud83d\udcc4 Data & File", "\ud83d\udcc4 데이터 및 파일");
		}
		else if (groupName.StartsWith("\ud83d\udcc1", StringComparison.Ordinal))
		{
			tuple = ("\ud83d\udcc1 File & Thư mục", "\ud83d\udcc1 File & Folder", "\ud83d\udcc1 파일 및 폴더");
		}
		else
		{
			string text = groupName;
			tuple = ((text.StartsWith("⚡") && text.Contains("HTTP", StringComparison.OrdinalIgnoreCase)) ? ("⚡ HTTP / API", "⚡ HTTP / API", "⚡ HTTP / API") : (groupName.StartsWith("\ud83d\udcbb", StringComparison.Ordinal) ? ("\ud83d\udcbb Script", "\ud83d\udcbb Script", "\ud83d\udcbb 스크립트") : (groupName.StartsWith("\ud83c\udf10", StringComparison.Ordinal) ? ("\ud83c\udf10 Browser", "\ud83c\udf10 Browser", "\ud83c\udf10 브라우저") : ((!groupName.StartsWith("⚡", StringComparison.Ordinal)) ? (groupName, groupName, groupName) : ("⚡ Trigger & Khác", "⚡ Trigger & Misc", "⚡ 트리거 및 기타")))));
		}
		(string, string, string) tuple2 = tuple;
		return language switch
		{
			AppLanguage.En => tuple2.Item2, 
			AppLanguage.Ko => tuple2.Item3, 
			_ => tuple2.Item1, 
		};
	}

	public static string TranslateHelpText(string source, AppLanguage language)
	{
		if (language == AppLanguage.Vi || string.IsNullOrWhiteSpace(source))
		{
			return source;
		}
		string text = source;
		foreach (KeyValuePair<string, (string, string)> helpPhraseTranslation in HelpPhraseTranslations)
		{
			text = text.Replace(helpPhraseTranslation.Key, (language == AppLanguage.En) ? helpPhraseTranslation.Value.Item1 : helpPhraseTranslation.Value.Item2, StringComparison.Ordinal);
		}
		foreach (KeyValuePair<string, (string, string)> helpWordTranslation in HelpWordTranslations)
		{
			text = text.Replace(helpWordTranslation.Key, (language == AppLanguage.En) ? helpWordTranslation.Value.Item1 : helpWordTranslation.Value.Item2, StringComparison.Ordinal);
		}
		return text;
	}

	static HelpLocalization()
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		dictionary["macroName"] = "Excel 파일에서 실행할 VBA 매크로(Sub 또는 Function) 이름입니다. VBA에 선언된 정확한 이름을 입력하세요 (예: RP_ROOM_SEV).";
		dictionary["MacroName"] = "Excel 파일에서 실행할 VBA 매크로(Sub hoặc Function) 이름입니다. VBA에 선언된 정확한 이름을 입력하세요 (예: RP_ROOM_SEV).";
		dictionary["arguments"] = "매크로 또는 프로그램에 전달할 인수입니다. 매개변수가 없는 일반 Sub(예: Sub MyMacro())의 경우 이 필드를 완전히 비워 두세요.";
		dictionary["outputPidVariable"] = "실행 후 Process ID(PID) 및 창 식별자를 저장할 변수 이름입니다. 기본값은 appPid입니다. Close App에서 {{appPid}}로 이 앱만 닫을 수 있습니다.";
		dictionary["ProcessName"] = "종료할 프로세스 이름입니다 (.exe 제외, 예: chrome, excel, notepad, POWERPNT).";
		dictionary["ProcessId"] = "프로세스 ID(PID) 또는 변수(예: {{appPid}}, {{ppt1}} 또는 ppt1)입니다. 다른 파일을 종료하지 않고 해당 창만 부드럽게 닫습니다 (WM_CLOSE).";
		dictionary["WindowTitle"] = "닫을 창 제목 또는 파일 이름(선택 사항)입니다. 여러 파일이 하나의 PID를 공유하는 경우(예: 2개의 PPT 파일) 이 파일만 정확히 닫는 데 사용됩니다.";
		dictionary["ForceKill"] = "프로세스 전체를 강제 종료하려면 활성화하세요. 기본값은 X 버튼처럼 정상 종료하는 false입니다.";
		dictionary["KillProcessTree"] = "하위 프로세스를 포함한 전체 프로세스 트리를 종료하려면 활성화하세요.";
		dictionary["Timeout"] = "프로세스가 종료될 때까지 대기할 최대 시간(밀리초)입니다.";
		dictionary["imageFoundAction"] = "이미지가 발견되거나 조건이 충족되었을 때의 동작을 설정합니다 (Continue, Jump, Stop).";
		dictionary["jumpToStepOnFound"] = "이미지가 발견되었을 때 이동할 대상 스텝 번호(Step Number)를 설정합니다.";
		dictionary["imageNotFoundAction"] = "이미지가 발견되지 않거나 타임아웃이 발생했을 때의 동작을 설정합니다 (Fail, Continue, Jump, Stop).";
		dictionary["jumpToStep"] = "이미지가 발견되지 않았을 때 이동할 대상 스텝 번호(Step Number)를 설정합니다.";
		dictionary["_timeout"] = "단계가 완료될 때까지 허용되는 최대 시간입니다. 시간이 지나면 실패합니다.";
		dictionary["_retryCount"] = "단계 실패 시 자동으로 다시 시도하는 횟수입니다.";
		dictionary["_delayAfterMs"] = "단계가 끝난 뒤 다음 단계로 이동하기 전에 기다리는 시간입니다.";
		dictionary["_continueOnError"] = "이 단계가 실패해도 다음 단계로 계속 진행합니다.";
		dictionary["x"] = "화면 왼쪽에서부터의 X 픽셀 좌표입니다. 이전 단계의 변수를 사용할 수 있습니다.";
		dictionary["y"] = "화면 위쪽에서부터의 Y 픽셀 좌표입니다. 이전 단계의 변수를 사용할 수 있습니다.";
		dictionary["clickType"] = "Left, Right 또는 Double 클릭 방식을 선택합니다.";
		dictionary["delta"] = "마우스 휠 스크롤 양입니다. 양수는 위쪽, 음수는 아래쪽입니다.";
		dictionary["direction"] = "스크롤 방향을 세로 또는 가로로 선택합니다.";
		dictionary["text"] = "입력할 텍스트입니다. {{변수}}를 포함할 수 있으며 Unicode 문자를 지원합니다.";
		dictionary["clearFirst"] = "입력하기 전에 대상 필드의 기존 내용을 모두 삭제합니다.";
		dictionary["pressEnter"] = "텍스트 입력이 끝난 뒤 Enter 키를 자동으로 누릅니다.";
		dictionary["typingDelay"] = "각 문자를 입력하는 사이의 지연 시간(밀리초)입니다.";
		dictionary["key"] = "누를 Windows 키 이름입니다. Enter, Tab, F5, 방향키 등을 사용할 수 있습니다.";
		dictionary["modifiers"] = "주 키와 함께 누를 Ctrl, Alt, Shift 등의 보조 키입니다.";
		dictionary["path"] = "실행할 EXE, BAT, CMD 파일의 전체 경로 또는 명령 이름입니다.";
		dictionary["arguments"] = "프로그램을 시작할 때 전달할 명령줄 인수입니다.";
		dictionary["windowTitle"] = "찾을 창 제목입니다. 일부 제목만 입력해도 됩니다.";
		dictionary["waitAfterMs"] = "창이 나타난 뒤 UI가 로드될 때까지 추가로 기다리는 시간입니다.";
		dictionary["connectionString"] = "데이터베이스 서버와 연결 옵션입니다. 사용자와 암호는 별도 필드에 입력합니다.";
		dictionary["sqlCommand"] = "실행할 SQL 명령입니다. 변수와 테이블 토큰을 사용할 수 있습니다.";
		dictionary["outputVariable"] = "결과를 저장할 변수 이름입니다. 다음 단계에서 {{변수}}로 사용합니다.";
		dictionary["exportToFile"] = "인식 결과를 파일로 저장할지 선택합니다.";
		dictionary["fileFormat"] = "결과 파일의 형식입니다. 예: xlsx, txt, png.";
		dictionary["threshold"] = "이미지 일치 허용 수준입니다. 값이 높을수록 정확하지만 변화에 민감합니다.";
		dictionary["pollingMs"] = "대상 상태를 확인하는 간격(밀리초)입니다.";
		dictionary["foundVariable"] = "대상을 찾았는지 true 또는 false로 저장할 변수입니다.";
		dictionary["condition"] = "true 또는 false를 반환하는 조건식입니다. 변수와 비교 연산자를 사용할 수 있습니다 (예: {{imageFound}} == 'true', {{dtHour}} >= 8 && {{dtHour}} < 17, {{dtTime}} >= '08:00:00').";
		dictionary["expression"] = "Switch 또는 Math에서 평가할 표현식 또는 변수입니다 (예: {{imageFound}}, {{dtHour}}, {{dtIsWeekend}}).";
		dictionary["caseValue"] = "Switch 표현식과 일치시킬 값입니다 (대소문자 구분 없음). 예: true, false, 8, 12, SUCCESS.";
		dictionary["variableName"] = "읽거나 쓸 변수의 이름입니다.";
		dictionary["value"] = "변수 또는 셀에 입력할 값입니다. 다른 변수를 사용할 수 있습니다.";
		dictionary["iterationVariable"] = "현재 반복 번호를 저장하는 변수입니다.";
		dictionary["count"] = "Count 모드에서 반복할 횟수입니다.";
		dictionary["loopType"] = "고정 횟수 또는 조건 기반 반복 방식을 선택합니다.";
		dictionary["message"] = "로그 또는 팝업에 표시할 내용입니다. 변수를 사용할 수 있습니다.";
		dictionary["filePath"] = "읽거나 쓸 파일의 경로입니다.";
		dictionary["content"] = "파일에 기록할 텍스트입니다. 변수를 사용할 수 있습니다.";
		dictionary["encoding"] = "파일 문자 인코딩입니다. Unicode에는 UTF-8을 권장합니다.";
		dictionary["sheetName"] = "읽거나 쓸 Excel 시트 이름입니다. 비워 두면 첫 번째 시트를 사용합니다.";
		dictionary["hasHeader"] = "선택하면 첫 번째 행을 열 제목으로 사용합니다.";
		dictionary["range"] = "읽을 Excel 셀 범위입니다. 비워 두면 사용 가능한 전체 범위를 읽습니다.";
		dictionary["selector"] = "웹 페이지에서 대상 요소를 찾는 CSS, XPath 또는 Text selector입니다.";
		dictionary["selectorType"] = "요소를 찾는 selector 방식을 선택합니다.";
		dictionary["url"] = "열거나 이동할 웹 주소입니다.";
		dictionary["method"] = "HTTP 요청에 사용할 메서드입니다.";
		dictionary["headers"] = "HTTP 요청 헤더입니다.";
		dictionary["body"] = "HTTP 요청 본문입니다. JSON 또는 변수를 사용할 수 있습니다.";
		dictionary["timeoutMs"] = "작업이 실패하기 전까지 기다리는 최대 시간입니다.";
		dictionary["command"] = "장치 또는 PLC에 보낼 명령입니다.";
		dictionary["workingDirectory"] = "프로그램이 실행될 작업 폴더입니다.";
		dictionary["waitForExit"] = "프로그램이 종료될 때까지 기다릴지 선택합니다.";
		dictionary["code"] = "실행할 JavaScript 또는 스크립트 코드입니다.";
		dictionary["milliseconds"] = "대기할 시간(밀리초)입니다.";
		dictionary["automationId"] = "UI Automation으로 찾을 요소 ID입니다.";
		dictionary["elementName"] = "UI 요소의 이름 또는 일부 이름입니다.";
		dictionary["controlType"] = "UI 요소의 컨트롤 유형입니다.";
		dictionary["className"] = "UI 요소의 클래스 이름입니다.";
		dictionary["logFolder"] = "로그 파일을 저장할 폴더입니다.";
		dictionary["logFileName"] = "로그 파일 이름입니다.";
		dictionary["logFormat"] = "로그 파일 형식입니다.";
		dictionary["tableMode"] = "내용을 표 형식으로 해석할지 선택합니다.";
		dictionary["appendMode"] = "기존 파일 끝에 내용을 추가할지 선택합니다.";
		dictionary["browserType"] = "사용할 브라우저 종류입니다.";
		dictionary["headless"] = "브라우저를 화면에 표시하지 않고 실행합니다.";
		dictionary["attribute"] = "읽을 웹 요소 속성 이름입니다.";
		dictionary["script"] = "웹 페이지에서 실행할 JavaScript입니다.";
		dictionary["index"] = "목록 또는 탭에서 사용할 순번입니다.";
		dictionary["subject"] = "이메일 또는 팝업 제목입니다.";
		dictionary["attachments"] = "이메일에 첨부할 파일 목록입니다.";
		dictionary["title"] = "팝업 또는 표의 제목입니다.";
		dictionary["theme"] = "팝업의 색상 테마입니다.";
		dictionary["showCloseButton"] = "팝업 오른쪽 위에 닫기 버튼을 표시합니다.";
		dictionary["durationSeconds"] = "팝업이 자동으로 닫히기 전까지의 시간(초)입니다.";
		dictionary["scrollMode"] = "팝업 내용을 고정 또는 가로/세로 스크롤로 표시합니다.";
		dictionary["scrollSpeed"] = "스크롤 애니메이션 속도입니다.";
		dictionary["scrollLoop"] = "스크롤 내용을 계속 반복합니다.";
		dictionary["speed"] = "텍스트 또는 애니메이션 속도입니다.";
		dictionary["fontSize"] = "표시할 글꼴 크기입니다.";
		dictionary["loop"] = "내용을 반복 실행합니다.";
		dictionary["choices"] = "팝업 버튼 선택 항목을 |로 구분해 입력합니다.";
		dictionary["sourceX"] = "드래그 시작점의 X 좌표입니다.";
		dictionary["sourceY"] = "드래그 시작점의 Y 좌표입니다.";
		dictionary["destinationX"] = "드래그 종료점의 X 좌표입니다.";
		dictionary["destinationY"] = "드래그 종료점의 Y 좌표입니다.";
		dictionary["durationMs"] = "시작점에서 종료점까지 이동하는 시간입니다.";
		dictionary["option"] = "ComboBox에서 선택할 항목의 표시 이름입니다.";
		dictionary["state"] = "컨트롤에 설정할 Checked, Unchecked 또는 Toggle 상태입니다.";
		dictionary["cell"] = "Excel 셀 주소입니다. 예: A1, C5.";
		dictionary["values"] = "새 행에 기록할 값 목록입니다.";
		dictionary["delimiter"] = "열 또는 값 사이를 구분하는 문자입니다.";
		dictionary["includeHeader"] = "출력 파일 첫 행에 열 제목을 기록합니다.";
		dictionary["tryJob"] = "Try 블록에서 실행할 Job 이름입니다.";
		dictionary["catchJob"] = "Try가 실패했을 때 실행할 Job 이름입니다.";
		dictionary["finallyJob"] = "성공과 실패에 관계없이 마지막에 실행할 Job 이름입니다.";
		dictionary["errorVariable"] = "오류 내용을 저장할 변수입니다.";
		dictionary["failedStepVariable"] = "실패한 단계 이름을 저장할 변수입니다.";
		dictionary["successVariable"] = "Try 성공 여부를 저장할 Boolean 변수입니다.";
		dictionary["triggerKey"] = "Trigger JSON에서 읽을 변수 이름입니다.";
		dictionary["defaultValue"] = "Trigger 변수가 없을 때 사용할 기본값입니다.";
		dictionary["delayMs"] = "붙여넣기 전에 기다리는 시간입니다.";
		dictionary["tableFormat"] = "표 데이터를 붙여넣을 때 사용할 표시 형식입니다.";
		dictionary["fontName"] = "표시 또는 붙여넣기에 사용할 글꼴입니다.";
		KoreanDescriptions = dictionary;
		ActionLabels = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase)
		{
			["Click"] = ("Click chuột", "Click", "클릭"),
			["Click continues"] = ("Click liên tục", "Click continuously", "연속 클릭"),
			["Double Click"] = ("Double Click", "Double Click", "더블 클릭"),
			["Right Click"] = ("Click chuột phải", "Right Click", "마우스 우클릭"),
			["Mouse Move"] = ("Di chuyển chuột", "Mouse Move", "마우스 이동"),
			["Mouse Scroll"] = ("Cuộn chuột", "Mouse Scroll", "마우스 스크롤"),
			["Drag & Drop"] = ("Kéo và thả", "Drag & Drop", "드래그 앤 드롭"),
			["Type Text"] = ("Nhập văn bản", "Type Text", "텍스트 입력"),
			["Key Press"] = ("Nhấn phím", "Key Press", "키 누르기"),
			["Hotkey"] = ("Phím tắt", "Hotkey", "단축키"),
			["Open App"] = ("Mở ứng dụng", "Open App", "앱 열기"),
			["Focus Window"] = ("Focus cửa sổ", "Focus Window", "창 포커스"),
			["Close Window"] = ("Đóng cửa sổ", "Close Window", "창 닫기"),
			["Minimize Window"] = ("Thu nhỏ cửa sổ", "Minimize Window", "창 최소화"),
			["Maximize Window"] = ("Phóng to cửa sổ", "Maximize Window", "창 최대화"),
			["Delay"] = ("Chờ", "Delay", "대기"),
			["Screenshot"] = ("Chụp màn hình", "Screenshot", "화면 캡처"),
			["Record Screen Video"] = ("Quay video màn hình", "Record Screen Video", "화면 녹화"),
			["Image Click"] = ("Click theo ảnh", "Image Click", "이미지 클릭"),
			["Wait For Image"] = ("Chờ ảnh", "Wait For Image", "이미지 대기"),
			["Find Element"] = ("Tìm phần tử", "Find Element", "요소 찾기"),
			["Get UI Value"] = ("Đọc giá trị UI", "Get UI Value", "UI 값 가져오기"),
			["Set UI Value"] = ("Đặt giá trị UI", "Set UI Value", "UI 값 설정"),
			["Select UI Option"] = ("Chọn mục UI", "Select UI Option", "UI 옵션 선택"),
			["Set UI Checked"] = ("Đặt trạng thái UI", "Set UI Checked", "UI 선택 상태 설정"),
			["GetData"] = ("GetData", "GetData", "데이터 가져오기"),
			["Read Barcode / QR Code"] = ("Đọc Barcode / QR Code", "Read Barcode / QR Code", "바코드 / QR 코드 읽기"),
			["If"] = ("Điều kiện If", "If", "조건 If"),
			["Else"] = ("Nhánh Else", "Else", "Else 분기"),
			["End If"] = ("Kết thúc If", "End If", "If 종료"),
			["Loop"] = ("Vòng lặp", "Loop", "루프"),
			["Monitor Until"] = ("Theo dõi đến khi đạt điều kiện", "Monitor Until", "조건까지 모니터링"),
			["End Loop"] = ("Kết thúc vòng lặp", "End Loop", "루프 종료"),
			["Break (exit Loop)"] = ("Thoát vòng lặp", "Break (exit Loop)", "루프 중단"),
			["Wait Until"] = ("Chờ điều kiện", "Wait Until", "조건 대기"),
			["Set Variable"] = ("Đặt biến", "Set Variable", "변수 설정"),
			["Get Variable"] = ("Đọc biến", "Get Variable", "변수 읽기"),
			["Date Time"] = ("Ngày giờ", "Date Time", "날짜/시간"),
			["Math"] = ("Tính toán", "Math", "계산"),
			["Text"] = ("Văn bản", "Text", "텍스트"),
			["Log Message"] = ("Ghi log", "Log Message", "로그 메시지"),
			["Comment"] = ("Chú thích", "Comment", "주석"),
			["Read File"] = ("Đọc file", "Read File", "파일 읽기"),
			["Write File"] = ("Ghi file", "Write File", "파일 쓰기"),
			["Append File"] = ("Thêm vào file", "Append File", "파일 추가"),
			["Read Excel"] = ("Đọc Excel", "Read Excel", "Excel 읽기"),
			["Write Excel"] = ("Ghi Excel", "Write Excel", "Excel 쓰기"),
			["Append Excel Row"] = ("Thêm dòng Excel", "Append Excel Row", "Excel 행 추가"),
			["Execute Macro"] = ("Chạy Macro Excel", "Execute Macro", "Excel 매크로 실행"),
			["Read CSV"] = ("Đọc CSV", "Read CSV", "CSV 읽기"),
			["Write CSV"] = ("Ghi CSV", "Write CSV", "CSV 쓰기"),
			["Database Query"] = ("Truy vấn cơ sở dữ liệu", "Database Query", "데이터베이스 쿼리"),
			["Serial / COM Port"] = ("Cổng Serial / COM", "Serial / COM Port", "시리얼 / COM 포트"),
			["TCP/IP Communication"] = ("Giao tiếp TCP/IP", "TCP/IP Communication", "TCP/IP 통신"),
			["PLC Panasonic (MEWTOCOL)"] = ("PLC Panasonic (MEWTOCOL)", "PLC Panasonic (MEWTOCOL)", "Panasonic PLC (MEWTOCOL)"),
			["Set Clipboard"] = ("Ghi clipboard", "Set Clipboard", "클립보드 설정"),
			["Get Clipboard"] = ("Đọc clipboard", "Get Clipboard", "클립보드 읽기"),
			["Send Email"] = ("Gửi email", "Send Email", "이메일 보내기"),
			["Delete File"] = ("Xóa file", "Delete File", "파일 삭제"),
			["Copy File"] = ("Sao chép file", "Copy File", "파일 복사"),
			["Move / Rename File"] = ("Di chuyển / Đổi tên file", "Move / Rename File", "파일 이동 / 이름 변경"),
			["Create Folder"] = ("Tạo thư mục", "Create Folder", "폴더 만들기"),
			["Delete Folder"] = ("Xóa thư mục", "Delete Folder", "폴더 삭제"),
			["List Files"] = ("Liệt kê file", "List Files", "파일 목록"),
			["File Exists?"] = ("File tồn tại?", "File Exists?", "파일 존재 여부"),
			["Folder Exists?"] = ("Thư mục tồn tại?", "Folder Exists?", "폴더 존재 여부"),
			["Get File Info"] = ("Thông tin file", "Get File Info", "파일 정보"),
			["HTTP Request"] = ("Gọi HTTP", "HTTP Request", "HTTP 요청"),
			["Parse API Response"] = ("Lọc kết quả API", "Parse API Response", "API 응답 분석"),
			["Run Command"] = ("Chạy lệnh", "Run Command", "명령 실행"),
			["Run Script (C#)"] = ("Chạy Script (C#)", "Run Script (C#)", "스크립트 실행(C#)"),
			["Call Job"] = ("Gọi Job", "Call Job", "Job 호출"),
			["Open Edge"] = ("Mở Edge", "Open Edge", "Edge 열기"),
			["Minimize Edge"] = ("Thu nhỏ Edge", "Minimize Edge", "Edge 최소화"),
			["Switch"] = ("Switch Case", "Switch", "스위치"),
			["Case"] = ("Trường hợp Case", "Case", "케이스"),
			["Default"] = ("Mặc định Default", "Default", "기본값"),
			["End Switch"] = ("Kết thúc Switch", "End Switch", "스위치 종료"),
			["Get Trigger Content"] = ("Đọc nội dung trigger", "Get Trigger Content", "트리거 내용 읽기"),
			["Paste To Window"] = ("Paste vào cửa sổ", "Paste To Window", "창에 붙여넣기"),
			["Show Popup"] = ("Hiện popup", "Show Popup", "팝업 표시"),
			["Scrolling Text Popup"] = ("Popup chạy chữ", "Scrolling Text Popup", "스크롤 텍스트 팝업"),
			["Wait UI Element Disappear"] = ("Chờ UI biến mất", "Wait UI Element Disappear", "UI 요소 사라짐 대기")
		};
		ActionDescriptions = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
		{
			["Click"] = ("Clicks at a screen coordinate or UI element.", "화면 좌표 또는 UI 요소를 클릭합니다."),
			["Click continues"] = ("Repeats clicks using the recorded target and timing.", "기록된 대상과 간격으로 클릭을 반복합니다."),
			["Double Click"] = ("Double-clicks the selected target.", "선택한 대상을 두 번 클릭합니다."),
			["Right Click"] = ("Opens the context menu on the selected target.", "선택한 대상의 컨텍스트 메뉴를 엽니다."),
			["Mouse Move"] = ("Moves the pointer without clicking.", "클릭하지 않고 포인터를 이동합니다."),
			["Mouse Scroll"] = ("Scrolls at the recorded pointer position.", "기록된 포인터 위치에서 스크롤합니다."),
			["Drag & Drop"] = ("Drags from the source point to the destination point.", "시작점에서 끝점까지 드래그합니다."),
			["Type Text"] = ("Types text into the focused control, including variables and Unicode.", "포커스된 컨트롤에 변수와 Unicode를 포함한 텍스트를 입력합니다."),
			["Key Press"] = ("Presses one keyboard key.", "키보드 키 하나를 누릅니다."),
			["Hotkey"] = ("Presses a keyboard shortcut.", "키보드 단축키를 누릅니다."),
			["Wait Until"] = ("Waits until a condition is true or the timeout is reached.", "조건이 참이 되거나 제한 시간이 끝날 때까지 기다립니다."),
			["GetData"] = ("Captures text, a table, or an image from the selected region or UI element.", "선택한 영역 또는 UI 요소에서 텍스트, 표 또는 이미지를 가져옵니다."),
			["Read Excel"] = ("Reads a cell or table from an Excel workbook.", "Excel 통합 문서에서 셀 또는 표를 읽습니다."),
			["Write Excel"] = ("Writes values to an Excel workbook.", "Excel 통합 문서에 값을 씁니다."),
			["Execute Macro"] = ("Executes a VBA macro in the currently open Excel workbook.", "현재 열려 있는 Excel 통합 문서에서 VBA 매크로를 실행합니다."),
			["ExecuteMacro"] = ("Executes a VBA macro in the currently open Excel workbook.", "현재 열려 있는 Excel 통합 문서에서 VBA 매크로를 실행합니다."),
			["Show Popup"] = ("Displays text, table data, or an image in a popup.", "텍스트, 표 데이터 또는 이미지를 팝업에 표시합니다."),
			["Get Trigger Content"] = ("Reads trigger content/variables and automatically pastes (Ctrl+V) into target or active window.", "트리거 내용과 변수를 읽고 대상 창 또는 활성 창에 자동 붙여넣기(Ctrl+V)합니다.")
		};
		HelpPhraseTranslations = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
		{
			["Thực thi Macro VBA trong file Excel đang mở ở cửa sổ hiện tại"] = ("Execute VBA Macro in currently active Excel window", "현재 활성 창에 열려 있는 Excel의 VBA 매크로 실행"),
			["Tên Macro trong file Excel đang mở"] = ("Macro name in open Excel file", "열려 있는 Excel 파일의 매크로 이름"),
			["Tổng Quan"] = ("Overview", "개요"),
			["Hướng Dẫn Sử Dụng AutoMake"] = ("AutoMake User Guide", "AutoMake 사용 안내"),
			["Tài liệu đầy đủ về tất cả tính năng, tham số và ví dụ thực tế"] = ("Complete documentation for all features, parameters, and practical examples", "모든 기능, 매개변수 및 실제 예제를 설명합니다"),
			["Tham số"] = ("Parameters", "매개변수"),
			["Mô tả"] = ("Description", "설명"),
			["Kết quả"] = ("Result", "결과"),
			["Ví dụ"] = ("Example", "예시"),
			["Bắt buộc"] = ("Required", "필수"),
			["Không"] = ("No", "아니요"),
			["Có"] = ("Yes", "예"),
			["Tùy chọn"] = ("Optional", "선택 사항"),
			["Tên workflow"] = ("Workflow name", "워크플로 이름"),
			["Đường dẫn"] = ("Path", "경로"),
			["Nội dung"] = ("Content", "내용"),
			["Giá trị"] = ("Value", "값"),
			["CÁC BƯỚC CẦN CHỈNH:"] = ("STEPS TO CONFIGURE:", "구성할 단계:"),
			["KẾT QUẢ SAU KHI CHẠY:"] = ("RESULT AFTER RUNNING:", "실행 후 결과:"),
			["Cách mở template"] = ("How to open a template", "템플릿 여는 방법"),
			["Đã sao chép!"] = ("Copied!", "복사됨!"),
			["Tên biến lưu kết quả text. Dùng {{ocrText}} ở các step tiếp theo"] = ("Variable name to store text result. Use {{ocrText}} in subsequent steps", "텍스트 결과를 저장할 변수 이름입니다. 다음 단계에서 {{ocrText}}를 사용하세요"),
			["Tên template không có đuôi .png — chọn từ dropdown"] = ("Template name without .png extension — select from dropdown", "확장자(.png) 제외한 템플릿 이름 — 드롭다운에서 선택"),
			["Nội dung ghi log. Hỗ trợ {{biến}}"] = ("Log message content. Supports {{variables}}", "로그 기록 내용입니다. {{변수}}를 지원합니다"),
			["Tên file KHÔNG cần đuôi — đuôi tự thêm theo logFormat. Hỗ trợ {{date}}, {{timestamp}}"] = ("File name WITHOUT extension — extension is added automatically per logFormat. Supports {{date}}, {{timestamp}}", "확장자가 필요 없는 파일 이름 — logFormat에 따라 확장자가 자동 추가됩니다. {{date}}, {{timestamp}} 지원"),
			["đọc số/mã thường dùng eng"] = ("for numbers/codes usually use eng", "숫자/코드에는 주로 eng 사용"),
			["đuôi tự thêm → .xlsx"] = ("extension auto-added → .xlsx", "확장자 자동 추가 → .xlsx"),
			["đuôi tự thêm"] = ("extension auto-added", "확장자 자동 추가"),
			["nhận dạng cột từ tab/pipe"] = ("detect columns from tab/pipe", "탭/파이프에서 열 인식"),
			["nhận dạng cột từ tab"] = ("detect columns from tab", "탭에서 열 인식"),
			["nhận dạng cột"] = ("detect columns", "열 인식"),
			["nhận dạng bảng tự động"] = ("automatic table recognition", "표 자동 인식"),
			["nhận dạng bảng"] = ("table recognition", "표 인식"),
			["nhận dạng"] = ("recognize", "인식"),
			["ở các step tiếp theo"] = ("in subsequent steps", "다음 단계에서"),
			["bước tiếp theo"] = ("next step", "다음 단계"),
			["step tiếp theo"] = ("next step", "다음 단계"),
			["Step tiếp"] = ("Next step", "다음 단계"),
			["step tiếp"] = ("next step", "다음 단계"),
			["tiếp theo"] = ("next", "다음"),
			["tiếp"] = ("next", "다음"),
			["mã thường"] = ("regular codes", "일반 코드"),
			["không có đuôi"] = ("without extension", "확장자 없이"),
			["không cần đuôi"] = ("no extension needed", "확장자 불필요"),
			["KHÔNG cần đuôi"] = ("NO extension needed", "확장자 불필요"),
			["cần đuôi"] = ("needs extension", "확장자 필요"),
			["đuôi file"] = ("file extension", "파일 확장자"),
			["đuôi"] = ("extension", "확장자"),
			["Hỗ trợ"] = ("Supports", "지원"),
			["hỗ trợ"] = ("supports", "지원"),
			["Dùng để"] = ("Used to", "사용 용도"),
			["dùng để"] = ("used to", "사용 용도"),
			["Dùng trong step"] = ("Use in step", "단계에서 사용"),
			["Dùng"] = ("Use", "사용"),
			["dùng"] = ("use", "사용"),
			["KHÔNG"] = ("NO", "아니요"),
			["bật Table Mode"] = ("enable Table Mode", "Table Mode 활성화"),
			["chọn vùng chứa số serial"] = ("select area containing serial number", "시리얼 번호 영역 선택"),
			["vùng chứa bảng"] = ("area containing table", "표 포함 영역"),
			["cột phân cách bằng"] = ("columns separated by", "열 구분 기준:"),
			["với header in đậm nền xanh, dữ liệu từng hàng"] = ("with bold header on blue background, row-by-row data", "파란색 굵은 헤더와 행별 데이터"),
			["không throw khi timeout"] = ("do not throw on timeout", "타임아웃 시 오류 무시"),
			["tọa độ X đã click"] = ("clicked X coordinate", "클릭한 X 좌표"),
			["tọa độ Y đã click"] = ("clicked Y coordinate", "클릭한 Y 좌표"),
			["độ khớp"] = ("match confidence", "일치율"),
			["đợi tối đa"] = ("wait up to", "최대 대기")
		};
		HelpWordTranslations = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
		{
			["Kéo thả"] = ("Drag and drop", "끌어서 놓기"),
			["kéo-thả"] = ("drag-and-drop", "끌어서 놓기"),
			["hành động"] = ("action", "작업"),
			["Ví dụ"] = ("Example", "예시"),
			["Mô tả"] = ("Description", "설명"),
			["Bắt buộc"] = ("Required", "필수"),
			["quy trình"] = ("workflow", "워크플로"),
			["bước"] = ("step", "단계"),
			["tham số"] = ("parameter", "매개변수"),
			["cấu hình"] = ("configure", "구성"),
			["cài đặt"] = ("settings", "설정"),
			["chạy"] = ("run", "실행"),
			["chạy ngay"] = ("run now", "즉시 실행"),
			["đọc"] = ("read", "읽기"),
			["ghi"] = ("write", "쓰기"),
			["file"] = ("file", "파일"),
			["thư mục"] = ("folder", "폴더"),
			["dữ liệu"] = ("data", "데이터"),
			["bảng"] = ("table", "표"),
			["văn bản"] = ("text", "텍스트"),
			["hình ảnh"] = ("image", "이미지"),
			["màn hình"] = ("screen", "화면"),
			["chuột"] = ("mouse", "마우스"),
			["bàn phím"] = ("keyboard", "키보드"),
			["cửa sổ"] = ("window", "창"),
			["điều kiện"] = ("condition", "조건"),
			["vòng lặp"] = ("loop", "반복"),
			["biến"] = ("variable", "변수"),
			["giá trị"] = ("value", "값"),
			["nội dung"] = ("content", "내용"),
			["tiêu đề"] = ("title", "제목"),
			["mô tả"] = ("description", "설명"),
			["kết quả"] = ("result", "결과"),
			["ví dụ"] = ("example", "예시"),
			["thực tế"] = ("practical", "실제"),
			["chọn"] = ("select", "선택"),
			["được chọn"] = ("selected", "선택됨"),
			["nhấn"] = ("press", "누르기"),
			["click"] = ("click", "클릭"),
			["nhập"] = ("input", "입력"),
			["tự động"] = ("automatically", "자동으로"),
			["tự động hóa"] = ("automation", "자동화"),
			["theo dõi"] = ("monitor", "모니터링"),
			["chờ"] = ("wait", "대기"),
			["thời gian"] = ("time", "시간"),
			["ngày"] = ("date", "날짜"),
			["giờ"] = ("time", "시간"),
			["dòng"] = ("row", "행"),
			["cột"] = ("column", "열"),
			["ô tính"] = ("cell", "셀"),
			["trang"] = ("page", "페이지"),
			["mở"] = ("open", "열기"),
			["đóng"] = ("close", "닫기"),
			["xóa"] = ("delete", "삭제"),
			["lưu"] = ("save", "저장"),
			["sao chép"] = ("copy", "복사"),
			["paste"] = ("paste", "붙여넣기"),
			["trình duyệt"] = ("browser", "브라우저"),
			["website"] = ("website", "웹사이트"),
			["selector"] = ("selector", "셀렉터"),
			["không bắt buộc"] = ("optional", "선택 사항"),
			["bắt buộc"] = ("required", "필수"),
			["Có"] = ("Yes", "예"),
			["Không"] = ("No", "아니요"),
			["có"] = ("yes", "예"),
			["không"] = ("no", "아니요"),
			["Mặc định"] = ("Default", "기본값"),
			["Lưu ý"] = ("Note", "참고"),
			["Cảnh báo"] = ("Warning", "경고"),
			["để"] = ("to", "위해"),
			["khi"] = ("when", "할 때"),
			["nếu"] = ("if", "경우"),
			["sau"] = ("after", "후"),
			["trước"] = ("before", "전"),
			["với"] = ("with", "와 함께"),
			["từ"] = ("from", "에서"),
			["theo"] = ("according to", "에 따라"),
			["cần"] = ("need", "필요"),
			["dùng"] = ("use", "사용"),
			["hiển thị"] = ("display", "표시"),
			["tạo"] = ("create", "생성"),
			["mỗi"] = ("each", "각"),
			["đầu"] = ("first", "첫"),
			["số"] = ("number", "수"),
			["đơn giản"] = ("simple", "간단한"),
			["thành công"] = ("success", "성공")
		};
	}
}
