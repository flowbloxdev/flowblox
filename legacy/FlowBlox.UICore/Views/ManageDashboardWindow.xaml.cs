using System.Collections.Generic;
using System.Windows;
using FlowBlox.UICore.Models.Dashboard;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.Views;

public partial class ManageDashboardWindow : MetroWindow
{
    public ManageDashboardWindow(IReadOnlyList<DashboardSectionVisibility> sections)
    {
        InitializeComponent();
        DataContext = sections;
    }

    private void Back_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
