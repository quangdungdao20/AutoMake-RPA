# Cấu trúc dự án

## Solution

```
AutoMake.sln
AutoMake.slnx
```

## Các project

| Project | Loại | Framework | Mô tả |
|---------|------|-----------|-------|
| AutoMake.App | WPF Application | net10.0-windows | Giao diện chính, Views và ViewModels |
| AutoMake.Abstractions | Class Library | net10.0-windows | Model, enum và interface dùng chung |
| AutoMake.Core | Class Library | net10.0-windows | Workflow engine, jobs, project và xử lý step |
| AutoMake.Automation | Class Library | net10.0-windows | FlaUI, Playwright .NET, nhận diện UI và giao tiếp thiết bị |
| AutoMake.Triggers | Class Library | net10.0-windows | Theo dõi và kích hoạt workflow |

## Thư mục trong mỗi project

Xem chi tiết tại mỗi thư mục con của từng project trong Solution Explorer.
