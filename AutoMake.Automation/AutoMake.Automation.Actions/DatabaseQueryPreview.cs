using System;
using System.Collections.Generic;

namespace AutoMake.Automation.Actions;

public sealed record DatabaseQueryPreview(List<string> Columns, List<List<string?>> Rows, int? AffectedRows, TimeSpan Duration);
