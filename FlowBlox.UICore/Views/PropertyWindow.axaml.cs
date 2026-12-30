using System.ComponentModel;
using Avalonia;
using Avalonia.Media;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Avalonia.Converters;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Provider;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Views;
using NativeModel = FlowBlox.UICore.Avalonia.ViewModels.PropertyView.PropertyViewModel;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Native owner for the shared property transaction workflow.
/// Runtime callers pass their existing editing policy through PropertyWindowArgs.
/// </summary>
public partial class PropertyWindow : Window
{
    private readonly PropertyWindowArgs _args;
    private readonly DispatcherTimer _actionRefresh = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<PropertyCommitButton> _commitButtons = [];
    private bool _busy;
    private bool _closeAfterCommit;
    private bool _closed;

    public PropertyWindow(PropertyWindowArgs args)
    {
        _args = args;
        InitializeComponent();
        ViewModel = new NativeModel();
        // Use the common signature to preserve preselected nested instances as well.
        ((UICore.ViewModels.PropertyView.PropertyViewModelBase)ViewModel).Open(
            args.Target, args.Parent, args.DeepCopy, args.ReadOnly,
            args.PreselectedProperty, args.PreselectedInstance, args.Detached);
        Properties.DataContext = ViewModel;
        ComponentAssistant.EditorEnabledChanged += Assistant_EditorEnabledChanged;
        ComponentAssistant.Configure(this, args, ViewModel);
        Title = HeaderTitle.Text = FlowBloxComponentHelper.GetDisplayName(args.Target);
        Description.Text = FlowBloxComponentHelper.GetDescription(args.Target);
        Description.IsVisible = !string.IsNullOrWhiteSpace(Description.Text);
        HeaderIcon.Source = new CoreImageConverter().Convert(FlowBloxComponentHelper.GetIcon32(args.Target),
            typeof(IImage), null, System.Globalization.CultureInfo.CurrentCulture) as IImage;
        LoadExplanations(args.Target);
        var monitor = new MenuItem { Header = PropertyWindowTexts.Get("TransactionMonitor") };
        monitor.Click += (_, _) => FlowBloxServiceLocator.Instance.GetService<ITransactionMonitorWindowService>()?.Show();
        TransactionMenu.Flyout = new MenuFlyout { ItemsSource = new[] { monitor } };
        var back = new Button { Name = "BackButton", Content = PropertyWindowTexts.Get("Back"), IsCancel = true };
        back.Classes.Add("dialog-action");
        back.Classes.Add("back");
        back.Click += (_, _) => Close(CommitStatus != PropertyWindowCommitStatus.None);
        Footer.Children.Add(back);
        AddCommitButton(false);
        AddCommitButton(true);
        ViewModel.PropertyChanged += ModelChanged;
        ViewModel.ValidationFailed += ValidationFailed;
        FlowBloxRegistryProvider.TransactionsChanged += TransactionsChanged;
        _actionRefresh.Tick += RefreshActions;
        ViewModel.IsDirty = args.IsNew;
        RefreshActions(this, EventArgs.Empty);
    }

    public NativeModel ViewModel { get; }
    public PropertyWindowCommitStatus CommitStatus => ViewModel.CommitStatus;
    public bool CanCommit => !_closed && !_busy && ComponentAssistant.EditorEnabled &&
        !_args.ReadOnly && _args.CanSave && ViewModel.IsDirty;

    private void Assistant_EditorEnabledChanged(object? sender, EventArgs args)
    {
        Properties.IsEnabled = ComponentAssistant.EditorEnabled;
        Footer.IsEnabled = ComponentAssistant.EditorEnabled;
        ActionBar.IsEnabled = ComponentAssistant.EditorEnabled;
        UpdateButtons();
    }

    private void AddCommitButton(bool save)
    {
        var button = new PropertyCommitButton(save, CommitAsync) { IsVisible = _args.CanSave };
        Footer.Children.Add(button);
        _commitButtons.Add(button);
        button.IsEnabled = CanCommit;
    }

    private async Task CommitAsync(bool save, bool withoutVerification)
    {
        if (!CanCommit)
            return;
        _busy = true;
        UpdateButtons();
        try
        {
            var result = save
                ? await ViewModel.SaveAsync(withoutVerification)
                : await ViewModel.ApplyAsync(withoutVerification);
            if (save && result)
            {
                _closeAfterCommit = true;
                Close(true);
            }
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to commit the native property window.", exception);
            await FlowBloxServiceLocator.Instance.GetService<UICore.Interfaces.IFlowBloxMessageBoxService>()
                .ShowMessageBoxAsync(exception.Message, FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Global_ValidationFailed_Title"), FlowBloxMessageBoxTypes.Error);
        }
        finally
        {
            _busy = false;
            UpdateButtons();
        }
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ViewModel.IsDirty))
            return;
        UpdateButtons();
        ScheduleActionsRefresh();
    }

    private void UpdateButtons()
    {
        foreach (var button in _commitButtons)
            button.IsEnabled = CanCommit;
    }

    private void TransactionsChanged(object? sender, EventArgs args) => Dispatcher.UIThread.Post(ScheduleActionsRefresh);

    private void ScheduleActionsRefresh()
    {
        if (_closed)
            return;
        _actionRefresh.Stop();
        _actionRefresh.Start();
    }

    private void RefreshActions(object? sender, EventArgs args)
    {
        _actionRefresh.Stop();
        if (_closed || _args.Target is not IFlowBloxComponent component)
            return;
        ActionBar.Children.Clear();
        foreach (var action in new WorkspaceActionsProvider().GetToolStripItemsForComponent(component))
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            content.Children.Add(new Image
            {
                Width = 16, Height = 16,
                Source = new CoreImageConverter().Convert(action.Icon, typeof(IImage), null,
                    System.Globalization.CultureInfo.CurrentCulture) as IImage
            });
            content.Children.Add(new TextBlock { Text = action.DisplayName });
            var button = new Button { Content = content, Command = action.Command, Margin = new Thickness(3, 0) };
            ToolTip.SetTip(button, action.ToolTip);
            ActionBar.Children.Add(button);
        }
    }

    protected override void OnClosing(WindowClosingEventArgs args)
    {
        if ((_busy || !ComponentAssistant.EditorEnabled) && !_closeAfterCommit)
            args.Cancel = true;
        base.OnClosing(args);
    }

    protected override void OnOpened(EventArgs args)
    {
        base.OnOpened(args);
        Dispatcher.UIThread.Post(() => ShowGuidance(FlowBlox.UICore.PopUp.Provider.ComponentPopupEvent.Open));
    }

    private void ValidationFailed(object? sender, EventArgs args) =>
        ShowGuidance(FlowBlox.UICore.PopUp.Provider.ComponentPopupEvent.ValidationFailed);

    private async void ShowGuidance(FlowBlox.UICore.PopUp.Provider.ComponentPopupEvent popupEvent)
    {
        if (!_closed)
        {
            var service = FlowBloxServiceLocator.Instance.GetService<IComponentGuidanceService>();
            if (service != null)
                await service.ShowAsync(_args.Target, popupEvent);
        }
    }

    protected override void OnClosed(EventArgs args)
    {
        _closed = true;
        _actionRefresh.Stop();
        FlowBloxRegistryProvider.TransactionsChanged -= TransactionsChanged;
        ViewModel.PropertyChanged -= ModelChanged;
        ViewModel.ValidationFailed -= ValidationFailed;
        ComponentAssistant.EditorEnabledChanged -= Assistant_EditorEnabledChanged;
        ComponentAssistant.Dispose();
        ViewModel.Dispose();
        base.OnClosed(args);
    }
}
