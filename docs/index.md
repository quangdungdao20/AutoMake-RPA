# AutoMake Documentation

Chào mừng bạn đến với hệ thống tài liệu của **AutoMake** – AutoMake được xây dựng trên **.NET 10 + WPF**.

## Giới thiệu

AutoMake là công cụ tự động hóa quy trình làm việc (Robotic Process Automation) giúp bạn thiết kế và thực hiện các quy trình tự động hóa trực quan thông qua Workflow Designer.

### Đặc điểm nổi bật

- **WPF Application** – Giao diện trên .NET 10
- **Workflow Designer** – Kéo thả node để thiết kế quy trình tự động hóa
- **Desktop Automation** – Tự động hóa ứng dụng Windows bằng FlaUI
- **WPF workflow editor** – List-based step editing with drag and drop
- **Browser Automation** – Tự động hóa trình duyệt web
- **Scripting** – Hỗ trợ viết script mở rộng tính năng
- **Modular Architecture** – Tách biệt rõ ràng giữa các lớp

## Bắt đầu nhanh

| Mục | Liên kết |
|-----|----------|
| Cài đặt | [Cài đặt](./manual/installation) |
| Hướng dẫn bắt đầu | [Getting Started](./manual/getting-started) |
| Workflow Designer | [Workflow Designer](./manual/workflow-designer) |
| Kiến trúc | [Tổng quan kiến trúc](./architecture/overview) |
| Phát triển | [Cài đặt môi trường](./development/setup) |
| API Reference | [API Reference](./api/api-reference) |

## Cấu trúc Solution

```
AutoMake/
├── AutoMake.App/          # WPF UI
├── AutoMake.Abstractions/ # Model và interface dùng chung
├── AutoMake.Core/         # Workflow engine và jobs
├── AutoMake.Automation/   # Executor desktop, browser và thiết bị
├── AutoMake.Triggers/     # Dịch vụ trigger
└── docs/                  # Tài liệu
```

---

<div style="margin-top: 2rem; padding-top: 1rem; border-top: 1px solid #eaeaea; font-size: 0.9rem; color: #666;">
  AutoMake AutoMake · Xây dựng với .NET 10 + WPF · Tài liệu bởi VitePress
</div>