using System.Drawing;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public class MouseMoveExecutor : MouseExecutorBase
{
	public override StepType SupportedType => StepType.MouseMove;

	public MouseMoveExecutor(IDetectionEngine d, IVariableService v)
		: base(d, v)
	{
	}

	protected override void PerformClick(Point p, MouseButton btn)
	{
		MouseExecutorBase.MoveTo(p);
	}
}
