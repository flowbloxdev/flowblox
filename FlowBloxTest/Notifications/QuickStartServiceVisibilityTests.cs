using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Util;
using FlowBlox.UICore.PopUp.Provider;
using NSubstitute;

namespace FlowBloxTest.Notifications;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class QuickStartServiceVisibilityTests
{
    [TestMethod]
    public void MetadataUpdate_PreservesExistingCompletionAndControlsAutomaticOpening()
    {
        var options = FlowBloxOptions.GetOptionInstance();
        var optionKey = "PopUp.UnitTest." + Guid.NewGuid().ToString("N");
        var directory = Path.Combine(Path.GetTempPath(), "FlowBloxQuickStartTests", Guid.NewGuid().ToString("N"));
        var previousDirectory = GlobalPaths.UserDataDirectory;
        var provider = Substitute.For<IComponentPopupProvider>();
        provider.TargetType.Returns(typeof(QuickStartServiceVisibilityTests));
        provider.PopupEvent.Returns(QuickStartEvent.Open);
        provider.IsQuickStart.Returns(true);
        provider.DisplayMode.Returns(QuickStartDisplayMode.OnFirstUse);
        provider.OptionKey.Returns(optionKey);
        provider.CanShowFor(Arg.Any<object>(), QuickStartEvent.Open).Returns(true);
        provider.CreateQuickStart().Returns(new QuickStartDefinition(
            typeof(QuickStartServiceVisibilityTests), "Setup", [], QuickStartDisplayMode.OnFirstUse));
        var option = new OptionElement(optionKey, bool.TrueString, "Synthetic completed onboarding", OptionElement.OptionType.Boolean);
        options.OptionCollection[optionKey] = option;
        GlobalPaths.UseUserDataDirectory(directory);
        var quickStartService = new QuickStartService([provider]);

        try
        {
            var hiddenSnapshot = quickStartService.Get(typeof(QuickStartServiceVisibilityTests));
            Assert.IsFalse(hiddenSnapshot.Metadata.Visible);
            Assert.IsNull(quickStartService.GetForAutomaticDisplay(this));
            provider.DidNotReceive().CreateDefinition(Arg.Any<object>());
            Assert.IsFalse(File.Exists(GlobalPaths.GlobalConfigurationXml), "Reading a guide must not persist state.");

            Assert.IsTrue(quickStartService.UpdateMetadata(typeof(QuickStartServiceVisibilityTests), new QuickStartMetadata { Visible = true }));
            Assert.IsFalse(option.GetValueBoolean());
            Assert.IsTrue(File.Exists(GlobalPaths.GlobalConfigurationXml));
            Assert.IsTrue(quickStartService.Get(typeof(QuickStartServiceVisibilityTests))!.Metadata.Visible);
            Assert.IsFalse(hiddenSnapshot.Metadata.Visible, "Returned definitions are snapshots, not shared user-state objects.");

            Assert.IsTrue(quickStartService.UpdateMetadata(typeof(QuickStartServiceVisibilityTests), new QuickStartMetadata { Visible = false }));
            Assert.IsTrue(option.GetValueBoolean());
            Assert.IsFalse(new QuickStartService([provider]).Get(typeof(QuickStartServiceVisibilityTests)).Metadata.Visible);
            Assert.IsFalse(quickStartService.UpdateMetadata(typeof(string), new QuickStartMetadata { Visible = false }));
        }
        finally
        {
            options.OptionCollection.Remove(optionKey);
            GlobalPaths.UseUserDataDirectory(previousDirectory);
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void OnDemandPolicy_SuppressesAutomaticRenderingWithoutSuppressingContent()
    {
        var provider = Substitute.For<IComponentPopupProvider>();
        provider.TargetType.Returns(typeof(QuickStartServiceVisibilityTests));
        provider.PopupEvent.Returns(QuickStartEvent.Open);
        provider.IsQuickStart.Returns(true);
        provider.DisplayMode.Returns(QuickStartDisplayMode.OnFirstUse);
        provider.DisplayMode.Returns(QuickStartDisplayMode.OnDemand);
        provider.CanShowFor(Arg.Any<object>(), QuickStartEvent.Open).Returns(true);
        provider.CreateQuickStart().Returns(new QuickStartDefinition(
            typeof(QuickStartServiceVisibilityTests), "On-demand setup", [], QuickStartDisplayMode.OnDemand));
        var quickStartService = new QuickStartService([provider]);

        Assert.IsNull(quickStartService.GetForAutomaticDisplay(this));
        provider.DidNotReceive().CreateDefinition(Arg.Any<object>());
        Assert.IsNotNull(quickStartService.Get(typeof(QuickStartServiceVisibilityTests)));
    }
    [TestMethod]
    public void InstanceGuidance_UsesTheRequestedEventProvider()
    {
        var target = this;
        var openProvider = Substitute.For<IComponentPopupProvider>();
        openProvider.TargetType.Returns(GetType());
        openProvider.PopupEvent.Returns(QuickStartEvent.Open);
        openProvider.IsQuickStart.Returns(true);
        openProvider.CanShowFor(target, QuickStartEvent.Open).Returns(true);
        openProvider.CreateDefinition(target).Returns(new QuickStartDefinition(GetType(), "Open guidance", []));
        var validationProvider = Substitute.For<IComponentPopupProvider>();
        validationProvider.TargetType.Returns(GetType());
        validationProvider.PopupEvent.Returns(QuickStartEvent.ValidationFailed);
        validationProvider.IsQuickStart.Returns(false);
        validationProvider.DisplayMode.Returns(QuickStartDisplayMode.OnFirstUse);
        validationProvider.CanShowFor(target, QuickStartEvent.ValidationFailed).Returns(true);
        validationProvider.CreateDefinition(target).Returns(new QuickStartDefinition(GetType(), "Validation guidance", []));
        var quickStartService = new QuickStartService([openProvider, validationProvider]);

        Assert.AreEqual("Open guidance", quickStartService.Get(target, QuickStartEvent.Open).Title);
        Assert.AreEqual("Validation guidance", quickStartService.GetForAutomaticDisplay(target, QuickStartEvent.ValidationFailed).Title);
        validationProvider.DidNotReceive().CreateQuickStart();
    }

}
