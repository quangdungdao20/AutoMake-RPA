using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using AutoMake.Abstractions.Licensing;
using AutoMake.App.Services;

namespace AutoMake.App.Views;

public partial class LicenseWindow : Window
{
	private readonly LicenseService _license;
















	private static LocalizationService Loc => LocalizationService.Instance;

	public LicenseWindow(LicenseService license)
	{
		InitializeComponent();
		_license = license;
		TitleText.Text = Loc.T("Kích hoạt bản quyền", "Activate license");
		IntroText.Text = Loc.T("Phần mềm cần kích hoạt bản quyền cho máy này. Gửi mã máy (Machine ID) bên dưới cho nhà cung cấp để nhận License Key.", "This software must be activated for this machine. Send the Machine ID below to the vendor to receive a License Key.");
		MachineIdLabel.Text = Loc.T("MÃ MÁY (MACHINE ID)", "MACHINE ID");
		MachineIdHint.Text = Loc.T("Gắn với máy này — gửi cho nhà cung cấp để được cấp key.", "Bound to this machine — send it to the vendor to get your key.");
		KeyLabel.Text = Loc.T("LICENSE KEY", "LICENSE KEY");
		ExitBtn.Content = Loc.T("Thoát", "Exit");
		ActivateBtn.Content = Loc.T("Kích hoạt", "Activate");
		MachineRegistrationInfo machineRegistrationInfo = _license.GetMachineRegistrationInfo();
		PcNameText.Text = machineRegistrationInfo.PcName;
		IpAddressText.Text = machineRegistrationInfo.IpAddress;
		MacAddressText.Text = machineRegistrationInfo.MacAddress;
		MachineIdBox.Text = _license.GetRegistrationCode();
	}

	private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
	{
		if (e.ChangedButton == MouseButton.Left)
		{
			DragMove();
		}
	}

	private void Copy_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			Clipboard.SetText(MachineIdBox.Text);
		}
		catch
		{
		}
		CopyBtn.ToolTip = Loc.T("Đã copy", "Copied");
	}

	private void Activate_Click(object sender, RoutedEventArgs e)
	{
		if (_license.TryActivate(KeyBox.Text))
		{
			MessageBox.Show(this, Loc.T("Kích hoạt thành công. AutoMake sẽ được mở ngay bây giờ.", "Activation successful. AutoMake will open now."), Loc.T("Kích hoạt thành công", "Activation successful"), MessageBoxButton.OK, MessageBoxImage.Asterisk);
			base.DialogResult = true;
			Close();
		}
		else
		{
			ErrorText.Text = Loc.T("License Key không hợp lệ, không khớp máy hoặc đã được sử dụng trước đó. Hãy tạo key mới.", "The License Key is invalid, does not match this machine, or was already used. Generate a new key.");
			ErrorText.Visibility = Visibility.Visible;
		}
	}

	private void Cancel_Click(object sender, RoutedEventArgs e)
	{
		base.DialogResult = false;
		Close();
	}

}
