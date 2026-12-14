# Browser Automation

Tự động hóa các thao tác trên trình duyệt web trong AutoMake.

## Các acción phổ biến

- **Open browser**: Mở trình duyệt với URL chỉ định.
- **Click element**: Nhấn vào một phần tử trên trang web.
- **Fill form**: Điền dữ liệu vào biểu mẫu web.
- **Extract data**: Trích xuất dữ liệu từ bảng hoặc danh sách.
- **Wait for navigation**: Chờ trang web tải hoàn tất.
- **Screenshot**: Chụp ảnh màn hình trình duyệt.

## Cách sử dụng

1. Kéo node **Browser Action** vào Workflow Designer.
2. Chọn loại tác vụ từ danh sách.
3. Cấu hình Selector để định vị phần tử trên trang web.
4. Lưu và chạy workflow.

## Locators

Hỗ trợ nhiều loại Selector: CSS Selector, XPath, ID, Name, Class, Text.

## Ghi lịch sử request của trình duyệt

Đặt `Start Network Capture` trước các bước điều hướng hoặc click, sau đó đặt `Stop Network Capture` để lưu lịch sử. Node bắt request của toàn bộ tab trong browser context của Job, gồm URL, method, loại tài nguyên, header, request/response body (mã hóa Base64), status và lỗi mạng. Khi dừng, file còn chứa snapshot cookie hiện tại, gồm cookie phiên đăng nhập. `Close Browser` cũng tự lưu nếu đang ghi.

Mặc định file được lưu tại `%LOCALAPPDATA%\AutoMake\NetworkCaptures\*.amcapture`; `Stop Network Capture` đặt đường dẫn vào biến `networkCapturePath`. File được mã hóa bằng Windows DPAPI cho tài khoản Windows hiện tại. Dùng `Read Network Capture` với `path={{networkCapturePath}}` để giải mã thành JSON trong biến `networkCaptureJson`. Chỉ đưa biến này vào những workflow được tin cậy; không ghi nó vào log hoặc đưa lên Git.

Mặc định lưu tối đa 10.000 request và 1 MB cho mỗi body; hai giới hạn có thể chỉnh trong node bắt đầu. Những request vượt giới hạn được đếm ở `OmittedEntries`; body bị cắt có cờ `Truncated`. Chỉ bắt lưu lượng sau khi node bắt đầu chạy và chỉ với trình duyệt mà AutoMake điều khiển qua Playwright/CDP; không ghi lại lịch sử trước đó hoặc WebSocket frame. File chỉ giải mã được bằng cùng tài khoản Windows.
