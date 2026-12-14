# Build và Release

Hướng dẫn xây dựng và phát hành phiên bản AutoMake.

## Build

```bash
dotnet build AutoMake.slnx -c Release
```

## Publish

```bash
dotnet publish AutoMake.App\AutoMake.App.csproj -c Release -o ./publish
```

## Cập nhật tự động

Đóng gói toàn bộ nội dung thư mục `publish` thành `AutoMake-win-x64.zip` cho GitHub Releases. Tạo file `AutoMake-win-x64.zip.sha256` chứa SHA-256 (64 ký tự hex); tag release phải là `vX.Y.Z` và version trong `AutoMake.App.csproj` phải trùng. Hai file là assets của release trong repository `quangdungdao20/AutoMake`.

Nếu phát hành qua thư mục nội bộ, dùng tên `AutoMake-vX.Y.Z-win-x64.zip` và `AutoMake-vX.Y.Z-win-x64.zip.sha256`. Settings cho chọn `GitHub`, `Folder` hoặc `Off`. Bản cập nhật tải trước, cài khi người dùng mở ứng dụng lần sau; updater cần quyền ghi vào thư mục cài đặt. File Jobs và cấu hình nằm ngoài thư mục publish không bị thay.

## Release notes

Mỗi phiên bản release cần kèm theo:
- Danh sách tính năng mới.
- Danh sách lỗi đã sửa.
- Hướng dẫn cài đặt hoặc cập nhật.
