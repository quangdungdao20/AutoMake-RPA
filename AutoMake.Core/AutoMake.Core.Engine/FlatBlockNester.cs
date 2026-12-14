using System;
using System.Collections.Generic;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Engine;

public static class FlatBlockNester
{
	public static List<WorkflowStep> Nest(List<WorkflowStep> steps)
	{
		List<WorkflowStep> list = new List<WorkflowStep>(steps.Count);
		for (int i = 0; i < steps.Count; i++)
		{
			WorkflowStep workflowStep = steps[i];
			if (IsOpenForEach(workflowStep))
			{
				int close = FindClose(steps, i + 1, IsOpenForEach, s => s.Type == StepType.EndForEach);
				if (close >= 0)
				{
					WorkflowStep block = workflowStep.ShallowClone();
					block.LoopSteps = steps.Slice(i + 1, close - i - 1);
					list.Add(block);
					i = close;
				}
				else
				{
					list.Add(workflowStep);
				}
			}
			else if (IsOpenRetry(workflowStep))
			{
				int close = FindClose(steps, i + 1, IsOpenRetry, s => s.Type == StepType.EndRetry);
				if (close >= 0)
				{
					WorkflowStep block = workflowStep.ShallowClone();
					block.LoopSteps = steps.Slice(i + 1, close - i - 1);
					list.Add(block);
					i = close;
				}
				else
				{
					list.Add(workflowStep);
				}
			}
			else if (IsOpenLoop(workflowStep))
			{
				int num = FindClose(steps, i + 1, IsOpenLoop, (WorkflowStep s) => s.Type == StepType.EndLoop);
				if (num >= 0)
				{
					WorkflowStep workflowStep2 = workflowStep.ShallowClone();
					int num2 = i + 1;
					workflowStep2.LoopSteps = steps.Slice(num2, num - num2);
					list.Add(workflowStep2);
					i = num;
				}
				else
				{
					list.Add(workflowStep);
				}
			}
			else if (IsOpenIf(workflowStep))
			{
				int num3 = FindClose(steps, i + 1, IsOpenIf, (WorkflowStep s) => s.Type == StepType.EndIf);
				if (num3 >= 0)
				{
					int num4 = FindElse(steps, i + 1, num3);
					WorkflowStep workflowStep3 = workflowStep.ShallowClone();
					int num2 = i + 1;
					workflowStep3.ThenSteps = steps.Slice(num2, ((num4 >= 0) ? num4 : num3) - num2);
					List<WorkflowStep> elseSteps;
					if (num4 < 0)
					{
						elseSteps = new List<WorkflowStep>();
					}
					else
					{
						num2 = num4 + 1;
						elseSteps = steps.Slice(num2, num3 - num2);
					}
					workflowStep3.ElseSteps = elseSteps;
					list.Add(workflowStep3);
					i = num3;
				}
				else
				{
					list.Add(workflowStep);
				}
			}
			else if (workflowStep.Type == StepType.Switch)
			{
				int num5 = FindClose(steps, i + 1, (WorkflowStep s) => s.Type == StepType.Switch, (WorkflowStep s) => s.Type == StepType.EndSwitch);
				int num6 = ((num5 >= 0) ? num5 : steps.Count);
				WorkflowStep workflowStep4 = workflowStep.ShallowClone();
				workflowStep4.ThenSteps = new List<WorkflowStep>();
				int num2 = i + 1;
				List<WorkflowStep> list2 = steps.Slice(num2, num6 - num2);
				for (int num7 = 0; num7 < list2.Count; num7++)
				{
					WorkflowStep workflowStep5 = list2[num7];
					StepType type = workflowStep5.Type;
					if ((uint)(type - 98) > 1u)
					{
						continue;
					}
					WorkflowStep workflowStep6 = workflowStep5.ShallowClone();
					int num8 = num7 + 1;
					int num9 = 0;
					for (; num8 < list2.Count; num8++)
					{
						WorkflowStep workflowStep7 = list2[num8];
						if (workflowStep7.Type == StepType.Switch)
						{
							num9++;
							continue;
						}
						if (workflowStep7.Type == StepType.EndSwitch)
						{
							num9--;
							continue;
						}
						bool flag = num9 == 0;
						if (flag)
						{
							type = workflowStep7.Type;
							bool flag2 = (uint)(type - 98) <= 1u;
							flag = flag2;
						}
						if (flag)
						{
							break;
						}
					}
					num2 = num7 + 1;
					workflowStep6.ThenSteps = Nest(list2.Slice(num2, num8 - num2));
					workflowStep4.ThenSteps.Add(workflowStep6);
					num7 = num8 - 1;
				}
				list.Add(workflowStep4);
				i = num6;
			}
			else if (workflowStep.Type != StepType.EndForEach && workflowStep.Type != StepType.EndRetry)
			{
				StepType type = workflowStep.Type;
				if (((uint)(type - 87) > 2u && (uint)(type - 98) > 2u) || 1 == 0)
				{
					list.Add(workflowStep);
				}
			}
		}
		return list;
	}

	private static bool IsOpenForEach(WorkflowStep step)
	{
		return step.Type == StepType.ForEach && step.LoopSteps.Count == 0;
	}

	private static bool IsOpenRetry(WorkflowStep step)
	{
		return step.Type == StepType.RetryBlock && step.LoopSteps.Count == 0;
	}

	private static bool IsOpenLoop(WorkflowStep s)
	{
		if (s.Type == StepType.Loop || s.Type == StepType.MonitorUntil)
		{
			return s.LoopSteps.Count == 0;
		}
		return false;
	}

	private static bool IsOpenIf(WorkflowStep s)
	{
		if (s.Type == StepType.If && s.ThenSteps.Count == 0)
		{
			return s.ElseSteps.Count == 0;
		}
		return false;
	}

	private static int FindClose(List<WorkflowStep> steps, int from, Func<WorkflowStep, bool> opens, Func<WorkflowStep, bool> closes)
	{
		int num = 0;
		for (int i = from; i < steps.Count; i++)
		{
			if (opens(steps[i]))
			{
				num++;
			}
			else if (closes(steps[i]))
			{
				if (num == 0)
				{
					return i;
				}
				num--;
			}
		}
		return -1;
	}

	private static int FindElse(List<WorkflowStep> steps, int from, int end)
	{
		int num = 0;
		for (int i = from; i < end; i++)
		{
			if (IsOpenIf(steps[i]))
			{
				num++;
			}
			else if (steps[i].Type == StepType.EndIf)
			{
				if (num > 0)
				{
					num--;
				}
			}
			else if (steps[i].Type == StepType.Else && num == 0)
			{
				return i;
			}
		}
		return -1;
	}
}
