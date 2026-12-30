using Avalonia.Controls;
using FlowBlox.UICore.Avalonia.ViewModels;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class EditContentView : Window
{
    public EditContentView(string content, bool enableFieldSelection = false, bool isReadOnly = false)
    {
        InitializeComponent();
        ViewModel = new InnerContentViewModel(() => this)
        {
            ContentText = content,
            EnableFieldSelection = enableFieldSelection,
            IsReadOnly = isReadOnly
        };
        DataContext = ViewModel;
        Title = EditContentTexts.Get("Window_Title");
        BackButton.Click += (_, _) => Close(false);
        SaveButton.Click += (_, _) =>
        {
            if (!ViewModel.IsReadOnly)
                Close(true);
        };
    }

    public InnerContentViewModel ViewModel { get; }
    public string ContentText => ViewModel.ContentText;

    protected override void OnClosed(EventArgs args)
    {
        ViewModel.Dispose();
        base.OnClosed(args);
    }
}
