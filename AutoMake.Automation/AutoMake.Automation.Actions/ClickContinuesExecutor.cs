using System.Drawing;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public class ClickContinuesExecutor : MouseExecutorBase
{
	public override StepType SupportedType => StepType.ClickContinues;

	public ClickContinuesExecutor(IDetectionEngine d, IVariableService v)
		: base(d, v)
	{
	}

	protected override void PerformClick(Point p, MouseButton btn)
	{
		MouseExecutorBase.Click(p, btn);
	}
}
