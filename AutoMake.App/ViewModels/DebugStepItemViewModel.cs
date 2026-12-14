using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;

namespace AutoMake.App.ViewModels;

public class DebugStepItemViewModel : ObservableObject
{
	private string _stepId = string.Empty;
	private int _number;
	private string _name = string.Empty;
	private string _actionType = string.Empty;
	private string _details = string.Empty;
	private string _status = "Pending";
	private bool _isCurrent;
	private string _duration = string.Empty;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string StepId
	{
		get
		{
			return _stepId;
		}
		[MemberNotNull("_stepId")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_stepId, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StepId);
				_stepId = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StepId);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int Number
	{
		get
		{
			return _number;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_number, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Number);
				_number = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Number);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Name
	{
		get
		{
			return _name;
		}
		[MemberNotNull("_name")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_name, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Name);
				_name = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Name);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ActionType
	{
		get
		{
			return _actionType;
		}
		[MemberNotNull("_actionType")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_actionType, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ActionType);
				_actionType = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ActionType);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Details
	{
		get
		{
			return _details;
		}
		[MemberNotNull("_details")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_details, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Details);
				_details = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Details);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Status
	{
		get
		{
			return _status;
		}
		[MemberNotNull("_status")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_status, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Status);
				_status = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Status);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsCurrent
	{
		get
		{
			return _isCurrent;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isCurrent, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsCurrent);
				_isCurrent = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsCurrent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Duration
	{
		get
		{
			return _duration;
		}
		[MemberNotNull("_duration")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_duration, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Duration);
				_duration = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Duration);
			}
		}
	}
}
