using System.Collections.Generic;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Media;
using FlowBlox.AvaloniaDesktop.Services;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using FlowBlox.AvaloniaDesktop.Persistence.Dashboard;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using Texts = FlowBlox.UICore.Shared.Resources.ProjectLauncherTexts;

namespace FlowBlox.AvaloniaDesktop.ViewModels;

public class ProjectShortcutSection : INotifyPropertyChanged
{
    private double _width = DashboardLayout.DefaultWidth;
    private double _height = DashboardLayout.DefaultHeight;
    private double _maximumWidth = DashboardLayout.MaximumWidth;
    private readonly ObservableCollection<ProjectShortcutItem> _items = new();
    private readonly Action _hide;
    private bool _isVisible = true;

    public ProjectShortcutSection(Action hide = null)
    {
        _hide = hide;
        ResetCommand = new RelayCommand(Reset);
        HideCommand = new RelayCommand(Hide);
    }

    public string TechnicalName { get; set; }
    public string Title { get; set; }
    public IReadOnlyList<ProjectShortcutItem> Items
    {
        get => _items;
        set
        {
            var incoming = value.ToList();
            for (var index = 0; index < incoming.Count; index++)
            {
                var item = incoming[index];
                var existing = _items.FirstOrDefault(candidate => SameProject(candidate, item));
                if (existing == null)
                {
                    _items.Insert(index, item);
                    continue;
                }

                var oldIndex = _items.IndexOf(existing);
                if (oldIndex != index)
                    _items.Move(oldIndex, index);
                if (existing.Name != item.Name || existing.Detail != item.Detail || existing.IconWidth != item.IconWidth)
                    _items[index] = item;
            }
            while (_items.Count > incoming.Count)
                _items.RemoveAt(_items.Count - 1);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowOptions)));
        }
    }
    public ICommand ResetCommand { get; }
    public ICommand HideCommand { get; }
    public virtual bool CanReset => false;
    public bool ShowOptions => _items.Count > 0;
    public virtual void Reset() { }
    public virtual void Hide() => _hide?.Invoke();
    public string OptionsText => FlowBloxResourceUtil.GetLocalizedString("BoxOptions", typeof(Texts));
    public string ResetText => FlowBloxResourceUtil.GetLocalizedString("ResetList", typeof(Texts));
    public string HideText => FlowBloxResourceUtil.GetLocalizedString("HideBox", typeof(Texts));
    public IImage MoreActionsIcon => ProjectShortcutIcons.MoreActions;
    public IImage ClearListIcon => ProjectShortcutIcons.ClearList;
    public IImage HideIcon => ProjectShortcutIcons.Hide;
    public string ResizeWidthText => FlowBloxResourceUtil.GetLocalizedString("ResizeBoxWidth", typeof(Texts));
    public string ResizeHeightText => FlowBloxResourceUtil.GetLocalizedString("ResizeBoxHeight", typeof(Texts));

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible == value)
                return;
            _isVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }
    }

    public double Width
    {
        get => _width;
        set => SetSize(ref _width, value);
    }

    public double Height
    {
        get => _height;
        set => SetSize(ref _height, value);
    }

    public double MaximumWidth
    {
        get => _maximumWidth;
        set => SetSize(ref _maximumWidth, value);
    }

    private void SetSize(ref double storage, double value, [CallerMemberName] string name = null)
    {
        if (storage == value)
            return;
        storage = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public event PropertyChangedEventHandler PropertyChanged;

    private static bool SameProject(ProjectShortcutItem first, ProjectShortcutItem second) =>
        ReferenceEquals(first.Execution, second.Execution)
        && string.Equals(first.Project.ProjectFile, second.Project.ProjectFile, StringComparison.OrdinalIgnoreCase)
        && string.Equals(first.Project.ProjectSpaceGuid, second.Project.ProjectSpaceGuid, StringComparison.OrdinalIgnoreCase)
        && string.Equals(first.Project.ApiEndpoint?.TrimEnd('/'), second.Project.ApiEndpoint?.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
}
