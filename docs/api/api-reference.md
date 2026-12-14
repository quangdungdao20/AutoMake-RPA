# API Reference

Tài liệu tham khảo các namespace chính trong solution hiện tại.

## `AutoMake.Abstractions`

- `AutoMake.Abstractions.Models`: Model workflow, step, job và dữ liệu trao đổi.
- `AutoMake.Abstractions.Interfaces`: Hợp đồng giữa engine, automation và triggers.
- `AutoMake.Abstractions.Enums`: Các loại step, trạng thái và tùy chọn.

## `AutoMake.Core`

- `AutoMake.Core.Engine`: Điều phối workflow, dispatch step, biến và biểu thức.
- `AutoMake.Core.Logic`: Executor cho nhánh điều kiện, vòng lặp, script, HTTP và thao tác dữ liệu.
- `AutoMake.Core.Jobs`: Queue, scheduler, worker pool và lịch sử chạy.
- `AutoMake.Core.Project`: Lưu/tải workflow và quản lý project.
- `AutoMake.Core.Notifications`: Dịch vụ thông báo.

## `AutoMake.Automation`

- `AutoMake.Automation.Actions`: Executor cho thao tác desktop và dữ liệu.
- `AutoMake.Automation.Detection`: Nhận diện UI, hình ảnh và OCR.
- `AutoMake.Automation.Web`: Tích hợp Playwright.
- `AutoMake.Automation.Network` và `AutoMake.Automation.Serial`: Giao tiếp mạng và serial.

## `AutoMake.Triggers`

- `AutoMake.Triggers`: Dịch vụ theo dõi thư mục và xử lý trigger.
