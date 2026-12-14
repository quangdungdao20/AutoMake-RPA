# AutoMake — Sổ tay hướng dẫn

Sổ tay này là tài liệu sử dụng chính thức của AutoMake Desktop. Nhấn nút tài liệu trên thanh tiêu đề để mở tệp này; các chủ đề chi tiết nằm trong cùng thư mục `manual`.

## Bắt đầu nhanh

1. Tạo workflow mới bằng nút **New Workflow** hoặc `Ctrl+N`.
2. Chọn một hành động trong toolbox, sau đó kéo vào vùng thiết kế. Các bước được thực thi theo thứ tự trong danh sách workflow.
3. Chọn từng node để chỉnh sửa tên, tham số và tùy chọn chạy trong bảng thuộc tính.
4. Lưu bằng `Ctrl+S`, rồi nhấn **Run** hoặc `F5`. Dùng **Debug** hoặc `F7` để chạy từng bước; `F6` để dừng.

## Làm việc trên danh sách workflow

- Kéo thẻ bước để sắp xếp; chọn nhiều bước để thao tác hàng loạt.
- Dùng `Ctrl+Z` để hoàn tác và `Ctrl+Shift+Z` hoặc `Ctrl+Y` để làm lại thay đổi workflow.
- Luồng thực thi được suy ra từ thứ tự bước và các marker điều khiển; không có liên kết tùy ý cần kéo tạo.
- `If`, `Else`, `EndIf`, `Loop`, `EndLoop`, `Switch`, `Case`, `Default` và `EndSwitch` xác định cấu trúc nhánh/vòng lặp.
- Chọn bước để xem mô tả và chỉnh sửa tham số trong Properties.

## Chạy và kiểm tra

- **Run** thực thi workflow hiện tại. Theo dõi trạng thái và log trong trang **Run & Monitor**.
- **Debug** cho phép chạy từng bước để kiểm tra dữ liệu và xác định node lỗi.
- Đặt breakpoint hoặc bật/tắt node trong bảng thuộc tính/menu ngữ cảnh.
- Nếu một node lỗi, xem nội dung lỗi trong log trước khi chạy lại. Có thể dùng **Stop** để hủy lần chạy đang hoạt động.

## Quản lý workflow

- `Ctrl+O` mở workflow JSON; `Ctrl+S` lưu thay đổi.
- Đổi tên workflow bằng ô tên ở giữa thanh tiêu đề.
- Dùng chức năng Export trong trình chỉnh sửa để chia sẻ workflow.
- Lưu thường xuyên; dấu chấm cạnh tên workflow cho biết còn thay đổi chưa lưu.

## Giao diện

- Nút biểu tượng mặt trời ở thanh tiêu đề chuyển giữa giao diện tối và sáng. Lựa chọn được lưu trong cài đặt người dùng.
- Nút tài liệu mở sổ tay này bên ngoài ứng dụng. Các hướng dẫn riêng nằm tại:
  - [Workflow Designer](./workflow-designer.md)
  - [Tự động hóa desktop](./desktop-automation.md)
  - [Tự động hóa trình duyệt](./browser-automation.md)
  - [Tham chiếu node](./node-reference.md)
  - [Khắc phục sự cố](./troubleshooting.md)

## Tài liệu bổ sung

- [Cài đặt](./installation.md)
- [Bắt đầu sử dụng](./getting-started.md)
