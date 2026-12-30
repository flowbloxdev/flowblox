using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.AppWindow.Contents;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components.IO;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels.ManagedObjects;
using NativeWindow = FlowBlox.UICore.Avalonia.Views.PropertyWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeManagedObjectDialogsAsync(Action<bool, string> check, string directory)
    {
        var saveOption = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PropertyWindowSaveButtonSelection);
        var previousSave = saveOption.PersistentValue;
        var fixturePath = Path.Combine(directory, "synthetic-input.xlsx");
        // The workflow configures an XLSX path; it does not execute or parse the file.
        var registry = FlowBloxProjectManager.Instance.ActiveProject.FlowBloxRegistry;
        NativeWindow? parent = null;
        try
        {
            saveOption.PersistentValue = "Save";
            await WaitNativePropertyAsync(() => !_window.IsProjectEditingReadOnly);
            _window.UpdateUI();
            await global::Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, global::Avalonia.Threading.DispatcherPriority.ApplicationIdle);
            var panel = _window.Panels().OfType<ManagedObjectsView>().Single();
            var view = await ActivateNativePanelAsync<ManagedObjectsViewControl>(panel);
            var model = view.ViewModel;
            model.SelectedTypeNode = FlattenManagedTypes(model.TypeNodes).Single(node => node.ManagedObjectType == typeof(FileObject));
            model.AddCommand.Execute(null);
            var managed = await WaitNativeOwnedAsync<NativeWindow>(_window);
            try
            {
                check(ReferenceEquals(managed.Owner, _window) && IsNativeCentered(managed, _window),
                    "ManagedObjects Create opens a native property window owned by and centered over the desktop");
                SetNativePropertyText(managed, nameof(FileObject.Name), "Synthetic hosted XLSX");
                SetNativePropertyText(managed, nameof(FileObject.FilePath), fixturePath);
                ClickNativeSave(managed);
                await WaitNativePropertyAsync(() => !managed.IsVisible);
            }
            finally
            {
                if (managed.IsVisible)
                    managed.Close(false);
            }
            await WaitNativePropertyAsync(() => registry.GetManagedObjects<FileObject>().Any(file => file.Name == "Synthetic hosted XLSX"));
            var offered = registry.GetManagedObjects<FileObject>().Single(file => file.Name == "Synthetic hosted XLSX");
            check(model.ManagedObjects.Any(row => ReferenceEquals(row.ManagedObject, offered)),
                "Saving a file created from ManagedObjects registers it and refreshes the hosted list");

            var reader = registry.CreateFlowBlockUnregistered<FileReaderFlowBlock>();
            registry.Register(reader);
            parent = new NativeWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(reader)) { Width = 1000, Height = 760 };
            parent.Show(_window);
            await WaitNativePropertyAsync(() => parent.GetVisualDescendants().OfType<AssociationControlFactory>().Any());
            var association = parent.GetVisualDescendants().OfType<PropertyEditorHost>()
                .Single(host => host.Editor.Property.Name == nameof(FileReaderFlowBlock.DataSource))
                .GetVisualDescendants().OfType<AssociationControlFactory>().Single();
            InvokeOptionsButton(association.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Link"));
            var selection = await WaitNativeOwnedAsync<MultiValueSelectionDialog>(parent);
            check(ReferenceEquals(selection.Owner, parent) && IsNativeCentered(selection, parent),
                "FileReader Connect opens its native selector centered on the current property window");
            var selector = selection.FindControl<ComboBox>("ValueSelector");
            selector.SelectedItem = selector.ItemsSource.Cast<DisplayItem>().Single(item => item.Value is FileObject file && file.Name == offered.Name);
            InvokeOptionsButton(selection.FindControl<Button>("ConfirmButton"));
            await WaitNativePropertyAsync(() => parent.ViewModel.WorkingCopy is FileReaderFlowBlock copy && copy.DataSource != null);
            check(reader.DataSource == null,
                "Connecting a hosted file changes the FileReader working copy without committing its original");

            InvokeOptionsButton(association.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PropertyAction_Create"));
            var types = await WaitNativeOwnedAsync<MultiValueSelectionDialog>(parent);
            var typeSelector = types.FindControl<ComboBox>("ValueSelector");
            typeSelector.SelectedItem = typeSelector.ItemsSource.Cast<DisplayItem>().Single(item => Equals(item.Value, typeof(FileObject)));
            InvokeOptionsButton(types.FindControl<Button>("ConfirmButton"));
            var child = await WaitNativeOwnedAsync<NativeWindow>(parent);
            try
            {
                check(ReferenceEquals(child.Owner, parent) && IsNativeCentered(child, parent),
                    "Association Create opens the nested property window centered over its immediate owner");
                SetNativePropertyText(child, nameof(FileObject.Name), "Synthetic nested XLSX");
                SetNativePropertyText(child, nameof(FileObject.FilePath), fixturePath);
                SaveNativeOptionsImage(child, Path.Combine(directory, "native-property-managed-child.png"));
                ClickNativeSave(child);
                await WaitNativePropertyAsync(() => !child.IsVisible);
            }
            finally
            {
                if (child.IsVisible)
                    child.Close(false);
            }
            await WaitNativePropertyAsync(() => parent.ViewModel.WorkingCopy is FileReaderFlowBlock copy && copy.DataSource?.Name == "Synthetic nested XLSX");
            check(reader.DataSource == null && parent.ViewModel.IsDirty,
                "Saving a nested managed object links it inside the parent transaction and keeps the original uncommitted");
            parent.Close(false);
            parent = null;
            check(reader.DataSource == null && !registry.GetManagedObjects<FileObject>().Any(file => file.Name == "Synthetic nested XLSX")
                  && registry.GetManagedObjects<FileObject>().Contains(offered),
                "Cancelling FileReader rolls back its nested creation while retaining the separately saved hosted file");
        }
        finally
        {
            parent?.Close(false);
            saveOption.PersistentValue = previousSave;
        }
    }

    private static IEnumerable<ManagedObjectTypeNodeViewModel> FlattenManagedTypes(IEnumerable<ManagedObjectTypeNodeViewModel> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in FlattenManagedTypes(node.Children))
                yield return child;
        }
    }

    private static async Task<T> WaitNativeOwnedAsync<T>(Window owner) where T : Window
    {
        await WaitNativePropertyAsync(() => owner.OwnedWindows.OfType<T>().Any(window => window.IsVisible && window.Bounds.Width > 0));
        var window = owner.OwnedWindows.OfType<T>().Last(window => window.IsVisible);
        window.UpdateLayout();
        return window;
    }

    private static bool IsNativeCentered(Window child, Window owner)
    {
        var childCenterX = child.Position.X + child.Bounds.Width * child.RenderScaling / 2;
        var childCenterY = child.Position.Y + child.Bounds.Height * child.RenderScaling / 2;
        var ownerCenterX = owner.Position.X + owner.Bounds.Width * owner.RenderScaling / 2;
        var ownerCenterY = owner.Position.Y + owner.Bounds.Height * owner.RenderScaling / 2;
        return Math.Abs(childCenterX - ownerCenterX) < 24 && Math.Abs(childCenterY - ownerCenterY) < 24;
    }

    private static void SetNativePropertyText(NativeWindow window, string name, string text)
    {
        var editor = window.GetVisualDescendants().OfType<PropertyEditorHost>().Single(host => host.Editor.Property.Name == name);
        editor.GetVisualDescendants().OfType<TextBox>().First().Text = text;
    }

    private static void ClickNativeSave(NativeWindow window)
    {
        var actions = window.GetVisualDescendants().OfType<PropertyCommitButton>().Single(control => control.Name == "SaveActions");
        var button = actions.GetVisualDescendants().OfType<SplitButton>().Single();
        button.RaiseEvent(new RoutedEventArgs(SplitButton.ClickEvent));
    }
}
