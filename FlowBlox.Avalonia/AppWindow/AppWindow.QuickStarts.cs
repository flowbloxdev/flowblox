using FlowBlox.Core.Interfaces;
using System;
using System.Linq;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.AvaloniaDesktop.ViewModels;
using FlowBlox.Core;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.PopUp.Provider;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private readonly MenuEntry _quickStartsMenu = new();
    private Type[] _quickStartTypes = [];

    private void InitializeQuickStartsMenu()
    {
        _quickStartsMenu.Text = FlowBloxResourceUtil.GetLocalizedString("QuickStarts_MenuTitle", typeof(FlowBloxTexts));
        mnItmHelp.DropDownItems.Insert(mnItmHelp.DropDownItems.IndexOf(toolStripSeparator15), _quickStartsMenu);
        UpdateQuickStartsMenu();
    }

    private void UpdateQuickStartsMenu()
    {
        var quickStartService = FlowBloxServiceLocator.Instance.GetService<IQuickStartService>();
        var types = quickStartService?.GetTargetTypes().ToArray() ?? [];
        if (_quickStartTypes.SequenceEqual(types))
            return;

        _quickStartTypes = types;
        _quickStartsMenu.DropDownItems.Clear();
        var definitions = types
            .Select(type => quickStartService.Get(type))
            .Where(definition => definition != null)
            .OrderBy(definition => definition.DisplayName);
        foreach (var definition in definitions)
        {
            var entry = new MenuEntry
            {
                Text = definition.DisplayName,
                Tag = definition.TargetType
            };
            entry.Click += (_, _) => ShowQuickStart(definition.TargetType);
            _quickStartsMenu.DropDownItems.Add(entry);
        }
    }

    private void ShowQuickStart(Type targetType)
    {
        var window = FlowBloxServiceLocator.Instance.GetService<IQuickStartViewService>()?.CreateWindow(targetType);
        if (window != null)
            WpfDialogHost.ShowDialog(window, this);
    }
}
