# Tổng quan kiến trúc

Solution hiện tại tách giao diện WPF, hợp đồng dùng chung, engine nghiệp vụ, hoạt động tự động hóa và trigger thành các project riêng.

Các project desktop target .NET 10 cho Windows. Giao diện workflow dùng trình soạn thảo danh sách native WPF; FlaUI xử lý UI Automation của ứng dụng Windows và Playwright .NET xử lý trình duyệt.

## Các project chính

| Lớp | Project | Mô tả |
|-----|---------|-------|
| Presentation | AutoMake.App | Ứng dụng WPF, Views, ViewModels, dịch vụ giao diện và tài nguyên theme |
| Contracts | AutoMake.Abstractions | Model, enum và interface dùng chung giữa các project |
| Engine | AutoMake.Core | Workflow engine, xử lý step, project, job, biến và thông báo |
| Automation | AutoMake.Automation | Thực thi desktop/web, nhận diện UI, mạng và giao tiếp thiết bị |
| Triggers | AutoMake.Triggers | Theo dõi thư mục và kích hoạt workflow |

Workflow được render trực tiếp bằng các control WPF trong `AutoMake.App`; không còn canvas Nodify, React hoặc WebView2 cho workflow editor.

## Nguyên tắc thiết kế

- **Hợp đồng dùng chung**: Các thành phần trao đổi qua model và interface trong `AutoMake.Abstractions`.
- **Tách lớp**: Giao diện gọi engine và automation thông qua các project reference.
- **Mở rộng**: Có thể bổ sung executor và trigger mà không đưa logic giao diện vào engine.
