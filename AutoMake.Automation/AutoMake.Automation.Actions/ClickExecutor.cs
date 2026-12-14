using System.Drawing;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public class ClickExecutor : MouseExecutorBase
{
	public override StepType SupportedType => StepType.Click;

	public ClickExecutor(IDetectionEngine d, IVariableService v)
		: base(d, v)
	{
	}

	protected override void PerformClick(Point p, MouseButton btn)
	{
		MouseExecutorBase.Click(p, btn);
	}
}
