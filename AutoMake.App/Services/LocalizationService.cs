using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AutoMake.Abstractions.Models;

namespace AutoMake.App.Services;

public sealed class LocalizationService : INotifyPropertyChanged
{
	private AppLanguage _language = AppLanguage.En;

	private static readonly (string Vi, string En, string Ko)[] UiTexts = new(string, string, string)[320]
	{
		("Gỡ lỗi", "Debug", "디버그"),
		("AI Assistant", "AI Assistant", "AI 어시스턴트"),
		("Thêm thư mục", "Add folder", "폴더 추가"),
		("Chống tắt màn hình", "Keep screen awake", "화면 켜짐 유지"),
		("Bật chống tắt màn hình khi khởi động", "Keep screen awake on startup", "시작 시 화면 켜짐 유지"),
		("Di chuột mỗi (giây)", "Move mouse every (seconds)", "마우스 이동 간격(초)"),
		("COM Port", "COM Port", "COM 포트"),
		("Enable COM Port feature", "Enable COM Port feature", "COM 포트 기능 활성화"),
		("Feature", "Feature", "기능"),
		("Download com0com (put the .zip into Assets/com0com/)", "Download com0com (put the .zip into Assets/com0com/)", "com0com 다운로드(Assets/com0com/에 .zip 넣기)"),
		("Install virtual COM driver (admin)", "Install virtual COM driver (admin)", "가상 COM 드라이버 설치(관리자 권한)"),
		("Refresh pairs (admin)", "Refresh pairs (admin)", "페어 새로 고침(관리자 권한)"),
		("Create pair", "Create pair", "페어 만들기"),
		("Save Settings", "Save Settings", "설정 저장"),
		("Saved!", "Saved!", "저장됨!"),
		("About", "About", "정보"),
		("Pick two COM ports for the new pair (you can also type a name):", "Pick two COM ports for the new pair (you can also type a name):", "새 페어에 사용할 두 COM 포트를 선택하세요(이름을 직접 입력할 수도 있음):"),
		("Parallel / port splitting is not available yet — it mirrors one COM port to several. Tell us the exact use case to enable it.", "Parallel / port splitting is not available yet — it mirrors one COM port to several. Tell us the exact use case to enable it.", "병렬 포트 분할은 아직 지원되지 않습니다. 한 COM 포트를 여러 포트로 복제하는 기능이며, 필요한 사용 사례를 알려주세요."),
		("About", "About", "정보"),
		("Tạo workflow", "Create workflow", "워크플로 생성"),
		("Chạy & Log", "Run & Log", "실행 및 로그"),
		("Tự động hóa", "Automation", "자동화"),
		("Theo dõi job", "Monitor jobs", "작업 모니터링"),
		("Workflow Editor — Tạo & Chỉnh Sửa Quy Trình", "Workflow Editor — Create & Edit Workflows", "워크플로 편집기 — 워크플로 생성 및 편집"),
		("Giao diện 3 cột: Toolbox (trái) | Danh sách bước (giữa) | Properties (phải)", "Three-column layout: Toolbox (left) | Step list (center) | Properties (right)", "3열 화면: Toolbox(왼쪽) | 단계 목록(가운데) | Properties(오른쪽)"),
		("\ud83e\uddf0  Toolbox (trái)", "\ud83e\uddf0  Toolbox (left)", "\ud83e\uddf0  Toolbox(왼쪽)"),
		("Danh sách tất cả action theo nhóm.\nKéo item và thả vào danh sách để thêm step.\nHover để xem tên action.", "All actions grouped by category.\nDrag an item onto the list to add a step.\nHover to see the action name.", "카테고리별 모든 action 목록입니다.\n항목을 목록으로 끌어다 놓아 step을 추가합니다.\n마우스를 올리면 action 이름을 확인할 수 있습니다."),
		("⚙  Properties (phải)", "⚙  Properties (right)", "⚙  Properties(오른쪽)"),
		("Nhấp vào 1 step trong danh sách để xem/chỉnh sửa tham số.\nHỗ trợ {{variableName}} trong hầu hết các trường.", "Click a step in the list to view/edit its parameters.\n{{variableName}} is supported in most fields.", "목록의 step을 클릭하여 parameter를 확인하거나 편집합니다.\n대부분의 필드에서 {{variableName}}을 사용할 수 있습니다."),
		("\ud83d\uddb1  Danh sách bước — Khu vực kéo thả", "\ud83d\uddb1  Step list — Drag-and-drop area", "\ud83d\uddb1  단계 목록 — 끌어다 놓기 영역"),
		("• Kéo từ Toolbox → thả vào list", "• Drag from Toolbox → drop into the list", "• Toolbox에서 끌어 목록에 놓기"),
		("• Nhấp step để chọn", "• Click a step to select it", "• step을 클릭하여 선택"),
		("• Steps chạy từ trên xuống dưới", "• Steps run from top to bottom", "• step은 위에서 아래로 실행"),
		("• Ctrl+S: Lưu workflow", "• Ctrl+S: Save workflow", "• Ctrl+S: 워크플로 저장"),
		("• F5: Chạy ngay", "• F5: Run now", "• F5: 즉시 실행"),
		("• Ctrl+N: Tạo mới", "• Ctrl+N: Create new", "• Ctrl+N: 새로 만들기"),
		("\ud83d\udcc4  Blank Workflow — Tạo từ đầu", "\ud83d\udcc4  Blank Workflow — Start from scratch", "\ud83d\udcc4  Blank Workflow — 처음부터 만들기"),
		("\ud83c\udf10  Web Login — Tự động đăng nhập website", "\ud83c\udf10  Web Login — Automate website login", "\ud83c\udf10  Web Login — 웹사이트 로그인 자동화"),
		("✅ Không cần chỉnh gì — kéo action từ Toolbox vào danh sách và bắt đầu xây dựng.", "✅ No changes needed — drag an action from the Toolbox onto the list and start building.", "✅ 별도 설정이 필요 없습니다. Toolbox에서 action을 목록으로 끌어다 놓고 시작하세요."),
		("Tham số", "Parameters", "매개변수"),
		("Có", "Yes", "예"),
		("Không", "No", "아니요"),
		("Ví dụ", "Example", "예시"),
		("Ví dụ thực tế", "Practical example", "실제 예시"),
		("Cách mở template", "How to open a template", "템플릿 여는 방법"),
		("Kết quả", "Result", "결과"),
		("Mô tả", "Description", "설명"),
		("Bắt buộc", "Required", "필수"),
		("Tùy chọn", "Optional", "선택 사항"),
		("Connection", "Connection", "연결"),
		("Schedule", "Schedule", "일정"),
		("Query", "Query", "쿼리"),
		("Status", "Status", "상태"),
		("Cancel", "Cancel", "취소"),
		("Save", "Save", "저장"),
		("Start", "Start", "시작"),
		("Stop", "Stop", "중지"),
		("Add", "Add", "추가"),
		("Remove", "Remove", "제거"),
		("Lịch sử chạy", "Run History", "실행 기록"),
		("Toàn bộ lịch sử các workflow đã thực thi", "Complete history of executed workflows", "실행된 워크플로의 전체 기록"),
		("Xóa dòng đã chọn", "Delete selected row", "선택한 행 삭제"),
		("Xóa dòng", "Delete row", "행 삭제"),
		("Xóa tất cả", "Clear all", "모두 지우기"),
		("Tổng số lần chạy", "Total runs", "총 실행 횟수"),
		("Thành công", "Success", "성공"),
		("Thất bại", "Failed", "실패"),
		("Xuất Excel", "Export Excel", "Excel 내보내기"),
		("Xuất toàn bộ lịch sử chạy ra file Excel (.xlsx)", "Export all run history to Excel (.xlsx)", "모든 실행 기록을 Excel 파일(.xlsx)로 내보내기"),
		("Chọn một hoặc nhiều dòng rồi nhấn Ctrl+C để sao chép dạng bảng", "Select one or more rows and press Ctrl+C to copy as a table", "하나 이상의 행을 선택하고 Ctrl+C를 눌러 표로 복사하세요"),
		("Copy dòng này", "Copy this row", "이 행 복사"),
		("THỜI GIAN", "TIME", "시간"),
		("WORKFLOW", "WORKFLOW", "워크플로"),
		("TRẠNG THÁI", "STATUS", "상태"),
		("THỜI LƯỢNG", "DURATION", "소요 시간"),
		("NGUỒN", "SOURCE", "소스"),
		("GHI CHÚ", "NOTES", "메모"),
		("Chi tiết: {0}", "Details: {0}", "세부 정보: {0}"),
		(" bước", " steps", "단계"),
		("GHI CHÚ CHI TIẾT (FULL NOTE)", "DETAILED NOTES (FULL NOTE)", "상세 메모 (전체)"),
		("Copy chi tiết các bước", "Copy step details", "단계 세부 정보 복사"),
		("Copy ghi chú chi tiết", "Copy detailed notes", "상세 메모 복사"),
		("Trigger Manager", "Trigger Manager", "트리거 관리자"),
		("Tự động chạy workflow khi nhận được file trigger trong thư mục được cấu hình", "Automatically run workflows when a trigger file arrives in a configured folder", "구성된 폴더에 트리거 파일이 도착하면 워크플로를 자동 실행합니다"),
		("File Trigger (.trigger)", "File Trigger (.trigger)", "파일 트리거(.trigger)"),
		("Thư mục theo dõi trigger file", "Trigger file watch folder", "트리거 파일 모니터링 폴더"),
		("Đường dẫn thư mục trigger...", "Trigger folder path...", "트리거 폴더 경로..."),
		("Bắt đầu theo dõi", "Start watching", "모니터링 시작"),
		("Dừng theo dõi", "Stop watching", "모니터링 중지"),
		("Đã nhận: ", "Received: ", "수신: "),
		("Tạo test trigger", "Create test trigger", "테스트 트리거 생성"),
		("Xóa log", "Clear log", "로그 지우기"),
		("Chọn thư mục theo dõi trigger", "Choose trigger watch folder", "트리거 모니터링 폴더 선택"),
		("AutoMake là công cụ tự động hóa quy trình (RPA) dành cho Windows. Bạn có thể tạo các quy trình tự động bằng cách kéo-thả các bước hành động, cài đặt tham số, rồi kích hoạt chạy thủ công hoặc tự động qua file trigger.", "AutoMake is a Windows RPA automation tool. Create workflows by dragging actions, configuring parameters, and running them manually or through trigger files.", "AutoMake는 Windows용 RPA 자동화 도구입니다. action을 끌어다 놓고 parameter를 설정한 뒤 수동 또는 trigger 파일로 워크플로를 실행할 수 있습니다."),
		("\ud83d\udca1 Quy trình làm việc cơ bản:  (1) Mở Editor → (2) Kéo thả các Action → (3) Cấu hình tham số → (4) Nhấn F5 hoặc thả file .trigger để chạy tự động", "\ud83d\udca1 Basic workflow: (1) Open Editor → (2) Drag actions → (3) Configure parameters → (4) Press F5 or drop a .trigger file to run automatically", "\ud83d\udca1 기본 워크플로: (1) Editor 열기 → (2) action 끌어다 놓기 → (3) parameter 구성 → (4) F5를 누르거나 .trigger 파일을 놓아 자동 실행"),
		("Actions — Chuột & Bàn Phím & Cửa Sổ", "Actions — Mouse, Keyboard & Windows", "Actions — 마우스, 키보드 및 창"),
		("Logic — If / Loop / Biến / Wait", "Logic — If / Loop / Variables / Wait", "Logic — If / Loop / 변수 / 대기"),
		("Các loại selector:", "Selector types:", "Selector 유형:"),
		("Dữ Liệu & File — Đọc / Ghi / Clipboard", "Data & Files — Read / Write / Clipboard", "데이터 및 파일 — 읽기 / 쓰기 / 클립보드"),
		("Trigger System — Tự Động Hóa Qua File", "Trigger System — File-based automation", "Trigger System — 파일 기반 자동화"),
		("Trường", "Field", "필드"),
		("Kết quả khi paste:", "Result when pasted:", "붙여넣기 결과:"),
		("Biến & Expressions — {{varName}}", "Variables & Expressions — {{varName}}", "변수 및 Expressions — {{varName}}"),
		("\ud83d\uddb1  Click / Double Click / Right Click / Mouse Move", "\ud83d\uddb1  Click / Double Click / Right Click / Mouse Move", "\ud83d\uddb1  Click / Double Click / Right Click / Mouse Move"),
		("Toạ độ pixel trên màn hình (khi dùng Coordinate mode)", "Pixel coordinates on the screen (when using Coordinate mode)", "화면의 픽셀 좌표(Coordinate mode 사용 시)"),
		("ID của phần tử UI (khi dùng UIAutomation mode)", "UI element ID (when using UIAutomation mode)", "UI 요소 ID(UIAutomation mode 사용 시)"),
		("Nội dung cần gõ. Ví dụ: {{username}} hoặc Hello World", "Text to type. Example: {{username}} or Hello World", "입력할 텍스트. 예: {{username}} 또는 Hello World"),
		("true = xoá nội dung cũ trước khi gõ", "true = clear existing content before typing", "true = 입력 전에 기존 내용 지우기"),
		("Độ trễ giữa mỗi ký tự (ms). Mặc định: 30", "Delay between characters (ms). Default: 30", "문자 사이 지연 시간(ms). 기본값: 30"),
		("Key Press — nhấn 1 phím đơn:", "Key Press — press one key:", "Key Press — 단일 키 누르기:"),
		("Hot Key — tổ hợp phím:", "Hot Key — key combination:", "Hot Key — 키 조합:"),
		("Delay — chờ một khoảng thời gian:", "Delay — wait for a period of time:", "Delay — 일정 시간 대기:"),
		("Open App — mở ứng dụng:", "Open App — open an application:", "Open App — 애플리케이션 열기:"),
		("Window actions — thao tác cửa sổ:", "Window actions — window operations:", "Window actions — 창 작업:"),
		("⌨  Type Text — Gõ văn bản", "⌨  Type Text — Type text", "⌨  Type Text — 텍스트 입력"),
		("⌨  Key Press / Hot Key — Phím tắt", "⌨  Key Press / Hot Key — Keyboard shortcuts", "⌨  Key Press / Hot Key — 키보드 단축키"),
		("⏱ Delay / Open App / Window Actions", "⏱ Delay / Open App / Window Actions", "⏱ Delay / Open App / Window Actions"),
		("⏳ Wait Until — Chờ điều kiện", "⏳ Wait Until — Wait for a condition", "⏳ Wait Until — 조건 대기"),
		("⏳ Wait For Template — Đợi trạng thái ứng dụng", "⏳ Wait For Template — Wait for application state", "⏳ Wait For Template — 애플리케이션 상태 대기"),
		("\ud83d\uddb1 Click Template — Tìm và click theo ảnh mẫu", "\ud83d\uddb1 Click Template — Find and click a template", "\ud83d\uddb1 Click Template — 템플릿을 찾아 클릭"),
		("\ud83d\udc41 Vision RPA — Tự động hóa bằng nhận diện hình ảnh", "\ud83d\udc41 Vision RPA — Image-based automation", "\ud83d\udc41 Vision RPA — 이미지 인식 자동화"),
		("\ud83d\udcf7 Cách capture template (dạy workflow)", "\ud83d\udcf7 How to capture a template (teach the workflow)", "\ud83d\udcf7 템플릿 캡처 방법(워크플로 학습)"),
		("\ud83d\udca1 Mẹo để Vision hoạt động chính xác", "\ud83d\udca1 Tips for accurate Vision automation", "\ud83d\udca1 Vision 정확도를 높이는 팁"),
		("\ud83d\udd00 If / Else — Rẽ nhánh điều kiện", "\ud83d\udd00 If / Else — Conditional branching", "\ud83d\udd00 If / Else — 조건 분기"),
		("\ud83d\udd01 Loop — Vòng lặp", "\ud83d\udd01 Loop — Repetition", "\ud83d\udd01 Loop — 반복"),
		("\ud83d\udcdd Định dạng file trigger (JSON)", "\ud83d\udcdd Trigger file format (JSON)", "\ud83d\udcdd Trigger 파일 형식(JSON)"),
		("\ud83d\udccb Quy tắc đặt tên file trigger", "\ud83d\udccb Trigger file naming rules", "\ud83d\udccb Trigger 파일 이름 규칙"),
		("\ud83d\udcca Định dạng bảng dữ liệu (TableTrigger)", "\ud83d\udcca Data table format (TableTrigger)", "\ud83d\udcca 데이터 테이블 형식(TableTrigger)"),
		("\ud83d\udd24 Read Screen Text — Tham số chi tiết", "\ud83d\udd24 Read Screen Text — Detailed parameters", "\ud83d\udd24 Read Screen Text — 상세 매개변수"),
		("\ud83c\udf10 HTTP API Call — Gọi REST API và paste kết quả", "\ud83c\udf10 HTTP API Call — Call a REST API and paste the result", "\ud83c\udf10 HTTP API Call — REST API 호출 및 결과 붙여넣기"),
		("⚡ Web Run Script — Chạy JavaScript", "⚡ Web Run Script — Run JavaScript", "⚡ Web Run Script — JavaScript 실행"),
		("\ud83d\udcc4 Read File & Process — Đọc và xử lý file văn bản", "\ud83d\udcc4 Read File & Process — Read and process a text file", "\ud83d\udcc4 Read File & Process — 텍스트 파일 읽기 및 처리"),
		("Show Popup — Hiển Thị Thông Báo AI", "Show Popup — Display an AI notification", "Show Popup — AI 알림 표시"),
		("Templates — Workflow Mẫu Có Sẵn (Ví Dụ Thực Tế)", "Templates — Ready-made workflows (practical examples)", "Templates — 미리 만들어진 워크플로(실제 예시)"),
		("⚡ Quy trình tự động hóa hoàn chỉnh", "⚡ Complete automation workflow", "⚡ 전체 자동화 워크플로"),
		("Phím Tắt & Mẹo Sử Dụng", "Keyboard Shortcuts & Usage Tips", "키보드 단축키 및 사용 팁"),
		("CÁC BƯỚC CẦN CHỈNH:", "STEPS TO CONFIGURE:", "구성할 단계:"),
		("CÁC BƯỚC CẦN CHỈNH (nếu muốn đổi đường dẫn):", "STEPS TO CONFIGURE (if you want to change the path):", "구성할 단계(경로를 변경하려는 경우):"),
		("CHUẨN BỊ — Tạo file input trước khi chạy:", "PREPARE — Create the input file before running:", "준비 — 실행 전에 입력 파일 만들기:"),
		("KẾT QUẢ SAU KHI CHẠY:", "RESULT AFTER RUNNING:", "실행 후 결과:"),
		("TEST NHANH — Dùng httpbin.org (không cần đăng ký):", "QUICK TEST — Use httpbin.org (no registration required):", "빠른 테스트 — httpbin.org 사용(가입 불필요):"),
		("PASTE KẾT QUẢ VÀO CỬA SỔ:", "PASTE THE RESULT INTO THE WINDOW:", "창에 결과 붙여넣기:"),
		("BƯỚC 1 — Lưu workflow và cấu hình Watch Folder:", "STEP 1 — Save the workflow and configure the Watch Folder:", "1단계 — 워크플로 저장 및 Watch Folder 구성:"),
		("BƯỚC 2 — Chỉnh step 'Focus Window' và 'Paste To Window':", "STEP 2 — Configure the 'Focus Window' and 'Paste To Window' steps:", "2단계 — 'Focus Window' 및 'Paste To Window' 단계 구성:"),
		("BƯỚC 3 — Tạo file trigger để kích hoạt:", "STEP 3 — Create a trigger file to activate it:", "3단계 — 실행할 트리거 파일 만들기:"),
		("BƯỚC 4 — Kết quả sau khi thả file trigger:", "STEP 4 — Result after dropping the trigger file:", "4단계 — 트리거 파일을 놓은 후 결과:"),
		("Mặc định", "Default", "기본값"),
		("Đã sao chép!", "Copied!", "복사됨!"),
		("Chạy workflow", "Run workflow", "워크플로 실행"),
		("Tạo workflow mới", "Create a new workflow", "새 워크플로 만들기"),
		("Coordinate (toạ độ X/Y) | UIAutomation (theo AutomationId) | CssSelector (web)", "Coordinate (X/Y position) | UIAutomation (by AutomationId) | CssSelector (web)", "좌표 (X/Y 위치) | UIAutomation (AutomationId 기준) | CssSelector (웹)"),
		("milliseconds = \"2000\"   ← 2 giây", "milliseconds = \"2000\"   ← 2 seconds", "milliseconds = \"2000\"   ← 2초"),
		("Chế độ Count (số lần cố định):", "Count mode (fixed number of times):", "Count 모드 (고정 횟수):"),
		("Chế độ WhileCondition:", "WhileCondition mode:", "WhileCondition 모드:"),
		("Set Variable — gán giá trị:", "Set Variable — assign value:", "Set Variable — 변수 값 지정:"),
		("Get Variable — đọc giá trị:", "Get Variable — read value:", "Get Variable — 변수 값 읽기:"),
		("Web Type — nhập vào input web:", "Web Type — type into web input:", "Web Type — 웹 입력창에 텍스트 입력:"),
		("Web Get Text — lấy nội dung:", "Web Get Text — get web text content:", "Web Get Text — 웹 텍스트 내용 가져오기:"),
		("Tên tham khảo (không bắt buộc phải khớp file)", "Reference name (does not need to match file name)", "참조용 이름 (파일명과 일치하지 않아도 됨)"),
		("Độ ưu tiên job (số cao = ưu tiên hơn)", "Job priority (higher number = higher priority)", "작업 우선순위 (높은 숫자 = 높은 우선순위)"),
		("Các biến truyền vào job — tự động nạp khi job chạy", "Variables passed to the job — automatically loaded on execution", "작업에 전달되는 변수 — 실행 시 자동 로드"),
		("Tiêu đề bảng — hiển thị hàng đầu nổi bật (màu đậm)", "Table header — prominent top row display (bold/accent color)", "표 제목 — 강조된 첫 번째 행 표시 (진한 색상)"),
		("Số hàng (tham khảo, không dùng để đọc data)", "Row count (for reference, not used for data parsing)", "행 수 (참조용, 데이터 읽기에 직접 사용되지 않음)"),
		("→ Bảng HTML có màu (header xanh, hàng xen kẽ trắng/xanh nhạt)", "→ Colored HTML table (blue header, alternating white/light blue rows)", "→ 색상 적용 HTML 표 (파란색 헤더, 흰색/연파란색 교차 행)"),
		("→ Bảng text-art Unicode (┌─┬─┐ │ │ └─┴─┘)", "→ Unicode text-art table (┌─┬─┐ │ │ └─┴─┘)", "→ 유니코드 텍스트 아트 표 (┌─┬─┐ │ │ └─┴─┘)"),
		("Trigger không có columns", "Trigger without columns", "열(column)이 없는 트리거"),
		("\ud83d\udccc  Biến tích hợp sẵn (Built-in Variables)", "\ud83d\udccc  Built-in Variables", "\ud83d\udccc  기본 제공 변수 (Built-in Variables)"),
		("ID duy nhất của job đang chạy", "Unique ID of the currently running job", "현재 실행 중인 작업의 고유 ID"),
		("Tên workflow đang chạy", "Name of the currently running workflow", "현재 실행 중인 워크플로 이름"),
		("Thời gian bắt đầu job: yyyyMMdd_HHmmss", "Job start time: yyyyMMdd_HHmmss", "작업 시작 시간: yyyyMMdd_HHmmss"),
		("Ngày hiện tại: yyyy-MM-dd", "Current date: yyyy-MM-dd", "현재 날짜: yyyy-MM-dd"),
		("Giờ hiện tại: HH:mm:ss", "Current time: HH:mm:ss", "현재 시간: HH:mm:ss"),
		("Nội dung trigger: nếu 1 biến → giá trị đó; nhiều biến → join bằng ↵", "Trigger content: 1 variable → that value; multiple variables → joined with ↵", "트리거 내용: 단일 변수 → 해당 값, 다중 변수 → ↵로 연결"),
		("Toàn bộ nội dung JSON của file trigger", "Full JSON content of the trigger file", "트리거 파일의 전체 JSON 내용"),
		("Đường dẫn đầy đủ đến file trigger", "Full path to the trigger file", "트리거 파일의 전체 경로"),
		("Biến đếm vòng lặp (khai báo trong iterationVariable)", "Loop counter variable (defined in iterationVariable)", "반복문 카운터 변수 (iterationVariable에 정의)"),
		("✏  Cú pháp sử dụng biến", "✏  Variable Syntax & Usage", "✏  변수 사용 문법"),
		("Tiêu đề popup (hiển thị ở header)", "Popup title (displayed in header)", "팝업 제목 (상단 헤더에 표시)"),
		("0 = hiển thị mãi (workflow tiếp tục ngay); N = tự đóng sau N giây (workflow đợi)", "0 = display indefinitely (workflow continues immediately); N = auto-close after N seconds (workflow waits)", "0 = 계속 표시 (워크플로 즉시 계속); N = N초 후 자동 닫힘 (워크플로 대기)"),
		("▶ Ví dụ 1 — Bearer Token, không cần đăng ký (httpbin.org)", "▶ Example 1 — Bearer Token, no registration needed (httpbin.org)", "▶ 예시 1 — Bearer Token, 등록 불필요 (httpbin.org)"),
		("CURL để import (click step 'Call API' → dán vào ô Import CURL → Parse & Apply):", "CURL to import (click step 'Call API' → paste into Import CURL box → Parse & Apply):", "가져올 CURL (step 'Call API' 클릭 → CURL 가져오기 상자에 붙여넣기 → 구문 분석 및 적용):"),
		("Hoặc chỉnh thủ công trong Properties Panel:", "Or configure manually in Properties Panel:", "또는 속성(Properties) 패널에서 수동으로 구성:"),
		("▶ Ví dụ 2 — X-Api-Key Header + POST body (httpbin.org)", "▶ Example 2 — X-Api-Key Header + POST body (httpbin.org)", "▶ 예시 2 — X-Api-Key Header + POST 본문 (httpbin.org)"),
		("Sau khi Parse & Apply — các field tự điền:", "After Parse & Apply — fields are automatically populated:", "Parse & Apply 후 — 필드가 자동으로 입력됩니다:"),
		("▶ Ví dụ 3 — OpenWeatherMap (cần API key miễn phí)", "▶ Example 3 — OpenWeatherMap (requires free API key)", "▶ 예시 3 — OpenWeatherMap (무료 API 키 필요)"),
		("Chỉnh thủ công (OpenWeatherMap dùng query param, không dùng header):", "Configure manually (OpenWeatherMap uses query param, not headers):", "수동 구성 (OpenWeatherMap은 헤더 대신 쿼리 매개변수 사용):"),
		("⚡  Trigger → Paste Workflow — Tự động paste từ file trigger", "⚡  Trigger → Paste Workflow — Automatically paste from trigger file", "⚡  Trigger → Paste Workflow — 트리거 파일에서 자동 붙여넣기"),
		("BƯỚC 2 — Chỉnh step 'Get Trigger Content':", "STEP 2 — Configure the 'Get Trigger Content' step:", "2단계 — 'Get Trigger Content' 단계 설정:"),
		("(bắt buộc)", "(required)", "(필수)"),
		("Tên template không có đuôi .png — chọn từ dropdown", "Template name without .png extension — select from dropdown", "확장자(.png) 제외한 템플릿 이름 — 드롭다운에서 선택"),
		("Appear = đợi xuất hiện  |  Disappear = đợi biến mất", "Appear = wait until visible  |  Disappear = wait until gone", "Appear = 나타날 때까지 대기  |  Disappear = 사라질 때까지 대기"),
		("Thời gian chờ tối đa (mili-giây). 60000 = 1 phút", "Maximum wait time in ms (60000 = 1 minute)", "최대 대기 시간(ms). 60000 = 1분"),
		("Ngưỡng khớp (0.0–1.0). Giảm xuống 0.75 nếu bị fail do màn hình bị scaling", "Match confidence threshold (0.0–1.0). Lower to 0.75 if failed due to screen scaling", "일치 신뢰도 임계값 (0.0–1.0). 화면 배율로 인해 실패 시 0.75로 낮춤"),
		("Kiểm tra mỗi N ms. 200 = nhanh hơn, 1000 = tiết kiệm CPU hơn", "Check every N ms. 200 = faster response, 1000 = lower CPU usage", "매 N ms마다 확인. 200 = 더 빠른 반응, 1000 = CPU 사용량 절약"),
		("(trống)", "(empty)", "(비어 있음)"),
		("Để trống → step FAIL khi timeout (flow tuyến tính). Đặt tên biến → step luôn OK, kết quả 'true'/'false' (dùng với IF)", "Leave empty → step FAILS on timeout. Set a variable name → step always succeeds with 'true'/'false' (use with IF)", "비워 둠 → 시간 초과 시 단계 실패. 변수 이름 지정 → 항상 성공하며 'true'/'false' 저장 (IF와 함께 사용)"),
		("▶ Ví dụ 1 — Đợi màn hình chính load xong (30 giây timeout)", "▶ Example 1 — Wait for main screen to finish loading (30s timeout)", "▶ 예시 1 — 메인 화면 로딩 완료 대기 (30초 타임아웃)"),
		("▶ Ví dụ 2 — Đợi loading spinner biến mất (tối đa 2 phút)", "▶ Example 2 — Wait for loading spinner to disappear (up to 2 minutes)", "▶ 예시 2 — 로딩 스피너 사라질 때까지 대기 (최대 2분)"),
		("▶ Ví dụ 3 — Kiểm tra optional (không fail nếu không thấy)", "▶ Example 3 — Optional check (does not fail if not found)", "▶ 예시 3 — 선택적 확인 (발견되지 않아도 실패하지 않음)"),
		("\ud83d\uddb1  Click Template — Tìm và click theo ảnh mẫu", "\ud83d\uddb1  Click Template — Find and click matching image template", "\ud83d\uddb1  Click Template — 이미지 템플릿 검색 후 클릭"),
		("Tên template cần tìm để click vào", "Name of the template to search and click", "클릭할 대상 템플릿 이름"),
		("Left = click trái  |  Right = click phải  |  Double = double click", "Left = left click  |  Right = right click  |  Double = double click", "Left = 좌클릭  |  Right = 우클릭  |  Double = 더블클릭"),
		("Ngưỡng khớp. Nếu button hay đổi màu (hover) → giảm xuống 0.75", "Match threshold. If button changes color on hover → lower to 0.75", "일치 임계값. 버튼 호버 시 색상이 변경되는 경우 → 0.75로 낮춤"),
		("Lệch tâm click (px). Ví dụ offsetX=10 = click sang phải 10px", "Click offset from center (px). E.g. offsetX=10 = click 10px right", "중심 클릭 오프셋(px). 예: offsetX=10 = 오른쪽으로 10px 이동하여 클릭"),
		("Template cần xuất hiện sau click để xác nhận thành công", "Template that must appear after click to verify success", "성공 확인을 위해 클릭 후 나타나야 하는 템플릿"),
		("Chờ verify template tối đa N ms", "Max wait time in ms for verification template", "확인 템플릿 최대 대기 시간(ms)"),
		("Biến output sau khi click:", "Output variable after click:", "클릭 후 출력 변수:"),
		("▶ Ví dụ 1 — Click button đơn giản", "▶ Example 1 — Simple button click", "▶ 예시 1 — 간단한 버튼 클릭"),
		("▶ Ví dụ 2 — Click và verify kết quả (click OK rồi đợi dialog đóng)", "▶ Example 2 — Click and verify result (click OK then wait for dialog to close)", "▶ 예시 2 — 클릭 및 결과 확인 (OK 클릭 후 대화상자 닫힘 대기)"),
		("▶ Ví dụ 3 — Double click vào item trong danh sách", "▶ Example 3 — Double-click an item in a list", "▶ 예시 3 — 목록의 항목 더블클릭"),
		("⚡  Workflow Vision hoàn chỉnh — Ví dụ thực tế", "⚡  Complete Vision Workflow — Practical Example", "⚡  완전한 Vision 워크플로 — 실제 예시"),
		("OCR — Read Screen Text (Đọc văn bản trên màn hình)", "OCR — Read Screen Text (Extract text from screen)", "OCR — Read Screen Text (화면 텍스트 인식)"),
		("Vùng (Select Region)", "Region (Select Region)", "영역 (Select Region)"),
		("Toàn màn hình", "Full screen", "전체 화면"),
		("Nhấn nút \ud83d\udd32 Select Region → kéo chọn vùng cần đọc. Vùng nhỏ = nhanh hơn & chính xác hơn", "Click \ud83d\udd32 Select Region → drag to select target area. Smaller area = faster & more accurate", "\ud83d\udd32 Select Region 클릭 → 읽을 영역 드래그 선택. 작은 영역 = 더 빠르고 정확함"),
		("vie = tiếng Việt  |  eng = tiếng Anh  |  vie+eng = cả hai", "vie = Vietnamese  |  eng = English  |  vie+eng = Both", "vie = 베트남어  |  eng = 영어  |  vie+eng = 둘 다"),
		("Bật khi đọc bảng dữ liệu — dùng tọa độ X để tách cột chính xác, xuất tab-separated", "Enable when reading table data — uses X coordinates for accurate column splitting, exports TSV", "표 데이터 읽기 시 활성화 — 정확한 열 분리를 위해 X 좌표 사용, 탭 구분 텍스트(TSV) 출력"),
		("▶ Ví dụ 1 — Đọc text đơn giản (số serial, trạng thái...)", "▶ Example 1 — Read simple text (serial numbers, status...)", "▶ 예시 1 — 단순 텍스트 읽기 (시리얼 번호, 상태 등)"),
		("▶ Ví dụ 2 — OCR bảng dữ liệu → xuất Excel (Table Mode)", "▶ Example 2 — OCR data table → export to Excel (Table Mode)", "▶ 예시 2 — 표 데이터 OCR → Excel로 내보내기 (Table Mode)"),
		("\ud83d\udccb  Tham số Log Message", "\ud83d\udccb  Log Message Parameters", "\ud83d\udccb  Log Message 매개변수"),
		("Info | Warn | Error | Debug | Success — ảnh hưởng màu sắc trong Run History", "Info | Warn | Error | Debug | Success — affects entry color in Run History", "Info | Warn | Error | Debug | Success — 실행 기록의 항목 색상에 반영됨"),
		("Thư mục lưu file. Nhấn \ud83d\udcc1 để chọn. Để trống = chỉ hiện trong Run History, không tạo file", "Folder to save file. Click \ud83d\udcc1 to browse. Empty = show in Run History only, no file created", "파일 저장 폴더. \ud83d\udcc1를 눌러 선택. 비워 둠 = 실행 기록에만 표시, 파일 생성 안 함"),
		("txt → .txt  |  csv → .csv  |  xlsx → .xlsx (Excel với header màu xanh)", "txt → .txt  |  csv → .csv  |  xlsx → .xlsx (Excel with blue header)", "txt → .txt  |  csv → .csv  |  xlsx → .xlsx (파란색 헤더가 있는 Excel)"),
		("Bật khi message chứa dữ liệu bảng (tab/pipe/2 cách → cột). Phối hợp với OCR Table Mode", "Enable when message contains tabular data (tab/pipe/2 spaces → columns). Works with OCR Table Mode", "메시지에 표 데이터가 포함된 경우 활성화 (탭/파이프/2칸 공백 → 열 분리). OCR Table Mode와 연동"),
		("true = thêm vào cuối file (mỗi lần chạy tích lũy)  |  false = ghi đè toàn bộ", "true = append to end of file (accumulate runs)  |  false = overwrite entire file", "true = 파일 끝에 추가 (실행 누적 기록)  |  false = 전체 덮어쓰기"),
		("▶ Ví dụ 1 — Ghi log text vào file TXT (tích lũy theo ngày)", "▶ Example 1 — Write text log to TXT file (daily accumulation)", "▶ 예시 1 — TXT 파일에 텍스트 로그 기록 (일별 누적)"),
		("▶ Ví dụ 2 — Xuất kết quả ra Excel (ghi đè mỗi lần chạy)", "▶ Example 2 — Export results to Excel (overwrite on each run)", "▶ 예시 2 — Excel로 결과 내보내기 (매 실행 시 덮어쓰기)"),
		("▶ Ví dụ 3 — CSV tích lũy nhiều lần chạy", "▶ Example 3 — CSV accumulation across multiple runs", "▶ 예시 3 — 여러 실행에 걸친 CSV 누적 저장"),
		("⌨  Phím tắt ứng dụng", "⌨  Application Shortcuts", "⌨  애플리케이션 단축키"),
		("Mở workflow", "Open workflow", "워크플로 열기"),
		("\ud83d\udca1  Mẹo sử dụng hiệu quả", "\ud83d\udca1  Effective Usage Tips", "\ud83d\udca1  효율적인 사용 팁"),
		("Tên file trigger phải trùng khớp chính xác với tên của Job trong thư viện (không phân biệt hoa thường). Phần mở rộng là .trigger hoặc .json.", "The trigger file name must match the Job name in the library exactly (case-insensitive). Extension must be .trigger or .json.", "트리거 파일 이름은 라이브러리의 Job 이름과 정확히 일치해야 합니다 (대소문자 구분 없음). 확장자는 .trigger 또는 .json이어야 합니다."),
		("Thêm columns và rows vào file trigger để Get Trigger Content tự động paste dạng bảng — bảng HTML có màu vào Teams / Outlook, bảng text-art Unicode vào Zalo và các app khác.", "Add columns and rows to the trigger file so that Get Trigger Content automatically pastes formatted tables — rich HTML tables for Teams / Outlook, Unicode text-art tables for Zalo and other apps.", "트리거 파일에 columns와 rows를 추가하면 Get Trigger Content가 표 형식으로 자동 붙여넣습니다 — Teams / Outlook에는 서식 있는 HTML 표, Zalo 및 기타 앱에는 유니코드 텍스트 아트 표가 사용됩니다."),
		("\ud83d\udca1 Nhấn nút \ud83c\udfaf Teach trong Properties panel để tự động lấy toạ độ/AutomationId bằng cách click trực tiếp lên phần tử trên màn hình.", "\ud83d\udca1 Click \ud83c\udfaf Teach in the Properties panel to automatically capture coordinates or AutomationId by clicking directly on the screen element.", "\ud83d\udca1 Properties 패널의 \ud83c\udfaf Teach 버튼을 클릭하면 화면 요소를 직접 클릭하여 좌표 또는 AutomationId를 자동으로 가져올 수 있습니다."),
		("\ud83d\udca1 Một workflow chỉ nên có 1 Open Browser. Tất cả các Web action tiếp theo dùng chung session đó. Kết thúc bằng Close Browser.", "\ud83d\udca1 A workflow should have only 1 Open Browser step. All subsequent Web actions share that session. End with Close Browser.", "\ud83d\udca1 워크플로에는 Open Browser 단계가 1개만 있어야 합니다. 이후 모든 Web 작업은 해당 세션을 공유하며 Close Browser로 종료합니다."),
		("Ví dụ: Job Trial.json tự động dán nội dung trigger vào Zalo", "Example: Job Trial.json automatically pastes trigger content into Zalo", "예시: Job Trial.json이 트리거 내용을 Zalo에 자동 붙여넣기"),
		("Tạo workflow rỗng với đúng 1 step Set Variable làm placeholder. Dùng khi bạn muốn xây dựng hoàn toàn theo ý mình.", "Create a blank workflow with a single Set Variable step as placeholder. Use this when building custom workflows from scratch.", "Set Variable 단계 1개만 포함된 빈 워크플로를 생성합니다. 처음부터 직접 구축할 때 사용합니다."),
		("Workflow chờ file trigger → đọc biến triggerContent từ trigger → focus cửa sổ đích → paste nội dung vào. Dùng để tự động điền/gửi nội dung vào bất kỳ ứng dụng nào (Zalo, chat, form...).", "Workflow waits for trigger file → reads triggerContent variable → focuses target window → pastes content. Useful for auto-filling any application (Zalo, chats, forms...).", "트리거 파일 대기 → triggerContent 변수 읽기 → 대상 창 활성화 → 내용 붙여넣기. 모든 앱(Zalo, 채팅, 서식 등)에 자동 입력/전송할 때 유용합니다."),
		("Hoạt động với bất kỳ ứng dụng Windows nào — AOI, Reflow, Bonding, Nexim, ERP, legacy app... Không cần API, không cần source code ứng dụng đích.", "Works with any Windows application — AOI, Reflow, Bonding, Nexim, ERP, legacy apps... No API or source code required.", "모든 Windows 앱 지원 — AOI, Reflow, Bonding, Nexim, ERP, 레거시 프로그램 등... 대상 프로그램의 API나 소스 코드가 필요 없습니다."),
		("Polling màn hình liên tục cho đến khi template xuất hiện (Appear) hoặc biến mất (Disappear). Dùng để đồng bộ với app: đợi loading xong, đợi dialog mở, đợi thông báo hoàn thành.", "Continuously polls the screen until the template Appears or Disappears. Used for synchronization: waiting for loading, dialogs opening, or task completion.", "템플릿이 나타나거나(Appear) 사라질 때까지(Disappear) 화면을 지속적으로 모니터링합니다. 앱 동기화용: 로딩 완료 대기, 대화상자 열림 대기, 완료 알림 대기."),
		("Pattern chung cho bất kỳ máy/ứng dụng nào: Mở app → Đợi load → Click → Đợi phản hồi → Xử lý kết quả", "Common pattern for any machine/app: Open app → Wait for load → Click → Wait for response → Process result", "모든 장비/앱을 위한 공통 패턴: 앱 실행 → 로딩 대기 → 클릭 → 응답 대기 → 결과 처리"),
		("⚠ Sau khi job chạy xong, file .trigger sẽ tự động bị xóa khỏi watch folder.", "⚠ After the job finishes, the .trigger file is automatically deleted from the watch folder.", "⚠ 작업 실행이 완료되면 .trigger 파일은 감시 폴더에서 자동으로 삭제됩니다."),
		("⚠ Tên file trigger phải trùng khớp tên Job (không phân biệt hoa thường):\n   Job = \"Trial.json\"  →  Trigger = \"Trial.trigger\"  ✅\n   Job = \"Trial.json\"  →  Trigger = \"run-trial.trigger\"  ❌", "⚠ Trigger file name must match Job name (case-insensitive):\n   Job = \"Trial.json\"  →  Trigger = \"Trial.trigger\"  ✅\n   Job = \"Trial.json\"  →  Trigger = \"run-trial.trigger\"  ❌", "⚠ 트리거 파일명은 Job 이름과 일치해야 합니다 (대소문자 무관):\n   Job = \"Trial.json\"  →  Trigger = \"Trial.trigger\"  ✅\n   Job = \"Trial.json\"  →  Trigger = \"run-trial.trigger\"  ❌"),
		("\ud83d\udca1 Luồng cơ bản:  \ud83d\udcf7 Capture template → \ud83d\udc41 WaitForTemplate (đợi app phản hồi) → \ud83d\uddb1 ClickTemplate (click vào element)", "\ud83d\udca1 Basic flow: \ud83d\udcf7 Capture template → \ud83d\udc41 WaitForTemplate (wait for app response) → \ud83d\uddb1 ClickTemplate (click element)", "\ud83d\udca1 기본 흐름: \ud83d\udcf7 Capture template → \ud83d\udc41 WaitForTemplate (앱 응답 대기) → \ud83d\uddb1 ClickTemplate (요소 클릭)"),
		("• Dùng Delay sau mỗi Click để chờ UI load\n• Bật Continue on Error cho step không quan trọng\n• Đặt Timeout hợp lý cho mỗi step\n• Dùng Log để debug và theo dõi\n• Dùng Screenshot khi xảy ra lỗi để điều tra\n• Bật Keep Awake (icon mắt) khi chạy dài", "• Use Delay after clicks to allow UI to load\n• Enable Continue on Error for non-critical steps\n• Set reasonable Timeout for each step\n• Use Log for debugging and tracking\n• Take Screenshots on failure for diagnosis\n• Enable Keep Awake (eye icon) during long runs", "• 클릭 후 UI 로딩을 위해 Delay 사용\n• 중요하지 않은 단계는 Continue on Error 활성화\n• 각 단계에 적절한 Timeout 설정\n• 디버그 및 추적을 위해 Log 활용\n• 오류 조사용 Screenshot 캡처\n• 장시간 실행 시 Keep Awake (눈 아이콘) 켜기"),
		("• Capture khi UI rõ nét, không bị che\n• Chọn vùng nhỏ (button/icon) — tránh capture cả màn hình\n• Template phải chụp đúng resolution đang dùng khi chạy\n• Nếu app có animation → tăng pollingMs lên 300-500", "• Capture when UI is clear and unobstructed\n• Pick small areas (button/icon) — avoid full screen\n• Template must match runtime resolution\n• If app has animations → increase pollingMs to 300-500", "• UI가 선명하고 가려지지 않은 상태에서 캡처\n• 작은 영역(버튼/아이콘) 선택 — 전체 화면 캡처 지양\n• 실행 시와 동일한 해상도로 템플릿 캡처\n• 앱에 애니메이션이 있는 경우 → pollingMs를 300-500으로 증가"),
		("• Confidence bị fail → giảm xuống 0.75\n• Match nhầm → tăng confidence lên 0.90-0.95\n• Dùng outputVar + IF cho optional dialog\n• Tên template rõ nghĩa: <máy>_<element>", "• If confidence check fails → lower to 0.75\n• False matches → raise confidence to 0.90-0.95\n• Use outputVar + IF for optional dialogs\n• Meaningful template names: <machine>_<element>", "• 일치 실패 시 → 0.75로 낮춤\n• 오인식 발생 시 → 0.90-0.95로 높임\n• 선택적 대화상자는 outputVar + IF 조합 사용\n• 명확한 템플릿 명명: <장비>_<요소>"),
		("⚠ Templates lưu trong thư mục  templates/  cạnh file exe. Khi deploy sang máy khác, copy cả thư mục templates/ theo.\n   Nếu màn hình máy đích có DPI khác → phải capture lại templates trên máy đó.", "⚠ Templates are stored in the templates/ folder next to the executable. Copy templates/ when deploying.\n   If target machine has different DPI/scaling → recapturing templates is recommended.", "⚠ 템플릿은 실행 파일 옆 templates/ 폴더에 저장됩니다. 다른 PC로 배포 시 templates/ 폴더를 함께 복사하세요.\n   대상 PC의 화면 배율(DPI)이 다른 경우 해당 PC에서 다시 캡처해야 할 수 있습니다."),
		("\ud83d\udca1 Để OCR chính xác hơn: (1) Chọn vùng sát với text, không thừa viền trắng quá nhiều  (2) Chữ càng to, độ tương phản cao → kết quả càng tốt  (3) Dùng lang=eng cho số và mã sản phẩm", "\ud83d\udca1 For better OCR accuracy: (1) Select tight bounding box around text (2) Larger text & high contrast yield better results (3) Use lang=eng for numbers and product codes", "\ud83d\udca1 OCR 정확도 향상 팁: (1) 텍스트에 최대한 가깝게 영역 선택 (2) 글자가 크고 대비가 높을수록 결과가 우수함 (3) 숫자 및 제품 코드는 lang=eng 사용"),
		("\ud83d\udca1 Tên file hỗ trợ biến: {{date}} = yyyy-MM-dd  |  {{timestamp}} = yyyyMMdd_HHmmss\n   Để file riêng theo ngày: logFileName = report_{{date}}  →  report_2025-05-17.xlsx", "\ud83d\udca1 File names support variables: {{date}} = yyyy-MM-dd  |  {{timestamp}} = yyyyMMdd_HHmmss\n   For daily files: logFileName = report_{{date}}  →  report_2025-05-17.xlsx", "\ud83d\udca1 파일명에 변수 사용 가능: {{date}} = yyyy-MM-dd  |  {{timestamp}} = yyyyMMdd_HHmmss\n   날짜별 파일 분리: logFileName = report_{{date}}  →  report_2025-05-17.xlsx"),
		("Nhấp chuột vào phần tử trên màn hình theo 3 phương thức:", "Click on screen elements using 3 methods:", "3가지 방식으로 화면 요소를 클릭합니다:"),
		("Tìm phần tử (textbox, input...) rồi gõ text vào. Hỗ trợ biến {{varName}}.", "Find an element (textbox, input...) and type text. Supports {{varName}} variables.", "UI 요소(텍스트 상자, 입력란 등)를 찾아 텍스트를 입력합니다. {{varName}} 변수를 지원합니다."),
		("Kiểm tra điều kiện → chạy nhánh Then hoặc Else. Kéo thêm step vào 2 nhánh trong danh sách.", "Check condition → execute Then or Else branch. Drag additional steps into each branch.", "조건을 확인하고 Then 또는 Else 분기를 실행합니다. 목록의 각 분기에 단계를 끌어다 놓으세요."),
		("\ud83d\udca1 Toán tử hỗ trợ: == != > < >= <= && || — Giá trị chuỗi cần bọc trong dấu nháy đơn", "\ud83d\udca1 Supported operators: == != > < >= <= && || — String values must be enclosed in single quotes", "\ud83d\udca1 지원 연산자: == != > < >= <= && || — 문자열 값은 작은따옴표로 묶어야 합니다"),
		("Dừng workflow cho đến khi điều kiện đúng, kiểm tra theo chu kỳ.", "Pauses workflow until condition becomes true, checked periodically.", "조건이 참이 될 때까지 주기적으로 확인하며 워크플로를 일시 중지합니다."),
		("\ud83d\udca1 Cách mở template: Tab Editor → nút Templates trên thanh toolbar → chọn template từ menu → workflow tự động nạp vào canvas. Sau đó chỉnh tham số rồi nhấn F5.", "\ud83d\udca1 How to open templates: Editor tab → click Templates on toolbar → select template from menu → workflow loads automatically. Then adjust parameters and press F5.", "\ud83d\udca1 템플릿 여는 방법: Editor 탭 → 툴바의 Templates 버튼 클릭 → 메뉴에서 템플릿 선택 → 워크플로가 캔버스에 자동 로드됩니다. 매개변수 조정 후 F5를 누르세요."),
		("Mở Chrome, điều hướng đến trang login, nhập username/password vào các input field, nhấn Submit, chờ 2 giây rồi chụp ảnh màn hình.", "Opens Chrome, navigates to login page, enters username/password into input fields, clicks Submit, waits 2 seconds, and captures screenshot.", "Chrome을 열고 로그인 페이지로 이동하여 아이디/비밀번호를 입력하고 Submit을 클릭한 뒤 2초 대기 후 스크린샷을 저장합니다."),
		("✅ Kết quả mong đợi: Chrome mở, điền form, submit, screenshot được lưu tại thư mục mặc định theo {{timestamp}}.png", "✅ Expected result: Chrome opens, fills form, submits, and saves screenshot to default folder as {{timestamp}}.png", "✅ 예상 결과: Chrome이 열리고 양식 작성 및 제출 후 {{timestamp}}.png로 기본 폴더에 스크린샷이 저장됩니다."),
		("Đọc nội dung từ file input, ghi log, ghi kết quả sang file output với prefix \"Processed:\", hiển thị popup hoàn thành.", "Reads content from input file, writes logs, outputs results to output file with \"Processed:\" prefix, and shows completion popup.", "입력 파일에서 내용을 읽어 로그를 기록하고 \"Processed:\" 접두사를 붙여 출력 파일에 저장한 후 완료 팝업을 표시합니다."),
		("Gọi API với xác thực, lưu response vào biến, kiểm tra status, log kết quả, focus cửa sổ đích và paste JSON response vào đó.", "Calls API with authentication, saves response to variable, checks status, logs result, focuses target window, and pastes JSON response.", "인증을 포함하여 API를 호출하고 응답을 변수에 저장한 뒤 상태 확인, 결과 기록, 대상 창 활성화 후 JSON 응답을 붙여넣습니다."),
		("✅ Response mong đợi: {\"authenticated\": true, \"token\": \"my-test-key-abc123\"}\nSau đó dùng {{responseBody.authenticated}} hoặc {{responseBody.token}} ở các step tiếp theo.", "✅ Expected response: {\"authenticated\": true, \"token\": \"my-test-key-abc123\"}\nThen use {{responseBody.authenticated}} or {{responseBody.token}} in subsequent steps.", "✅ 예상 응답: {\"authenticated\": true, \"token\": \"my-test-key-abc123\"}\n이후 단계에서 {{responseBody.authenticated}} 또는 {{responseBody.token}}을 사용합니다."),
		("✅ httpbin echo lại toàn bộ request. Sub-variable hữu ích: {{responseBody.json.workflow}} = \"HTTP Test\"", "✅ httpbin echoes entire request. Useful sub-variable: {{responseBody.json.workflow}} = \"HTTP Test\"", "✅ httpbin이 전체 요청을 에코합니다. 유용한 하위 변수: {{responseBody.json.workflow}} = \"HTTP Test\""),
		("Đăng ký tại openweathermap.org → lấy API key (kích hoạt sau ~1 giờ) → dùng CURL:", "Register at openweathermap.org → get API key (activates in ~1 hour) → use CURL:", "openweathermap.org에서 가입 → API 키 발급(약 1시간 후 활성화) → CURL 사용:"),
		("✅ Sub-variables sau khi call: {{responseBody.main.temp}} = nhiệt độ (°C) | {{responseBody.weather[0].description}} = mô tả | {{responseBody.name}} = tên thành phố", "✅ Sub-variables after call: {{responseBody.main.temp}} = temperature (°C) | {{responseBody.weather[0].description}} = description | {{responseBody.name}} = city name", "✅ 호출 후 하위 변수: {{responseBody.main.temp}} = 기온(°C) | {{responseBody.weather[0].description}} = 날씨 설명 | {{responseBody.name}} = 도시 이름"),
		("Vision RPA nhìn màn hình, nhận dạng UI element qua ảnh template (PNG), rồi thực hiện hành động.", "Vision RPA inspects the screen, recognizes UI elements using template images (PNG), and performs actions.", "Vision RPA는 화면을 탐색하고 템플릿 이미지(PNG)를 통해 UI 요소를 인식한 후 작업을 수행합니다."),
		("Tìm template trên màn hình bằng OpenCV template matching, click vào tâm của vùng khớp.", "Locates template on screen using OpenCV template matching and clicks center of matched area.", "OpenCV 템플릿 매칭을 사용하여 화면에서 템플릿을 찾고 일치 영역의 중앙을 클릭합니다."),
		("Tùy chọn: verify bằng template khác sau khi click để đảm bảo action thành công.", "Optional: verify with another template after click to ensure action succeeded.", "선택 사항: 클릭 후 다른 템플릿으로 확인하여 작업 성공 여부를 검증합니다."),
		("Chụp vùng màn hình chỉ định rồi dùng Tesseract OCR đọc text. Hỗ trợ tiếng Việt và tiếng Anh.", "Captures designated screen region and extracts text using Tesseract OCR. Supports Vietnamese and English.", "지정된 화면 영역을 캡처하고 Tesseract OCR을 사용하여 텍스트를 추출합니다. 베트남어 및 영어를 지원합니다."),
		("Đã sao chép!", "Copied!", "복사됨!"),
		("Sao chép nội dung", "Copy content", "내용 복사"),
		("Danh sách tất cả action theo nhóm.", "List of all actions organized by category.", "카테고리별 전체 Action 목록입니다."),
		("Kéo item và thả vào canvas để thêm step.", "Drag an item and drop onto canvas to add a step.", "항목을 끌어다 캔버스에 놓아 단계를 추가합니다."),
		("Hover để xem tên action.", "Hover to see action description.", "마우스를 올려 Action 이름을 확인하세요."),
		("Nhấp vào 1 step trên canvas để xem/chỉnh sửa tham số.", "Click a step on canvas to view/edit its parameters.", "캔버스에서 단계를 클릭하여 매개변수를 확인/수정합니다."),
		("Hỗ trợ {{variableName}} trong hầu hết các trường.", "Supports {{variableName}} in most parameter fields.", "대부분의 필드에서 {{variableName}} 변수를 지원합니다."),
		("Bước 1 — Thêm step \"Wait For Template\" hoặc \"Click Template\" vào workflow", "Step 1 — Add \"Wait For Template\" or \"Click Template\" step to workflow", "1단계 — 워크플로에 \"Wait For Template\" 또는 \"Click Template\" 단계 추가"),
		("Bước 2 — Nhấn nút \ud83d\udcf7 Capture Template trong Properties panel", "Step 2 — Click \ud83d\udcf7 Capture Template in Properties panel", "2단계 — 속성(Properties) 패널에서 \ud83d\udcf7 Capture Template 버튼 클릭"),
		("Bước 3 — AutoMake thu nhỏ xuống Taskbar, màn hình xuất hiện crosshair", "Step 3 — AutoMake minimizes to taskbar, crosshair appears on screen", "3단계 — AutoMake가 작업 표시줄로 최소화되고 화면에 십자선 커서가 표시됨"),
		("Bước 4 — Giữ chuột trái và kéo để chọn vùng cần nhận dạng", "Step 4 — Hold left click and drag to select target region", "4단계 — 마우스 왼쪽 버튼을 누른 채 드래그하여 인식할 영역 선택"),
		("(Gợi ý: chọn vùng nhỏ, rõ nét — button, icon, text label)", "(Tip: choose small, sharp areas — buttons, icons, text labels)", "(팁: 작고 선명한 영역 선택 — 버튼, 아이콘, 텍스트 라벨 등)"),
		("Bước 5 — Thả chuột → hộp thoại đặt tên template xuất hiện", "Step 5 — Release mouse → template naming dialog appears", "5단계 — 마우스를 놓으면 템플릿 이름 지정 대화상자가 나타남"),
		("Bước 6 — Nhập tên (vd: aoi_btn_start) → nhấn Lưu", "Step 6 — Enter name (e.g. aoi_btn_start) → click Save", "6단계 — 이름 입력(예: aoi_btn_start) → 저장 클릭"),
		("Bước 7 — Template được lưu vào thư mục templates/ dưới dạng PNG", "Step 7 — Template is saved to templates/ folder as PNG", "7단계 — 템플릿이 templates/ 폴더에 PNG 형식으로 저장됨"),
		("Bước 8 — Dropdown templateName tự động chọn template vừa capture", "Step 8 — templateName dropdown automatically selects the captured template", "8단계 — templateName 드롭다운에 방금 캡처한 템플릿이 자동 선택됨"),
		("milliseconds = \"2000\" ← 2 giây", "milliseconds = \"2000\" ← 2 seconds", "milliseconds = \"2000\" ← 2초"),
		("milliseconds = \"2000\"   ← 2 giây", "milliseconds = \"2000\"   ← 2 seconds", "milliseconds = \"2000\"   ← 2초"),
		("\ud83d\udca1 Toán tử hỗ trợ: == != > < >= <= && || — Giá trị chuỗi cần bọc trong dấu nháy đơn", "\ud83d\udca1 Supported operators: == != > < >= <= && || — String values must be enclosed in single quotes", "\ud83d\udca1 지원 연산자: == != > < >= <= && || — 문자열 값은 작은따옴표로 묶어야 합니다"),
		("Vision RPA nhìn màn hình, nhận dạng UI element qua ảnh template (PNG), rồi thực hiện hành động.\nHoạt động với bất kỳ ứng dụng Windows nào — AOI, Reflow, Bonding, Nexim, ERP, legacy app...\nKhông cần API, không cần source code ứng dụng đích.", "Vision RPA inspects the screen, recognizes UI elements using template images (PNG), and performs actions.\nWorks with any Windows application — AOI, Reflow, Bonding, Nexim, ERP, legacy apps...\nNo API or application source code required.", "Vision RPA는 화면을 탐색하고 템플릿 이미지(PNG)를 통해 UI 요소를 인식한 후 작업을 수행합니다.\n모든 Windows 앱 지원 — AOI, Reflow, Bonding, Nexim, ERP, 레거시 프로그램 등...\n대상 프로그램의 API나 소스 코드가 필요 없습니다."),
		("\ud83d\udca1 Gợi ý đặt tên template: <máy>_<phần_tử>\n   aoi_btn_start  |  reflow_status_running  |  bonding_dialog_confirm  |  main_screen  |  btn_ok", "\ud83d\udca1 Template naming suggestion: <machine>_<element>\n   aoi_btn_start  |  reflow_status_running  |  bonding_dialog_confirm  |  main_screen  |  btn_ok", "\ud83d\udca1 템플릿 명명 제안: <장비>_<요소>\n   aoi_btn_start  |  reflow_status_running  |  bonding_dialog_confirm  |  main_screen  |  btn_ok"),
		("Polling màn hình liên tục cho đến khi template xuất hiện (Appear) hoặc biến mất (Disappear).\nDùng để đồng bộ với app: đợi loading xong, đợi dialog mở, đợi thông báo hoàn thành.", "Continuously polls the screen until the template Appears or Disappears.\nUsed to synchronize with the app: waiting for loading, dialog opening, or task completion.", "템플릿이 나타나거나(Appear) 사라질 때까지(Disappear) 화면을 지속적으로 모니터링합니다.\n앱 동기화용: 로딩 완료 대기, 대화상자 열림 대기, 완료 알림 대기."),
		("Tìm template trên màn hình bằng OpenCV template matching, click vào tâm của vùng khớp.\nTùy chọn: verify bằng template khác sau khi click để đảm bảo action thành công.", "Locates template on screen using OpenCV template matching and clicks center of matched area.\nOptional: verify with another template after click to ensure action succeeded.", "OpenCV 템플릿 매칭을 사용하여 화면에서 템플릿을 찾고 일치 영역의 중앙을 클릭합니다.\n선택 사항: 클릭 후 다른 템플릿으로 확인하여 작업 성공 여부를 검증합니다."),
		("• Capture khi UI rõ nét, không bị che\n• Chọn vùng nhỏ (button/icon) — tránh capture cả màn hình\n• Template phải chụp đúng resolution đang dùng khi chạy\n• Nếu app có animation → tăng pollingMs lên 300-500", "• Capture when UI is clear and unobstructed\n• Pick small areas (button/icon) — avoid full screen\n• Template must match runtime resolution\n• If app has animations → increase pollingMs to 300-500", "• UI가 선명하고 가려지지 않은 상태에서 캡처\n• 작은 영역(버튼/아이콘) 선택 — 전체 화면 캡처 지양\n• 실행 시와 동일한 해상도로 템플릿 캡처\n• 앱에 애니메이션이 있는 경우 → pollingMs를 300-500으로 증가"),
		("• Confidence bị fail → giảm xuống 0.75\n• Match nhầm → tăng confidence lên 0.90-0.95\n• Dùng outputVar + IF cho optional dialog\n• Tên template rõ nghĩa: <máy>_<element>", "• If confidence check fails → lower to 0.75\n• False matches → raise confidence to 0.90-0.95\n• Use outputVar + IF for optional dialogs\n• Meaningful template names: <machine>_<element>", "• 일치 실패 시 → 0.75로 낮춤\n• 오인식 발생 시 → 0.90-0.95로 높임\n• 선택적 대화상자는 outputVar + IF 조합 사용\n• 명확한 템플릿 명명: <장비>_<요소>"),
		("• Dùng Delay sau mỗi Click để chờ UI load\n• Bật Continue on Error cho step không quan trọng\n• Đặt Timeout hợp lý cho mỗi step\n• Dùng Log để debug và theo dõi\n• Dùng Screenshot khi xảy ra lỗi để điều tra\n• Bật Keep Awake (icon mắt) khi chạy dài", "• Use Delay after clicks to allow UI to load\n• Enable Continue on Error for non-critical steps\n• Set reasonable Timeout for each step\n• Use Log for debugging and tracking\n• Take Screenshots on failure for diagnosis\n• Enable Keep Awake (eye icon) during long runs", "• 클릭 후 UI 로딩을 위해 Delay 사용\n• 중요하지 않은 단계는 Continue on Error 활성화\n• 각 단계에 적절한 Timeout 설정\n• 디버그 및 추적을 위해 Log 활용\n• 오류 조사용 Screenshot 캡처\n• 장시간 실행 시 Keep Awake (눈 아이콘) 켜기"),
		("Tên biến lưu kết quả text. Dùng {{ocrText}} ở các step tiếp theo", "Variable name to store text result. Use {{ocrText}} in subsequent steps", "텍스트 결과를 저장할 변수 이름입니다. 다음 단계에서 {{ocrText}}를 사용하세요"),
		("Nội dung ghi log. Hỗ trợ {{biến}}", "Log message content. Supports {{variables}}", "로그 기록 내용입니다. {{변수}}를 지원합니다"),
		("Tên file KHÔNG cần đuôi — đuôi tự thêm theo logFormat. Hỗ trợ {{date}}, {{timestamp}}", "File name WITHOUT extension — extension is added automatically per logFormat. Supports {{date}}, {{timestamp}}", "확장자가 필요 없는 파일 이름 — logFormat에 따라 확장자가 자동 추가됩니다. {{date}}, {{timestamp}} 지원"),
		("Tên template không có đuôi .png — chọn từ dropdown", "Template name without .png extension — select from dropdown", "확장자(.png) 제외한 템플릿 이름 — 드롭다운에서 선택"),
		("Bước 1: Read Screen Text\n  lang           = eng          ← đọc số/mã thường dùng eng\n  outputVariable = serialNumber\n  [Nhấn Select Region → chọn vùng chứa số serial]\n\nBước 2: Log\n  message = \"Serial: {{serialNumber}}\"", "Step 1: Read Screen Text\n  lang           = eng          ← for numbers/codes usually use eng\n  outputVariable = serialNumber\n  [Click Select Region → select region containing serial number]\n\nStep 2: Log\n  message = \"Serial: {{serialNumber}}\"", "1단계: Read Screen Text\n  lang           = eng          ← 숫자/코드에는 주로 eng 사용\n  outputVariable = serialNumber\n  [Select Region 클릭 → 시리얼 번호 포함 영역 선택]\n\n2단계: Log\n  message = \"Serial: {{serialNumber}}\""),
		("Bước 1: Read Screen Text\n  lang           = vie+eng\n  outputVariable = ocrText\n  tableOutput    = true         ← bật Table Mode\n  [Select Region = vùng chứa bảng]\n  → {{ocrText}} = tab-separated text (cột phân cách bằng \\t)\n\nBước 2: Log\n  message     = {{ocrText}}\n  logFolder   = C:\\Reports\n  logFileName = bao_cao_{{date}}\n  logFormat   = xlsx            ← đuôi tự thêm → .xlsx\n  tableMode   = true            ← nhận dạng cột từ tab\n  appendMode  = false\n\n→ Kết quả: file  C:\\Reports\\bao_cao_2025-05-17.xlsx\n   với header in đậm nền xanh, dữ liệu từng hàng", "Step 1: Read Screen Text\n  lang           = vie+eng\n  outputVariable = ocrText\n  tableOutput    = true         ← enable Table Mode\n  [Select Region = area containing table]\n  → {{ocrText}} = tab-separated text (columns separated by \\t)\n\nStep 2: Log\n  message     = {{ocrText}}\n  logFolder   = C:\\Reports\n  logFileName = report_{{date}}\n  logFormat   = xlsx            ← extension auto-added → .xlsx\n  tableMode   = true            ← detect columns from tab\n  appendMode  = false\n\n→ Result: file C:\\Reports\\report_2025-05-17.xlsx\n   with bold header on blue background, row-by-row data", "1단계: Read Screen Text\n  lang           = vie+eng\n  outputVariable = ocrText\n  tableOutput    = true         ← Table Mode 활성화\n  [Select Region = 표 포함 영역]\n  → {{ocrText}} = 탭 구분 텍스트 (열은 \\t로 구분)\n\n2단계: Log\n  message     = {{ocrText}}\n  logFolder   = C:\\Reports\n  logFileName = report_{{date}}\n  logFormat   = xlsx            ← 확장자 자동 추가 → .xlsx\n  tableMode   = true            ← 탭에서 열 인식\n  appendMode  = false\n\n→ 결과: C:\\Reports\\report_2025-05-17.xlsx 파일\n   파란색 굵은 헤더와 행별 데이터"),
		("templateName = dialog_warning\ncondition    = Appear\ntimeout      = 5000\noutputVar    = warningFound      ← không throw khi timeout\n\n→ Step tiếp: IF  {{warningFound}} == 'true'\n               ClickTemplate  btn_ok_dialog", "templateName = dialog_warning\ncondition    = Appear\ntimeout      = 5000\noutputVar    = warningFound      ← do not throw on timeout\n\n→ Next step: IF  {{warningFound}} == 'true'\n               ClickTemplate  btn_ok_dialog", "templateName = dialog_warning\ncondition    = Appear\ntimeout      = 5000\noutputVar    = warningFound      ← 타임아웃 시 오류 무시\n\n→ 다음 단계: IF  {{warningFound}} == 'true'\n               ClickTemplate  btn_ok_dialog"),
		("message     = \"{{ocrText}}\"            ← dữ liệu từ Read Screen Text\nlogFolder   = C:\\Reports\nlogFileName = ket_qua_kiem_tra         ← → ket_qua_kiem_tra.xlsx\nlogFormat   = xlsx\ntableMode   = true                     ← nhận dạng cột từ tab/pipe\nappendMode  = false                    ← ghi đè mỗi lần", "message     = \"{{ocrText}}\"            ← data from Read Screen Text\nlogFolder   = C:\\Reports\nlogFileName = test_result              ← → test_result.xlsx\nlogFormat   = xlsx\ntableMode   = true                     ← detect columns from tab/pipe\nappendMode  = false                    ← overwrite each run", "message     = \"{{ocrText}}\"            ← Read Screen Text 데이터\nlogFolder   = C:\\Reports\nlogFileName = test_result              ← → test_result.xlsx\nlogFormat   = xlsx\ntableMode   = true                     ← 탭/파이프에서 열 인식\nappendMode  = false                    ← 매 실행 시 덮어쓰기"),
		("message     = \"{{serialNumber}},{{status}},{{time}}\"\nlogFolder   = C:\\Production\nlogFileName = production_log_{{date}}  ← → production_log_2025-05-17.csv\nlogFormat   = csv\ntableMode   = false\nappendMode  = true                     ← thêm vào cuối mỗi lần chạy", "message     = \"{{serialNumber}},{{status}},{{time}}\"\nlogFolder   = C:\\Production\nlogFileName = production_log_{{date}}  ← → production_log_2025-05-17.csv\nlogFormat   = csv\ntableMode   = false\nappendMode  = true                     ← append to end each run", "message     = \"{{serialNumber}},{{status}},{{time}}\"\nlogFolder   = C:\\Production\nlogFileName = production_log_{{date}}  ← → production_log_2025-05-17.csv\nlogFormat   = csv\ntableMode   = false\nappendMode  = true                     ← 매 실행 시 끝에 추가"),
		("Khi tìm thấy ảnh", "When image is found", "이미지 발견 시"),
		("Khi không tìm thấy ảnh", "When image is not found", "이미지 미발견 시"),
		("Khi thỏa điều kiện / tìm thấy ảnh", "When condition met / image found", "조건 일치 / 이미지 발견 시"),
		("Khi timeout / không tìm thấy", "When timeout / not found", "타임아웃 / 미발견 시"),
		("Nhảy đến bước (khi tìm thấy)", "Jump to Step Number (when found)", "스텝 번호로 이동 (발견 시)"),
		("Nhảy đến bước (khi không thấy)", "Jump to Step Number (when not found)", "스텝 번호로 이동 (미발견 시)"),
		("When image is found", "When image is found", "이미지 발견 시"),
		("When image is not found", "When image is not found", "이미지 미발견 시"),
		("When condition met / image found", "When condition met / image found", "조건 일치 / 이미지 발견 시"),
		("When timeout / not found", "When timeout / not found", "타임아웃 / 미발견 시"),
		("Jump to Step Number (when found)", "Jump to Step Number (when found)", "스텝 번호로 이동 (발견 시)"),
		("Jump to Step Number (when not found)", "Jump to Step Number (when not found)", "스텝 번호로 이동 (미발견 시)"),
		("Số bước nhảy đến (Step Number)", "Jump to Step Number", "이동할 스텝 번호"),
		("Jump Step", "Jump Step", "스텝 점프"),
		("End", "End", "종료"),
		("• Continue: Tiếp tục bước tiếp theo.\n• Jump: Nhảy đến số thứ tự Step chỉ định.\n• Stop: Dừng workflow thành công.\n• Fail: Dừng workflow với thông báo lỗi.", "• Continue: Continue to the next step.\n• Jump: Jump to specified Step Number.\n• Stop: Complete workflow successfully.\n• Fail: Stop workflow with error message.", "• Continue: 다음 단계로 진행.\n• Jump: 지정한 스텝 번호로 이동.\n• Stop: 워크플로 정상 종료.\n• Fail: 오류 메시지와 함께 워크플로 중단."),
		("• Error: Dừng workflow và báo lỗi.\n• Continue: Chạy tiếp bước kế tiếp.\n• Jump Step: Nhảy đến số thứ tự Step chỉ định.\n• End: Kết thúc và hoàn thành Job ngay lập tức.", "• Error: Stop workflow with error.\n• Continue: Proceed to the next step.\n• Jump Step: Jump to specified Step Number.\n• End: Immediately complete and finish this Job.", "• Error: 오류 발생 및 워크플로 중단.\n• Continue: 다음 단계로 진행.\n• Jump Step: 지정한 스텝 번호로 이동.\n• End: 해당 Job을 즉시 정상 종료.")
	};

	private static readonly string[] LocalizedPropertyNames = new string[92]
	{
		"Editor", "Run", "Jobs", "Queue", "Triggers", "Settings", "History", "Help", "General", "Connection",
		"Schedule", "Query", "Status", "Cancel", "Save", "Start", "Stop", "Add", "Remove", "HelpTitle",
		"HelpSubtitle", "Overview", "CreateWorkflow", "SettingsTitle", "SettingsSubtitle", "MainTriggerFolderHint", "AdditionalTriggerFolders", "AssistantHint", "DefaultProjectsFolderHint", "JobsLibraryFolderHint",
		"Code", "IsEnglish", "IsKorean", "ScheduleDialogTitle", "ScheduleDialogPrefix", "SetSchedules", "NoScheduleYet", "AddNewSchedule", "ScheduleTypeLabel", "TimeLabel",
		"ChooseRunDays", "DayOfMonthLabel", "IntervalLabel", "NextRunLabel", "AddThisSchedule", "SaveAllSchedules", "NextRunPrefix", "MondayLabel", "TuesdayLabel", "WednesdayLabel",
		"ThursdayLabel", "FridayLabel", "SaturdayLabel", "SundayLabel", "DailyLabel", "WeekdaysLabel", "WeeklyLabel", "MonthlyLabel", "IntervalScheduleLabel", "SaveWorkflowLabel",
		"ExportWorkflowLabel", "ToolTipExportWorkflow", "ToolTipRefreshList", "ToolTipOpenFolder", "ToolTipDisableJob", "ToolTipEnableJob", "ToolTipRunNow", "ToolTipLockJob", "ToolTipUnlockJob", "ToolTipSchedule",
		"ToolTipOpenInEditor", "ToolTipDeleteJob", "NoJobsYet", "OpenWorkflowToSave", "PlanOverviewTitle", "PlanOverviewSubtitle", "ViewHourLabel", "ViewWeekLabel", "ViewMonthLabel", "ScheduledTodayLabel",
		"UsedCapacityLabel", "AvailableCapacityLabel", "LargestFreeWindowLabel", "AvailableLabel", "ScheduledRpaLabel", "RunningLabel", "ConflictLabel", "AvailableWindowsTodayLabel", "RpaLoadSummaryLabel", "PeakExecutionPeriodLabel",
		"LowestUtilizationLabel", "TodayBtnLabel"
	};

	public static LocalizationService Instance { get; } = new LocalizationService();

	public AppLanguage Language
	{
		get
		{
			return _language;
		}
		set
		{
			if (_language != value)
			{
				_language = value;
				this.LanguageChanged?.Invoke(this, EventArgs.Empty);
				string[] localizedPropertyNames = LocalizedPropertyNames;
				foreach (string propertyName in localizedPropertyNames)
				{
					this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
				}
			}
		}
	}

	public bool IsEnglish => _language == AppLanguage.En;

	public bool IsKorean => _language == AppLanguage.Ko;

	public string Editor => T("Thiết kế", "Editor", "에디터");

	public string Run => T("Chạy", "Run", "실행");

	public string Jobs => T("Thư viện", "Jobs", "작업");

	public string Queue => T("Hàng đợi", "Queue", "대기열");

	public string Triggers => T("Kích hoạt", "Triggers", "트리거");

	public string Settings => T("Cài đặt", "Settings", "설정");

	public string History => T("Lịch sử", "History", "기록");

	public string Help => T("Trợ giúp", "Help", "도움말");

	public string General => T("Chung", "General", "일반");

	public string Connection => T("Kết nối", "Connection", "연결");

	public string Schedule => T("Plan", "Plan", "일정");

	public string Query => T("Truy vấn", "Query", "쿼리");

	public string Status => T("Trạng thái", "Status", "상태");

	public string Cancel => T("Hủy", "Cancel", "취소");

	public string Save => T("Lưu", "Save", "저장");

	public string Start => T("Bắt đầu", "Start", "시작");

	public string Stop => T("Dừng", "Stop", "중지");

	public string Add => T("Thêm", "Add", "추가");

	public string Remove => T("Xóa", "Remove", "제거");

	public string HelpTitle => T("Hướng Dẫn Sử Dụng AutoMake", "AutoMake Guide", "AutoMake 사용자 가이드");

	public string HelpSubtitle => T("Tài liệu đầy đủ về tất cả tính năng, tham số và ví dụ thực tế", "Complete documentation of all features and parameters", "모든 기능 및 매개변수에 대한 설명서");

	public string Overview => T("Tổng Quan", "Overview", "개요");

	public string CreateWorkflow => T("Tạo workflow", "Create workflow", "워크플로 생성");

	public string SettingsTitle => T("Cài đặt", "Settings", "설정");

	public string SettingsSubtitle => T("Cấu hình tùy chọn và kết nối AutoMake", "Configure AutoMake preferences and connections", "RPA AI 스튜디오 기본 설정 및 연결 구성");

	public string MainTriggerFolderHint => T("Thư mục theo dõi trigger (chính)", "Trigger watch folder (main)", "트리거 모니터링 폴더 (기본)");

	public string AdditionalTriggerFolders => T("Thư mục trigger bổ sung", "Additional trigger folders", "추가 트리거 폴더");

	public string DefaultProjectsFolderHint => T("Thư mục Projects mặc định", "Default Projects Folder", "기본 Projects 폴더");

	public string JobsLibraryFolderHint => T("Thư mục thư viện Job", "Jobs Library Folder", "작업 라이브러리 폴더");

	public string AssistantHint => T(" Drag & drop the action to chatbot to ask anythings", " Drag & drop the action to chatbot to ask anythings", " Drag & drop the action to chatbot to ask anythings");

	public string ScheduleDialogTitle => T("Đặt Plan chạy", "Set Running Plan", "실행 일정 설정");

	public string ScheduleDialogPrefix => T("Plan chạy: ", "Plan: ", "실행 일정: ");

	public string SetSchedules => T("Plan đang cài đặt", "Plans Configured", "설정된 일정");

	public string NoScheduleYet => T("Chưa có plan nào", "No plans yet", "아직 일정이 없습니다");

	public string AddNewSchedule => T("Thêm plan mới", "Add New Plan", "새 일정 추가");

	public string ScheduleTypeLabel => T("Loại plan", "Plan Type", "일정 유형");

	public string TimeLabel => T("Giờ : Phút", "Time (Hour : Minute)", "시간 (시 : 분)");

	public string ChooseRunDays => T("Chọn ngày chạy", "Select Run Days", "실행 요일 선택");

	public string DayOfMonthLabel => T("Ngày trong tháng (1–28)", "Day of Month (1–28)", "일자 (1–28)");

	public string IntervalLabel => T("Khoảng thời gian (phút)", "Interval (minutes)", "시간 간격 (분)");

	public string NextRunLabel => T("Lần chạy tiếp theo:", "Next Run Preview:", "다음 실행 예정:");

	public string AddThisSchedule => T("＋  Thêm lịch này vào danh sách", "＋  Add Schedule to List", "＋  목록에 일정 추가");

	public string SaveAllSchedules => T("Lưu tất cả", "Save All", "모든 일정 저장");

	public string NextRunPrefix => T("Tiếp: ", "Next: ", "다음: ");

	public string MondayLabel => T("Thứ Hai", "Monday", "월요일");

	public string TuesdayLabel => T("Thứ Ba", "Tuesday", "화요일");

	public string WednesdayLabel => T("Thứ Tư", "Wednesday", "수요일");

	public string ThursdayLabel => T("Thứ Năm", "Thursday", "목요일");

	public string FridayLabel => T("Thứ Sáu", "Friday", "금요일");

	public string SaturdayLabel => T("Thứ Bảy", "Saturday", "토요일");

	public string SundayLabel => T("Chủ Nhật", "Sunday", "일요일");

	public string DailyLabel => T("Hằng ngày", "Daily", "매일");

	public string WeekdaysLabel => T("Thứ Hai đến Thứ Sáu", "Monday to Friday", "월요일부터 금요일까지");

	public string WeeklyLabel => T("Hằng tuần", "Weekly", "매주");

	public string MonthlyLabel => T("Hằng tháng", "Monthly", "매월");

	public string IntervalScheduleLabel => T("Theo khoảng thời gian (phút)", "Interval (minutes)", "시간 간격 (분)");

	public string SaveWorkflowLabel => T("Lưu workflow", "Save Workflow", "워크플로 저장");

	public string ExportWorkflowLabel => T("Export Workflow", "Export Workflow", "워크플로 내보내기");

	public string ToolTipExportWorkflow => T("Xuất các workflow thành file ZIP hoặc JSON", "Export workflows as ZIP or JSON files", "워크플로를 ZIP 또는 JSON 파일로 내보내기");

	public string ToolTipRefreshList => T("Làm mới danh sách", "Refresh list", "목록 새로고침");

	public string ToolTipOpenFolder => T("Mở thư mục", "Open folder", "폴더 열기");

	public string ToolTipDisableJob => T("Vô hiệu hóa job (không chạy dù có trigger hay plan)", "Disable job (will not run even with triggers or plan)", "작업 비활성화");

	public string ToolTipEnableJob => T("Kích hoạt lại job", "Enable job", "작업 활성화");

	public string ToolTipRunNow => T("Chạy ngay", "Run now", "즉시 실행");

	public string ToolTipLockJob => T("Khóa job này", "Lock this job", "작업 잠금");

	public string ToolTipUnlockJob => T("Mở khóa job này", "Unlock this job", "작업 잠금 해제");

	public string ToolTipSchedule => T("Đặt Plan", "Plan", "일정 설정");

	public string ToolTipOpenInEditor => T("Mở trong Editor", "Open in Editor", "편집기에서 열기");

	public string ToolTipDeleteJob => T("Xóa job", "Delete job", "작업 삭제");

	public string NoJobsYet => T("Chưa có job nào", "No jobs yet", "작업이 없습니다");

	public string OpenWorkflowToSave => T("Mở một workflow rồi nhấn \"Save Workflow\"", "Open a workflow and press \"Save Workflow\"", "워크플로를 열고 \"Save Workflow\"를 누르세요");

	public string PlanOverviewTitle => T("PLAN OVERVIEW", "PLAN OVERVIEW", "일정 개요");

	public string PlanOverviewSubtitle => T("Theo dõi timeline & công suất RPA", "RPA Schedule & Capacity Planner", "RPA 실행 일정 및 용량 계획");

	public string ViewHourLabel => T("Giờ", "Day", "시간");

	public string ViewWeekLabel => T("Tuần", "Week", "주간");

	public string ViewMonthLabel => T("Ngày", "Month", "월간");

	public string ScheduledTodayLabel => T("Lịch chạy hôm nay", "Scheduled Today", "오늘 예정된 작업");

	public string UsedCapacityLabel => T("Công suất sử dụng", "Used Capacity", "사용된 용량");

	public string AvailableCapacityLabel => T("Công suất khả dụng", "Available Today", "가용 용량");

	public string LargestFreeWindowLabel => T("Khung giờ trống lớn nhất", "Largest Free Window", "최대 가용 시간대");

	public string AvailableLabel => T("Khả dụng", "Available", "가용");

	public string ScheduledRpaLabel => T("Đã lên lịch", "Scheduled RPA", "예정됨");

	public string RunningLabel => T("Đang chạy", "Running", "실행 중");

	public string ConflictLabel => T("Trùng lịch", "Conflict", "충돌");

	public string AvailableWindowsTodayLabel => T("\ud83d\udfe2 Khung giờ khả dụng hôm nay", "\ud83d\udfe2 Available Windows Today", "\ud83d\udfe2 오늘 가용 실행 구간");

	public string RpaLoadSummaryLabel => T("Tổng quan tải RPA", "RPA Load Summary", "RPA 부하 요약");

	public string PeakExecutionPeriodLabel => T("Khung giờ tải cao nhất", "Peak execution period", "피크 실행 시간대");

	public string LowestUtilizationLabel => T("Khung giờ tải thấp nhất", "Lowest utilization", "최저 가용 시간대");

	public string TodayBtnLabel => T("Hôm nay", "Today", "오늘");

	public CultureInfo Culture => _language switch
	{
		AppLanguage.En => new CultureInfo("en-US"), 
		AppLanguage.Ko => new CultureInfo("ko-KR"), 
		_ => new CultureInfo("vi-VN"), 
	};

	public string Code => _language switch
	{
		AppLanguage.En => "EN", 
		AppLanguage.Ko => "KO", 
		_ => "VI", 
	};

	public event EventHandler? LanguageChanged;

	public event PropertyChangedEventHandler? PropertyChanged;

	private static string DayOfWeekEn(DayOfWeek d)
	{
		return d switch
		{
			DayOfWeek.Monday => "Monday", 
			DayOfWeek.Tuesday => "Tuesday", 
			DayOfWeek.Wednesday => "Wednesday", 
			DayOfWeek.Thursday => "Thursday", 
			DayOfWeek.Friday => "Friday", 
			DayOfWeek.Saturday => "Saturday", 
			DayOfWeek.Sunday => "Sunday", 
			_ => d.ToString(), 
		};
	}

	private static string DayOfWeekKo(DayOfWeek d)
	{
		return d switch
		{
			DayOfWeek.Monday => "Monday", 
			DayOfWeek.Tuesday => "화요일", 
			DayOfWeek.Wednesday => "수요일", 
			DayOfWeek.Thursday => "목요일", 
			DayOfWeek.Friday => "금요일", 
			DayOfWeek.Saturday => "토요일", 
			DayOfWeek.Sunday => "일요일", 
			_ => d.ToString(), 
		};
	}

	private static string DayOfWeekVi(DayOfWeek d)
	{
		return d switch
		{
			DayOfWeek.Monday => "Thứ Hai", 
			DayOfWeek.Tuesday => "Thứ Ba", 
			DayOfWeek.Wednesday => "Thứ Tư", 
			DayOfWeek.Thursday => "Thứ Năm", 
			DayOfWeek.Friday => "Thứ Sáu", 
			DayOfWeek.Saturday => "Thứ Bảy", 
			DayOfWeek.Sunday => "Chủ Nhật", 
			_ => d.ToString(), 
		};
	}

	public string GetLocalizedScheduleSummary(JobSchedule s)
	{
		int hour = s.Hour;
		int minute = s.Minute;
		switch (s.Type)
		{
		case ScheduleType.Weekdays:
			return T($"Thứ Hai đến Thứ Sáu lúc {hour:00}:{minute:00}", $"Monday to Friday at {hour:00}:{minute:00}", $"월요일부터 금요일까지 {hour:00}:{minute:00}");
		case ScheduleType.Daily:
			return T($"Daily Plan {hour:00}:{minute:00}", $"Daily Plan {hour:00}:{minute:00}", $"매일 {hour:00}:{minute:00}");
		case ScheduleType.Weekly:
		{
			List<DayOfWeek> daysOfWeek = s.DaysOfWeek;
			IEnumerable<DayOfWeek> enumerable2;
			if (daysOfWeek == null || daysOfWeek.Count <= 0)
			{
				IEnumerable<DayOfWeek> enumerable = new DayOfWeek[1] { s.DayOfWeek };
				enumerable2 = enumerable;
			}
			else
			{
				IEnumerable<DayOfWeek> enumerable = from d in s.DaysOfWeek.Distinct()
					orderby (int)((d != DayOfWeek.Sunday) ? d : ((DayOfWeek)7))
					select d;
				enumerable2 = enumerable;
			}
			IEnumerable<DayOfWeek> source = enumerable2;
			string value = string.Join(", ", source.Select(DayOfWeekVi));
			string value2 = string.Join(", ", source.Select(DayOfWeekEn));
			string value3 = string.Join(", ", source.Select(DayOfWeekKo));
			return T($"Hằng tuần {value} lúc {hour:00}:{minute:00}", $"Weekly on {value2} at {hour:00}:{minute:00}", $"매주 {value3} {hour:00}:{minute:00}");
		}
		case ScheduleType.Monthly:
			return T($"Hằng tháng ngày {s.DayOfMonth} lúc {hour:00}:{minute:00}", $"Monthly on day {s.DayOfMonth} at {hour:00}:{minute:00}", $"매월 {s.DayOfMonth}일 {hour:00}:{minute:00}");
		case ScheduleType.Interval:
			return T($"Mỗi {s.IntervalMinutes} phút", $"Every {s.IntervalMinutes} minutes", $"{s.IntervalMinutes}분마다");
		default:
			return T("Không có plan", "No plan", "일정 없음");
		}
	}

	public void Toggle()
	{
		Language = _language switch
		{
			AppLanguage.Vi => AppLanguage.En, 
			AppLanguage.En => AppLanguage.Ko, 
			AppLanguage.Ko => AppLanguage.Vi, 
			_ => AppLanguage.Vi, 
		};
	}

	public string T(string vi, string en, string? ko = null)
	{
		if (_language == AppLanguage.Ko)
		{
			if (string.IsNullOrEmpty(ko))
			{
				return en;
			}
			return ko;
		}
		if (_language != AppLanguage.En)
		{
			return vi;
		}
		return en;
	}

	public string TranslateUiText(string? source)
	{
		if (string.IsNullOrWhiteSpace(source))
		{
			return source ?? "";
		}
		string text = source.Trim();
		(string, string, string)[] uiTexts = UiTexts;
		for (int i = 0; i < uiTexts.Length; i++)
		{
			(string, string, string) tuple = uiTexts[i];
			if (text.Equals(tuple.Item1, StringComparison.Ordinal) || text.Equals(tuple.Item2, StringComparison.Ordinal) || text.Equals(tuple.Item3, StringComparison.Ordinal))
			{
				return T(tuple.Item1, tuple.Item2, tuple.Item3);
			}
		}
		string text2 = text.Replace("\r\n", "\n").Replace("\r", "\n");
		uiTexts = UiTexts;
		for (int i = 0; i < uiTexts.Length; i++)
		{
			(string, string, string) tuple2 = uiTexts[i];
			if (text2.Equals(tuple2.Item1.Replace("\r\n", "\n").Replace("\r", "\n"), StringComparison.Ordinal) || text2.Equals(tuple2.Item2.Replace("\r\n", "\n").Replace("\r", "\n"), StringComparison.Ordinal) || text2.Equals(tuple2.Item3.Replace("\r\n", "\n").Replace("\r", "\n"), StringComparison.Ordinal))
			{
				return T(tuple2.Item1, tuple2.Item2, tuple2.Item3);
			}
		}
		string text3 = Regex.Replace(text2, "\\s+", " ");
		uiTexts = UiTexts;
		for (int i = 0; i < uiTexts.Length; i++)
		{
			(string, string, string) tuple3 = uiTexts[i];
			string value = Regex.Replace(tuple3.Item1.Replace("\r\n", "\n").Replace("\r", "\n"), "\\s+", " ");
			if (text3.Equals(value, StringComparison.Ordinal))
			{
				return T(tuple3.Item1, tuple3.Item2, tuple3.Item3);
			}
			string value2 = Regex.Replace(tuple3.Item2.Replace("\r\n", "\n").Replace("\r", "\n"), "\\s+", " ");
			if (text3.Equals(value2, StringComparison.Ordinal))
			{
				return T(tuple3.Item1, tuple3.Item2, tuple3.Item3);
			}
			string value3 = Regex.Replace(tuple3.Item3.Replace("\r\n", "\n").Replace("\r", "\n"), "\\s+", " ");
			if (text3.Equals(value3, StringComparison.Ordinal))
			{
				return T(tuple3.Item1, tuple3.Item2, tuple3.Item3);
			}
		}
		return HelpLocalization.TranslateHelpText(source, _language);
	}
}
