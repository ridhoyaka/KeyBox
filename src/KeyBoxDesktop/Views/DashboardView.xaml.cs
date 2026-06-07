using System.Windows.Controls;
using System.Windows.Input;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.ViewModels;

namespace KeyBoxDesktop.Views;

public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();

    private void ListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBox lb && lb.SelectedItem is KeyEntry entry)
        {
            if (DataContext is DashboardViewModel vm)
                vm.SelectEntryCommand.Execute(entry);
        }
    }
}
