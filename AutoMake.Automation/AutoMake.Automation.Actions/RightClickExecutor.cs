using System.Drawing;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public class RightClickExecutor : MouseExecutorBase
{
	public override StepType SupportedType => StepType.RightClick;

	public RightClickExecutor(IDetectionEngine d, IVariableService v)
		: base(d, v)
	{
	}

	protected override void PerformClick(Point p, MouseButton btn)
	{
		MouseExecutorBase.Click(p, MouseButton.Right);
	}
}
