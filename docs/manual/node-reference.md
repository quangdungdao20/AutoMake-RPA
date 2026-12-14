# Node Reference

Danh sách các node có sẵn trong Workflow Designer của AutoMake.

## Desktop Nodes

| Node | Mô tả |
|------|-------|
| Click | Nhấn chuột vào phần tử desktop |
| DoubleClick | Nhấn đúp chuột |
| TypeText | Nhập văn bản |
| PressKey | Nhấn phím bàn phím |
| WaitForElement | Chờ phần tử xuất hiện |
| GetText | Lấy văn bản từ phần tử |

## Browser Nodes

| Node | Mô tả |
|------|-------|
| OpenBrowser | Mở trình duyệt |
| ClickElement | Nhấn phần tử trên web |
| FillForm | Điền biểu mẫu web |
| ExtractData | Trích xuất dữ liệu web |
| WaitForNavigation | Chờ trang tải xong |
| Screenshot | Chụp ảnh màn hình |

## Control Flow Nodes

| Node | Mô tả |
|------|-------|
| If | Rẽ nhánh điều kiện |
| ForEach | Lặp qua danh sách |
| While | Lặp mà điều kiện đúng |
| Delay | Tạm dừng thực thi |

## Database Query: PostgreSQL

Chọn `Database Query` → provider `PostgreSQL`. Nhập `connectionString=Host=localhost;Port=5432` (hoặc chỉ `localhost`), `databaseName=MyDatabase`, `userName=postgres` và mật khẩu ở ô Password; mật khẩu được lưu trong Windows Credential Manager thay vì file Job. Khi máy chủ yêu cầu TLS, thêm `SSL Mode=Require` hoặc chế độ xác minh chứng chỉ phù hợp vào chuỗi kết nối.

Ví dụ `tableName=users` và `sqlCommand=SELECT id, name FROM {{table}}` sẽ đưa kết quả vào biến `dbResult` hoặc bảng dữ liệu theo `resultMode`. Dùng nút `Test Query` để xem tối đa 20 dòng trước khi chạy Job. Không đưa mật khẩu vào `connectionString` trong Job.

## Variable Nodes

| Node | Mô tả |
|------|-------|
| SetVariable | Gán giá trị cho biến |
| GetVariable | Lấy giá trị biến |
