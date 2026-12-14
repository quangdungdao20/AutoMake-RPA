# Design a Professional AutoMake Interface Inspired by ElectroNeek

## Project Overview

Design a modern desktop RPA application named **Automake Studio**, inspired by the UI/UX design language and workflow-building experience of ElectroNeek AutoMake.

The application is built using:

- C#
- WPF (.NET)
- MVVM Architecture
- Modern WPF styling and reusable controls

The goal is to create a professional Robotic Process Automation (RPA) development environment, not a simple dashboard.

Do not copy ElectroNeek's logo, proprietary assets, or exact interface. Use it as a design reference and create an original, polished interface.

## 1. Overall Design Language

Create a clean, professional, enterprise-grade desktop application.

Design characteristics:

- Modern automation IDE.
- Minimalist and productivity-focused.
- Light theme as the primary theme.
- White and very light gray surfaces.
- Subtle blue accent color.
- Thin borders and subtle shadows.
- Rounded corners (6–10px).
- Consistent spacing and typography.
- Compact but comfortable controls.
- Avoid excessive gradients, colorful backgrounds, and oversized cards.

The UI should feel similar to a combination of an RPA development environment and a professional IDE.

## 2. Main Application Layout

Create a full-screen desktop application with the following structure:

### A. Top Navigation Bar

Height: approximately 56px.

Include:

- Automake logo and application name.
- Current project name.
- Save button.
- Undo / Redo.
- Run workflow button.
- Debug button.
- Stop execution button.
- Execution status.
- User profile and settings.

Use icons with tooltips.

### B. Left Sidebar – Main Navigation

Width: approximately 220px.

Navigation items:

- Home
- Projects
- Workflows
- Recordings
- Components
- Variables
- Credentials
- Execution History
- Schedules
- Settings

Use clean outline icons.

The active navigation item should have a subtle blue background and accent indicator.

### C. Main Workspace

The main workspace should be the central area of the application.

For the Workflow Designer screen, use a professional visual flow editor.

Divide the workspace into:

**1. Activity Panel (Left)**

Width: approximately 260px.

Contains categorized automation activities:

- Application
- Browser
- Mouse & Keyboard
- Image Recognition
- Window Management
- Files & Folders
- Excel
- Word & PDF
- Data & Variables
- Conditions
- Loops
- Error Handling
- Utilities

Each activity should have:

- Icon
- Activity name
- Short description
- Search functionality
- Expandable categories
- Drag-and-drop support

**2. Workflow Canvas (Center)**

This is the most important part of the interface.

Create a large interactive visual workflow editor with:

- Grid background.
- Zoom in / Zoom out.
- Fit to screen.
- Pan and drag.
- Workflow nodes.
- Connection lines.
- Connection ports.
- Drag-and-drop nodes.
- Node selection.
- Multi-selection.
- Context menu.
- Minimap.

Workflow nodes should have a modern card appearance.

Node structure:

- Activity icon.
- Activity name.
- Short description.
- Configuration status.
- Input/output connectors.
- Success/error status indicators.

Include example nodes:

Start → Open Application → Click Element → Type Text → Wait → Take Screenshot → End.

Support future conditional branches:

- If / Else
- Switch
- For Each
- While
- Try / Catch

**3. Properties Panel (Right)**

Width: approximately 320px.

When a node is selected, display its configuration.

Include:

- Activity name.
- Description.
- Input parameters.
- Output variables.
- Timeout.
- Retry configuration.
- Error handling.
- Advanced settings.

Properties should dynamically change based on the selected node type.

### D. Bottom Panel – Execution Output

Create a collapsible bottom panel.

Tabs:

- Output
- Execution Logs
- Errors
- Variables
- Screenshots

Display:

- Real-time execution logs.
- Timestamp.
- Log level.
- Activity name.
- Execution duration.
- Success / Failed status.

Include a clear and compact terminal-like log viewer.

## 3. Home Dashboard

Create a professional dashboard with:

- Recent projects.
- Recent workflows.
- Total workflows.
- Successful executions.
- Failed executions.
- Recent activity.
- Quick actions.

Quick actions:

- Create New Project.
- Create New Workflow.
- Record Desktop Automation.
- Import Workflow.

Use a clean layout with small statistic cards and a recent-project list.

## 4. Workflow Management

Create a workflow management screen.

Features:

- Workflow list.
- Search.
- Filter by status.
- Create workflow.
- Duplicate workflow.
- Rename workflow.
- Delete workflow.
- Import / Export workflow.

Each workflow item should display:

- Name.
- Description.
- Last modified.
- Last execution.
- Status.

## 5. Desktop Recorder

Create a dedicated desktop recording interface.

Features:

- Start recording.
- Pause recording.
- Stop recording.
- Recording status.
- Captured actions timeline.
- Mouse click recognition.
- Keyboard input recognition.
- Window detection.
- Screenshot preview.
- Edit recorded actions.
- Convert recorded actions into workflow nodes.

The recorder should look like a professional automation recording tool.

## 6. Browser Automation

Prepare a dedicated section for future browser automation.

Features:

- Browser selection.
- Browser session management.
- Web element inspection.
- Locator selection.
- CSS Selector.
- XPath.
- Text-based locator.
- Screenshot preview.
- Browser recording.

## 7. Interaction and UX Requirements

The application must feel like a real desktop IDE.

Implement:

- Resizable panels.
- Collapsible sidebars.
- Drag-and-drop workflow nodes.
- Context menus.
- Keyboard shortcuts.
- Tooltips.
- Modal dialogs.
- Toast notifications.
- Loading indicators.
- Empty states.
- Dark mode support.

All buttons and controls should have meaningful interaction states.

## 8. Architecture and Code Quality

Use WPF with MVVM.

Separate:

- Views
- ViewModels
- Models
- Services
- Controls
- Themes
- Converters
- Resources

Use reusable custom controls.

Keep UI components independent from automation execution logic.

Do not put business logic inside XAML code-behind.

Design the interface so that future automation engines can be integrated without rewriting the UI.

## 9. Final Design Goal

The final result should look and feel like a professional commercial RPA platform inspired by ElectroNeek Studio.

Prioritize:

1. Workflow Designer.
2. Activity Library.
3. Node Properties.
4. Execution Logs.
5. Desktop Recording.
6. Project Management.

The interface should be visually consistent, practical for daily automation development, and scalable for a large number of automation activities.

Do not create a generic admin dashboard. Build an actual RPA development studio.

## 2. Giao diện tham khảo

Đây là những khu vực bạn nên tập trung tham khảo từ ElectroNeek:

[How Does RPA Work? An Explanatory Guide | ElectroNeek](https://images.openai.com/static-rsc-4/xO9VP3gGVdjRqV8gE-CR_mFTYrHZkGPKZfUrZ4zmcnOO9uj-f2Ev1tEjs_I0_hYVHMtVV1a6RIfEv9C-wNsP5RaNRh25MpqDAH5Avl8iAepYPazR7wGTJ82JQxoQLqQcXfCmhFEx-My_7DHWucCjPhTdhJU9I1cjhC8MvbPLGT0?purpose=inline)

Workflow Designer

Khu vực kéo thả và kết nối các node.

[Ten Ways You Can Make Your RPA Developer Life Easier | ElectroNeek](https://images.openai.com/static-rsc-4/SdanxZ7sc7CSxtAhL2avuDskkLLDguFiksyW6zFz-dJwEIn6H3yWoNzZjCE5fj5b4Z-4eRV0t2R9nmAJh4B8vT0Kntm0rUtTmbWjWt5qszivv50lY0MjeaZ4BhXUt2S7A--OD5DSTp6gxUgMVAXSAj5UVluhjZ4fn9go-MPZ2jg?purpose=inline)

Activity Library

Danh sách các hoạt động tự động hóa.

[electroNeek — обзор сервиса | Startpack](https://images.openai.com/static-rsc-4/y5wG-gS1TVXE6S-3Gkrh9Ux-AXMjBhbIC6ljiUacOGTnpj48NWM-94aMTC2ChUjt2tk-3yaOtxC_b3BWFDBF0PZ2p_exrsY1QURz-UcJ5R8XxRRmO8m5w4YEm-GAdQZmOoM1RcmNFAAvfGE_3HWDAfLHK0gL_tnNzulpKl18_J0?purpose=inline)

Node Properties

Cấu hình chi tiết từng hoạt động.

[How-tos: Excel](https://images.openai.com/static-rsc-4/s63m1hwBMSFqCL-vC4Ln4fqyT3C29km-Q-ISDbxRjpEHuSggDwYK_D_XR7BlLErRmfYvZL1_jexTV_qRIEY5VJrSb0JH1D4tV8Cs3ssRTXcCzGwRufuZ0soDC_9mBYH4NXWCfxYoSuSJSxpacxYSq4WAwpJRnwGwZr76MvPmF8Y?purpose=inline)

Execution & Debugger

Theo dõi quá trình chạy và debug.

## 3. Bố cục tôi đề xuất cho Automake

[PIX RPA: precios, funciones y opiniones](https://images.openai.com/static-rsc-4/QpQ88o6bSzmaaWf6PtZl_5MZ-CYg6T0f474XQhvZFZHtRlp7x62HAgN8Ngf92E0aq0H4twoyi4IT5nM87NGdqGLt98vHzPaCWXyqEwkCh5FN_AYmIcyNLaQJOquJvSa8MDW2BK7ClzjL5EKfSDKVaw4t4ZNFVJSoWzJhU0tSDNQ?purpose=inline)

[comparasoftware.com](https://www.comparasoftware.com/pix-rpa?utm_source=chatgpt.com)

Tôi khuyên bạn nên giữ cấu trúc 5 khu vực:

| Khu vực           | Chức năng                     |
| ----------------- | ----------------------------- |
| Topbar            | Project, Save, Run, Debug     |
| Sidebar           | Điều hướng chính              |
| Activities        | Thư viện node                 |
| Canvas            | Thiết kế workflow             |
| Properties + Logs | Cấu hình và theo dõi thực thi |

Một quyết định kiến trúc quan trọng: Với Automake, hãy thiết kế giao diện Workflow Designer độc lập với Engine. Sau này bạn có thể tích hợp:

- Desktop Engine: C# / WPF.
- Browser Engine: Playwright.
- Recorder: Ghi nhận thao tác chuột, bàn phím và trình duyệt.
- Code Generator: Chuyển workflow thành mã thực thi.
- AI Assistant: Hỗ trợ tạo workflow từ mô tả ngôn ngữ tự nhiên.

Như vậy, bạn không phải xây dựng lại giao diện khi bổ sung Browser Automation vào Desktop Automation.

Lời khuyên: Hãy ưu tiên làm thật tốt màn hình Workflow Designer trước. Đây sẽ là trái tim của Automake Studio.