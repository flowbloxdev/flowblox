using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Web;

[Display(Name = "RetrieveDOMFlowBlock_DisplayName", Description = "RetrieveDOMFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public class RetrieveDOMFlowBlock : BaseSingleResultFlowBlock
{
    [Display(Name = "RetrieveDOMFlowBlock_AssociatedWebBrowser", Description = "RetrieveDOMFlowBlock_AssociatedWebBrowser_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [AssociatedFlowBlockResolvable]
    [FlowBloxAssociation(Operations = UIOperations.Link | UIOperations.Unlink)]
    [FlowBloxItemsSource(Method = nameof(GetPossibleWebBrowserFlowBlocks), DisplayMember = nameof(Name))]
    public WebBrowserFlowBlock? AssociatedWebBrowser { get; set; }

    [Range(0, int.MaxValue)]
    [Display(Name = "RetrieveDOMFlowBlock_WaitingTimeMilliseconds", Description = "RetrieveDOMFlowBlock_WaitingTimeMilliseconds_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public int WaitingTimeMilliseconds { get; set; } = 8000;

    public List<WebBrowserFlowBlock> GetPossibleWebBrowserFlowBlocks()
    {
        return FlowBloxRegistryProvider.GetRegistry()
            .GetFlowBlocks<WebBrowserFlowBlock>()
            .ToList();
    }

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.file_eye_outline, 16, SKColors.DeepSkyBlue);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.file_eye_outline, 32, SKColors.DeepSkyBlue);

    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.One;

    public override FlowBlockCategory GetCategory() => FlowBlockCategory.Web;

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(AssociatedWebBrowser));
        properties.Add(nameof(WaitingTimeMilliseconds));
        return properties;
    }

    public override List<Type> NotificationTypes
    {
        get
        {
            var notificationTypes = base.NotificationTypes;
            notificationTypes.Add(typeof(RetrieveDOMNotifications));
            return notificationTypes;
        }
    }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            var browserFlowBlock = AssociatedWebBrowser ?? GetPreviousFlowBlockOnPath<WebBrowserFlowBlock>(this);
            var browser = browserFlowBlock.InternalWebBrowser;

            string content;
            try
            {
                var waitingTimeMilliseconds = this.Resolve(x => x.WaitingTimeMilliseconds);
                if (waitingTimeMilliseconds > 0)
                    Thread.Sleep(waitingTimeMilliseconds);

                content = browser.DOMContent;
            }
            catch (Exception exception)
            {
                ReportNotificationDetails(runtime, RetrieveDOMNotifications.RetrievalFailed,
                    "DOM retrieval failed while reading the active browser document.", exception);
                CreateNotification(runtime, RetrieveDOMNotifications.RetrievalFailed, exception, report: false);
                GenerateResult(runtime);
                return;
            }

            GenerateResult(runtime, content);
        });
    }

    public enum RetrieveDOMNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "DOM retrieval failed")]
        RetrievalFailed
    }
}
