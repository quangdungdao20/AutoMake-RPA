# Repository Guidelines

## Project Structure & Module Organization

`AutoMake.slnx` contains the .NET 10 Windows solution:

- `AutoMake.App/` — WPF application, views, view models, themes, and UI services.
- `AutoMake.Abstractions/` — shared models, enums, interfaces, and security/licensing contracts.
- `AutoMake.Core/` — workflow engine, jobs, project serialization, scheduling, and notifications.
- `AutoMake.Automation/` — desktop/browser automation, detection, network, serial, and native helpers.
- `AutoMake.Triggers/` — folder-watch and trigger services.
- `docs/` — user, architecture, API, development, and release documentation.

Keep implementation close to its owning project and preserve the existing namespace and folder naming patterns. Put new documentation in the most specific `docs/` subsection.

## Build, Test, and Development Commands

Install the .NET 10 SDK and the Visual Studio .NET Desktop Development workload. From the repository root, use:

```powershell
dotnet restore AutoMake.slnx
dotnet build AutoMake.slnx --configuration Debug
dotnet run --project AutoMake.App/AutoMake.App.csproj
```

Use `Release` instead of `Debug` for release validation. The application targets Windows, so local execution and UI validation require a Windows environment.

## Coding Style & Naming Conventions

Use C# conventions already documented in `docs/development/coding-conventions.md`: four-space indentation, one primary class per file, `PascalCase` for projects, namespaces, types, methods, and public members, `camelCase` for locals and parameters, and `_camelCase` for private fields. Prefer `var` when the type is clear. Add XML documentation to public APIs and concise comments for complex logic. Match existing XAML and MVVM patterns before introducing new abstractions.

## Testing Guidelines

No test project is currently included in the solution. When adding tests, create a clearly named project such as `AutoMake.Core.Tests`, use the repository’s standard .NET test tooling, and document the command here. For changes involving WPF, automation, triggers, or workflows, include focused manual validation steps in the pull request.

## Commit & Pull Request Guidelines

Existing commits use short, imperative descriptions (for example, `Complete WPF dark theme workflow migration`). Follow that style, keep each commit focused, and avoid mixing unrelated formatting changes. Pull requests should explain the behavior change, identify affected projects, link an issue when applicable, list validation commands, and include screenshots or recordings for UI changes. Do not commit secrets, credentials, generated build output, or machine-specific settings.
