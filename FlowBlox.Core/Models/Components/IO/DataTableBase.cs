using SkiaSharp;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using System.ComponentModel.DataAnnotations;
using System.Data;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using Newtonsoft.Json;
using System.Runtime.Serialization;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Models.Components;

namespace FlowBlox.Core.Models.Components.IO
{
    [Display(Name = "TypeNames_DataTable", ResourceType = typeof(FlowBloxTexts))]
    [PluralDisplayName("TypeNames_DataTable_Plural", typeof(FlowBloxTexts))]
    public abstract class DataTableBase : ManagedObject, IReadableTable, IWritableTable
    {
        private BaseRuntime _runtime;
        private FieldElement _legacyHeaderSelectedField;

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.table_large, 16, new SKColor(21, 101, 192));

        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.table_large, 32, new SKColor(21, 101, 192));
        [Required]
        [Display(Name = "PropertyNames_DataSource", ResourceType = typeof(FlowBloxTexts), Order = 0)]
        [FlowBloxAssociation]
        [FlowBloxItemsSource(Method = nameof(GetPossibleDataSources), DisplayMember = nameof(DataObjectBase.Name))]
        public DataObjectBase DataSource { get; set; }

        protected IEnumerable<DataObjectBase> GetPossibleDataSources()
        {
            var registry = FlowBloxRegistryProvider.GetRegistry();
            var dataSources = registry.GetManagedObjects<DataObjectBase>();
            return dataSources;
        }

        [Display(Name = "DataTableBase_UseHeader", Description = "DataTableBase_UseHeader_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        public bool UseHeader { get; set; } = true;

        [Range(0, int.MaxValue)]
        [ActivationCondition(MemberName = nameof(UseHeader), Value = true)]
        [Display(Name = "DataTableBase_HeaderIndex", Description = "DataTableBase_HeaderIndex_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
        public int HeaderIndex { get; set; }

        [JsonProperty("FirstRowHeader")]
        private bool LegacyFirstRowHeader
        {
            set => UseHeader = value;
        }

        [JsonProperty("FirstRowHeader_SelectedField")]
        private FieldElement LegacyFirstRowHeaderSelectedField
        {
            set => _legacyHeaderSelectedField = value;
        }

        [OnDeserialized]
        private void MigrateLegacyHeaderSelection(StreamingContext context)
        {
            var fieldName = GetPropertySelectedFieldName("FirstRowHeader") ??
                            _legacyHeaderSelectedField?.FullyQualifiedName;

            if (!PropertySelectedFieldMap.ContainsKey(nameof(UseHeader)))
                SetPropertySelectedFieldName(nameof(UseHeader), fieldName);

            SetPropertySelectedFieldName("FirstRowHeader", null);
            _legacyHeaderSelectedField = null;
        }

        public override List<string> GetDisplayableProperties()
            => [nameof(Name), nameof(DataSource)];

        public bool CanRead(BaseRuntime runtime = null)
        {
            if (runtime != null)
                _runtime = runtime;

            return DataSource.CanRead();
        }

        protected DataTable ReadWithDiagnostics(Func<DataTable> read, string sourceDescription)
        {
            try
            {
                return read();
            }
            catch (TableHeaderException exception)
            {
                var message = $"{GetType().Name} \"{Name}\", {sourceDescription}: {exception.Message}";
                _runtime?.Report(message, FlowBloxLogLevel.Error);
                throw new InvalidOperationException(message, exception);
            }
        }

        protected void ReportLeadingEmptyRows(int emptyRowCount, string sourceDescription)
        {
            var headerIndex = this.Resolve(table => table.HeaderIndex);
            _runtime?.Report(
                $"{GetType().Name} \"{Name}\": {emptyRowCount} empty row(s) precede content in {sourceDescription}. "
                    + $"HeaderIndex={headerIndex}; row indexes include empty rows.",
                FlowBloxLogLevel.Warning);
        }

        public override void RuntimeStarted(BaseRuntime runtime)
        {
            _runtime = runtime;
            base.RuntimeStarted(runtime);
        }

        public override void RuntimeFinished(BaseRuntime runtime)
        {
            _runtime = null;
            base.RuntimeFinished(runtime);
        }

        public void AddDataSourceChangedListener(Action value)
        {
            DataSource.AddDataSourceChangedListener(value);
        }

        public void RemoveDataSourceChangedListener(Action value)
        {
            DataSource.RemoveDataSourceChangedListener(value);
        }

        public abstract DataTable Read();

        public abstract void Write(DataTable dataTable);
    }
}
