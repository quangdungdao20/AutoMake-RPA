using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;

namespace AutoMake.App.ViewModels;

public class AssistantChatMessage : ObservableObject
{
	private string _text = "";

	public bool IsUser { get; set; }

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Text
	{
		get
		{
			return _text;
		}
		[MemberNotNull("_text")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_text, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Text);
				_text = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Text);
			}
		}
	}
}
