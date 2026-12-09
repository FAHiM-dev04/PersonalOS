using System.Windows;
using System.Windows.Controls;
using PersonalOS.Desktop.ViewModels;

namespace PersonalOS.Desktop.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private void SyncPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm && sender is PasswordBox pb)
        {
            vm.SyncPassword = pb.Password;
        }
    }
}
