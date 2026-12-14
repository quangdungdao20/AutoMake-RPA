# Workflow Designer

Workflow Designer là trình thiết kế workflow WPF dạng danh sách. Mỗi bước được hiển thị thành một thẻ, có thể kéo thả để sắp xếp và chỉnh sửa trong bảng Properties.

## Các vùng làm việc

- **Toolbox**: Chọn hành động hoặc nhóm logic để thêm vào workflow.
- **Tabs**: Mỗi tab là một workflow riêng. Dùng nút `+` để tạo workflow mới; chọn tab để chuyển workflow đang chỉnh sửa.
- **Danh sách bước**: Sắp xếp các bước bằng cách kéo thả.
- **Properties**: Bảng luôn hiển thị ở cạnh phải để chỉnh sửa node đang chọn.

Mở workflow sẽ tạo tab riêng; nếu workflow đó đã mở, ứng dụng chuyển đến tab hiện có. Dấu `*` trên tên tab cho biết có thay đổi chưa lưu. Đóng tab đang có thay đổi sẽ hỏi bạn lưu, bỏ thay đổi hoặc hủy thao tác.

## Luồng điều khiển

Workflow được thực thi theo thứ tự danh sách bước. Các node điều khiển như `If`, `Loop` và `Switch` vẫn dùng marker cấu trúc để xác định nhánh và vòng lặp; không còn thao tác nối node thủ công.

`If` mở nhánh điều kiện; `Else` phân tách nhánh sai; `EndIf` kết thúc cấu trúc. `Loop` và `EndLoop` tạo vòng lặp. `Switch` phân nhánh đến các marker `Case`/`Default`; `EndSwitch` kết thúc khối. Nhãn và màu đường phân biệt các nhánh.

## Thao tác thường dùng

| Thao tác | Mô tả |
|---|---|
| Thêm bước | Kéo một mục từ Toolbox vào danh sách workflow |
| Chọn node | Nhấp node; dùng chọn nhiều node cho thao tác hàng loạt |
| Di chuyển bước | Kéo thẻ bước đến vị trí mới |
| Sắp xếp bước | Kéo thẻ bước đến vị trí mới |
| Xóa node | Chọn node và nhấn `Delete` |
| Hoàn tác / làm lại | `Ctrl+Z` để hoàn tác, `Ctrl+Shift+Z` hoặc `Ctrl+Y` để làm lại |
| Lưu | Nhấn `Ctrl+S` |

Undo/Redo lưu tối đa 100 trạng thái gần nhất của workflow. Khi đang nhập trong ô văn bản, `Ctrl+Z` vẫn hoàn tác nội dung văn bản thay vì thay đổi workflow.

Workflow được lưu dưới dạng JSON. Các trường tọa độ cũ vẫn được giữ khi đọc/ghi để tương thích với workflow đã tạo trước đây, nhưng không còn được dùng trong giao diện.
