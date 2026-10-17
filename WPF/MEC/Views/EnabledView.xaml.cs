using System.Windows;
using System.Windows.Controls;

namespace MEC.Views;

/// <summary>
///     Interaction logic for EnabledView.xaml
/// </summary>
public partial class EnabledView : UserControl
{
    public EnabledView()
    {
        InitializeComponent();
    }

    private void UserControl_Unloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is EnabledViewModel viewModel)
            viewModel.Unloaded();
    }
}