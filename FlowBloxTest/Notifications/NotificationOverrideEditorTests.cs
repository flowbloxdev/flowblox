using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.FlowBlocks.Calculation;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBloxTest.Notifications;

[STATestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public class NotificationOverrideEditorTests
{
    [TestMethod]
    public void SelectingDeclaredDefaultRemovesTheSavedOverrideAndKeepsSelectionCheckAheadOfItsIcon()
    {
        var block = new MathFlowBlock();
        var notification = MathFlowBlock.MathFlowBlockNotifications.ExpressionEmpty;
        var defaultType = block.GetDefaultNotificationType(notification);
        block.OverrideNotificationType(notification, NotificationType.None);
        var owner = new Window();
        var model = new ManageNotificationOverridesViewModel(block, owner);
        var row = model.Items.Single(item => Equals(item.EnumValue, notification));
        var selector = new SelectionDropDownControl { ItemsSource = row.NotificationTypeChoices };
        selector.SetBinding(SelectionDropDownControl.SelectedValueProperty, new Binding(nameof(row.SelectedNotificationType))
        {
            Source = row,
            Mode = BindingMode.TwoWay,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        var stateChanges = new List<string>();
        row.PropertyChanged += (_, args) => stateChanges.Add(args.PropertyName!);
        var choices = SelectionDropDown.CreateMenu(selector, row.NotificationTypeChoices);
        var defaultIndex = row.NotificationTypeChoices.ToList().FindIndex(item => Equals(item.Value, defaultType));
        var defaultChoice = (MenuItem)choices.Items[defaultIndex];
        Assert.IsNotNull(defaultChoice.Icon);
        Assert.IsFalse(defaultChoice.IsChecked);

        defaultChoice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        Assert.AreEqual(defaultType, row.SelectedNotificationType);
        Assert.IsFalse(row.IsOverridden);
        CollectionAssert.Contains(stateChanges, nameof(row.IsOverridden));
        choices = SelectionDropDown.CreateMenu(selector, row.NotificationTypeChoices);
        defaultChoice = (MenuItem)choices.Items[defaultIndex];
        Assert.IsTrue(defaultChoice.IsChecked);
        Assert.IsNull(defaultChoice.Icon);
        row.SelectedNotificationType = NotificationType.None;
        choices = SelectionDropDown.CreateMenu(selector, row.NotificationTypeChoices);
        defaultChoice = (MenuItem)choices.Items[defaultIndex];
        Assert.IsNotNull(defaultChoice.Icon);
        defaultChoice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        model.SaveCommand.Execute(null);
        Assert.IsFalse(block.HasOverriddenNotifications);
        Assert.AreEqual(defaultType, block.GetCurrentNotificationType(notification));
    }
}
