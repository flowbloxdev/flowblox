using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.AvaloniaDesktop.Interop;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.AvaloniaDesktop.Persistence.Dashboard;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Models.Dashboard;
using FlowBlox.UICore.Views;
using Texts = FlowBlox.UICore.Resources.ProjectLauncher;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private void InitializeDashboardVisibility()
    {
        var title = FlowBloxResourceUtil.GetLocalizedString("ManageDashboard", typeof(Texts));
        this.FindControl<TextBlock>("ManageDashboardText").Text = title;
        this.FindControl<Image>("ManageDashboardIcon").Source = ProjectShortcutIcons.Dashboard;
        ToolTip.SetTip(this.FindControl<Button>("ManageDashboard"), title);
    }

    private void ManageDashboard_Click(object sender, RoutedEventArgs args)
    {
        var names = new[]
        {
            nameof(Texts.Favorites),
            nameof(Texts.LocalProjects),
            nameof(Texts.RecentProjects),
            nameof(Texts.Examples),
            nameof(Texts.OwnProjects),
            nameof(Texts.Executions)
        };
        var sections = names.Select(name => new DashboardSectionVisibility
        {
            Name = name,
            Title = FlowBloxResourceUtil.GetLocalizedString(name, typeof(Texts)),
            IsVisible = !_shortcutLayout.HiddenSections.Contains(name)
        }).ToList();

        if (WpfDialogHost.ShowDialog(new ManageDashboardWindow(sections), this) == true)
            ApplyHiddenShortcutSections(sections.Where(section => !section.IsVisible).Select(section => section.Name));
    }

    private void HideShortcutBox(string technicalName)
    {
        ApplyHiddenShortcutSections(_shortcutLayout.HiddenSections.Append(technicalName));
    }

    private void ApplyHiddenShortcutSections(IEnumerable<string> names)
    {
        var previous = _shortcutLayout.HiddenSections;
        _shortcutLayout.HiddenSections = names.ToHashSet(StringComparer.Ordinal);
        try
        {
            DashboardLayoutStore.Save(_shortcutLayout);
            foreach (var section in ShortcutSections)
                section.IsVisible = !_shortcutLayout.HiddenSections.Contains(section.TechnicalName);
        }
        catch (Exception exception)
        {
            _shortcutLayout.HiddenSections = previous;
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to save dashboard visibility.", exception);
            DesktopDialogs.Messages.Show(
                string.Format(FlowBloxResourceUtil.GetLocalizedString("Error", typeof(Texts)), exception.Message),
                FlowBloxResourceUtil.GetLocalizedString("Title", typeof(Texts)),
                MessageBoxButtons.Ok, MessageBoxIcon.Error);
        }
    }
}
