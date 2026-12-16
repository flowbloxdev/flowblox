using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Selection.StartEndPatternSelector;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Selection
{
    [Display(Name = "StartEndPatternSelectorFlowBlock_DisplayName", Description = "StartEndPatternSelectorFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
    [FlowBloxSpecialExplanation("StartEndPatternSelectorFlowBlock_SpecialExplanation_HierarchicalParsing", Icon = SpecialExplanationIcon.Information)]
    [FlowBloxSpecialExplanation("StartEndPatternSelectorFlowBlock_SpecialExplanation_PatternEntryBehavior", Icon = SpecialExplanationIcon.Information)]
    public class StartEndPatternSelectorFlowBlock : BasePipeFlowBlock
    {
        [Display(Name = "StartEndPatternSelectorFlowBlock_StartEndPatterns", Description = "StartEndPatternSelectorFlowBlock_StartEndPatterns_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        [FlowBloxDataGrid(IsMovable = true)]
        public ObservableCollection<StartEndPattern> StartEndPatterns { get; set; }

        private static readonly SKColor SelectorIconColor = new SKColor(100, 181, 212);

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.selection_search, 16, SelectorIconColor);
        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.selection_search, 32, SelectorIconColor);

        public StartEndPatternSelectorFlowBlock() : base()
        {
            StartEndPatterns = new ObservableCollection<StartEndPattern>();
        }

        public override FlowBlockCategory GetCategory() => FlowBlockCategory.Selection;

        public override List<string> GetDisplayableProperties()
        {
            var properties = base.GetDisplayableProperties();

            return properties;
        }

        public override bool Execute(BaseRuntime runtime, object data)
        {
            return Invoke(runtime, data, () =>
            {

                if (StartEndPatterns == null || StartEndPatterns.Count == 0)
                {
                    CreateNotification(runtime, StartEndPatternSelectorNotifications.NoStartEndPatternsSpecified);
                    GenerateResult(runtime);
                    return;
                }

                string content = InputField.StringValue;

                List<string> results = new List<string>()
                {
                    content
                };

                string lastStartPattern = null;
                string lastEndPattern = null;
                var reportedNoMatchesDetails = false;
                foreach (var startEndPattern in StartEndPatterns)
                {
                    var startPattern = startEndPattern.Resolve(owner => owner.StartPattern);
                    var endPattern = startEndPattern.Resolve(owner => owner.EndPattern);
                    lastStartPattern = startPattern;
                    lastEndPattern = endPattern;
                    if (string.IsNullOrWhiteSpace(endPattern))
                        endPattern = null;

                    results = PatternSelector.SelectPatternFromContext(results, startPattern, endPattern, true);
                    runtime.Report($"Found {results.Count} results for pattern combination \"{startEndPattern.StartPattern}\" and \"{startEndPattern.EndPattern}\"");

                    if (startEndPattern.Resolve(x => x.Index) != null)
                    {
                        if (results.Count > startEndPattern.Resolve(x => x.Index))
                        {
                            results = new List<string>()
                        {
                            results.ElementAt(startEndPattern.Resolve(x => x.Index).Value)
                        };
                            runtime.Report($"Selected index {startEndPattern.Resolve(x => x.Index).Value} of {results.Count} results.");
                        }
                        else
                        {
                            var resultCount = results.Count;
                            results = new List<string>();
                            ReportNotificationDetails(runtime, StartEndPatternSelectorNotifications.ReturnedNoMatches,
                                $"Index {startEndPattern.Resolve(x => x.Index).Value} is out of range at {resultCount} results.");
                            reportedNoMatchesDetails = true;
                        }
                    }

                }

                var lastPattern = StartEndPatterns.LastOrDefault();
                results = ApplyReturnOptions(results, lastPattern?.Resolve(x => x.ReturnOptions), lastStartPattern, lastEndPattern);

                if (results.Count == 0)
                    CreateNotification(runtime, StartEndPatternSelectorNotifications.ReturnedNoMatches, report: !reportedNoMatchesDetails);

                GenerateResult(runtime, results);
            });
        }

        public override List<Type> NotificationTypes
        {
            get
            {
                var notificationTypes = base.NotificationTypes;
                notificationTypes.Add(typeof(StartEndPatternSelectorNotifications));
                return notificationTypes;
            }
        }

        public enum StartEndPatternSelectorNotifications
        {
            [FlowBloxNotification(NotificationType = NotificationType.Warning)]
            [Display(Name = "No start/end patterns specified.")]
            NoStartEndPatternsSpecified,

            [FlowBloxNotification(NotificationType = NotificationType.Warning)]
            [Display(Name = "The pattern selector returned no matches.")]
            ReturnedNoMatches
        }

        private static List<string> ApplyReturnOptions(
            IEnumerable<string> values,
            StartEndPatternReturnOptions? returnOptions,
            string startPattern,
            string endPattern)
        {
            if (returnOptions == null)
                return values.ToList();

            return returnOptions.Value switch
            {
                StartEndPatternReturnOptions.StartPattern => values
                    .Select(val => string.Concat(startPattern, val))
                    .ToList(),
                StartEndPatternReturnOptions.EndPattern => values
                    .Select(val => string.Concat(val, endPattern))
                    .ToList(),
                StartEndPatternReturnOptions.StartAndEndPattern => values
                    .Select(val => string.Concat(startPattern, val, endPattern))
                    .ToList(),
                _ => values.ToList()
            };
        }
    }
}

