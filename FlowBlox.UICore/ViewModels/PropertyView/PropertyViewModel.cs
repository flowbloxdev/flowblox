using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Validations;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Manager;
using FlowBlox.UICore.Resolver;
using FlowBlox.UICore.Utilities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.ViewModels.PropertyView
{
    public class PropertyViewModelBase : INotifyPropertyChanged, IDisposable
    {
        private FlowBloxTransactionEventHandler _transactionEventHandler;
        private bool _deepCopy;
        private bool _detached;
        private bool _readOnly;
        private bool _isDirty;
        private object _target;
        private object _parent;
        private string _preselectedProperty;
        private object _preselectedInstance;
        private object _transientTarget;
        private TabViewModel _selectedTab;
        private bool _isRestoringTabSelection;
        private readonly Func<object, PropertyControlResolverBase> _createResolver;
        private readonly Action<TabViewModel, PropertyControlViewModel> _focusProperty;
        private readonly Func<IEnumerable<FieldElement>, Task<IReadOnlyList<FieldElement>>> _unusedFieldsFallback;
        private readonly bool _trackModelChanges;
        private readonly Action<Action> _dispatch;
        private bool _disposed;
        protected PropertyControlResolverBase ControlResolver { get; private set; }
        private PropertyViewSchemaResolver _schemaResolver;

        public ObservableCollection<TabViewModel> Tabs { get; }

        public FilteredObservableCollection<TabViewModel> VisibleTabs { get; }

        public PropertyWindowCommitStatus CommitStatus =>
            _transactionEventHandler?.CommitStatus ?? PropertyWindowCommitStatus.None;

        public object WorkingCopy => _transientTarget;

        public object AppendWorkingCopy(object value) => _transactionEventHandler.Append(value);

        public event EventHandler WorkingCopyChanged;

        public async Task RefreshAfterAssistantAsync()
        {
            await ResolveTabsAndRestoreSelectedTab(GetSelectedTabGroupKey());
            IsDirty = true;
        }

        public bool HasActiveTransaction => _transactionEventHandler?.HasActiveTransaction == true;

        public TabViewModel SelectedTab
        {
            get => _selectedTab;
            set
            {
                if (ReferenceEquals(_selectedTab, value))
                    return;

                var tabWasSelected = _selectedTab != null;
                _selectedTab = value;
                OnPropertyChanged();

                if (tabWasSelected && !_isRestoringTabSelection)
                    CloseNestedTransactions();
            }
        }

        public bool IsDirty
        {
            get => _isDirty;
            set
            {
                if (_isDirty != value)
                {
                    _isDirty = value;
                    OnPropertyChanged(nameof(IsDirty));
                }
            }
        }

        protected PropertyViewModelBase(
            Func<object, PropertyControlResolverBase> createResolver,
            Action<TabViewModel, PropertyControlViewModel> focusProperty = null,
            Func<IEnumerable<FieldElement>, Task<IReadOnlyList<FieldElement>>> unusedFieldsFallback = null,
            bool trackModelChanges = true,
            Action<Action> dispatch = null)
        {
            _createResolver = createResolver ?? throw new ArgumentNullException(nameof(createResolver));
            _focusProperty = focusProperty;
            _unusedFieldsFallback = unusedFieldsFallback;
            _trackModelChanges = trackModelChanges;
            _dispatch = dispatch;
            Tabs = new ObservableCollection<TabViewModel>();
            VisibleTabs = new FilteredObservableCollection<TabViewModel>(Tabs, tab => tab.Controls.Any(control => control.IsActive));
        }

        public void Open(
            object target,
            object parent,
            bool deepCopy,
            bool readOnly,
            string preselectedProperty = "",
            object preselectedInstance = null,
            bool detached = false,
            bool nestedTransaction = false)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (target == null)
                throw new ArgumentNullException(nameof(target));

            _deepCopy = deepCopy;
            _detached = detached;
            _readOnly = readOnly;
            _target = target;
            _parent = parent;
            _preselectedProperty = preselectedProperty;
            _preselectedInstance = preselectedInstance;

            if (_transactionEventHandler?.HasActiveTransaction == true)
                throw new InvalidOperationException("The current property view transaction must be completed before another target can be opened.");

            _transactionEventHandler = new FlowBloxTransactionEventHandler(
                _target,
                _deepCopy,
                _detached,
                _readOnly,
                nestedTransaction);
            _transientTarget = _transactionEventHandler.Open();

            _ = ResolveTabsAndPreselectProperty();
        }

        private async Task ResolveTabsAndPreselectProperty()
        {
            await ResolveTabs();
            PreselectProperty();
        }

        private async Task ResolveTabsAndRestoreSelectedTab(string groupKey)
        {
            await ResolveTabs();
            RestoreSelectedTab(groupKey);
        }

        private void PreselectProperty()
        {
            if (!string.IsNullOrEmpty(_preselectedProperty))
                SelectProperty(_preselectedProperty);
        }

        private string GetSelectedTabGroupKey()
            => SelectedTab?.GroupKey;

        private void RestoreSelectedTab(string groupKey)
        {
            if (string.IsNullOrWhiteSpace(groupKey))
                return;

            var tab = Tabs.FirstOrDefault(x =>
                string.Equals(x.GroupKey, groupKey, StringComparison.Ordinal) &&
                x.Controls.Any(control => control.IsActive));

            if (tab == null)
                return;

            _isRestoringTabSelection = true;
            try
            {
                SelectedTab = tab;
            }
            finally
            {
                _isRestoringTabSelection = false;
            }
        }

        private void SelectProperty(string propertyName)
        {
            foreach (var tab in Tabs)
            {
                foreach (var control in tab.Controls)
                {
                    if (control.PropertyName == propertyName)
                    {
                        SelectedTab = tab;
                        _focusProperty?.Invoke(tab, control);

                        return;
                    }
                }
            }
        }

        private async Task ResolveTabs()
        {
            ReleaseSchema();
            _selectedTab = null;
            OnPropertyChanged(nameof(SelectedTab));
            Tabs.Clear();

            try
            {
                ControlResolver = _createResolver(_parent);
                _schemaResolver = new PropertyViewSchemaResolver(ControlResolver, _trackModelChanges, _dispatch);
                var tabs = _schemaResolver.ResolveTabs(_transientTarget, _readOnly, _preselectedInstance).ToList();
                foreach (var tab in tabs)
                    Tabs.Add(tab);
                VisibleTabs.Refresh();
                SubscribeToPropertyViewModelEvents(tabs);
                OnSchemaResolved();
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to resolve property view tabs.", ex);

                await ShowMessageAsync(
                    PropertyViewTexts.Get("ResolveTabsFailed_Message"),
                    PropertyViewTexts.Get("ResolveTabsFailed_Title"));
            }
        }

        private void SubscribeToPropertyViewModelEvents(IEnumerable<TabViewModel> tabViewModels)
        {
            foreach (var propertyControlViewModel in tabViewModels.SelectMany(x => x.Controls))
            {
                SubscribeToPropertyViewModelEvents(propertyControlViewModel);
            }
        }

        private void SubscribeToPropertyViewModelEvents(PropertyControlViewModel propertyControlViewModel)
        {
            propertyControlViewModel.AllowHasChangesUpdate = true;
            propertyControlViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(PropertyControlViewModel.HasChanges) && propertyControlViewModel.HasChanges)
                    this.IsDirty = propertyControlViewModel.HasChanges;
                if (e.PropertyName == nameof(PropertyControlViewModel.IsActive))
                {
                    VisibleTabs.Refresh();
                    if (SelectedTab == null || !VisibleTabs.Contains(SelectedTab))
                        SelectedTab = VisibleTabs.FirstOrDefault();
                }
            };
            Trace.TraceInformation(propertyControlViewModel.PropertyName);
            propertyControlViewModel.AssociationBeforeLink += PropertyControlViewModel_AssociationBeforeLink;
        }

        private void PropertyControlViewModel_AssociationBeforeLink(object? sender, Events.AssociationBeforeLinkEventArgs e)
        {
            if (!_deepCopy)
                return;

            if (_transientTarget is not BaseFlowBlock flowBlock)
                return;

            if (!IsBackReferencedProperty(flowBlock, e.PropertyName))
                return;

            e.LinkedObject = _transactionEventHandler.Append(e.OriginalLinkedObject);
        }

        private static bool IsBackReferencedProperty(BaseFlowBlock flowBlock, string propertyName)
        {
            if (string.IsNullOrWhiteSpace(propertyName))
                return false;

            return flowBlock
                .GetBackReferencedPropertyNames()
                .Contains(propertyName);
        }

        public async Task<bool> SaveAsync(bool withoutVerification = false)
        {
            if (!await PrepareCommitAsync(withoutVerification))
                return false;

            return _transactionEventHandler.Save();
        }

        public async Task<bool> ApplyAsync(bool withoutVerification = false)
        {
            var selectedTabGroupKey = GetSelectedTabGroupKey();
            if (!await PrepareCommitAsync(withoutVerification))
                return false;

            if (!_transactionEventHandler.Apply())
                return false;

            _transientTarget = _transactionEventHandler.WorkingCopy;
            WorkingCopyChanged?.Invoke(this, EventArgs.Empty);
            await ResolveTabsAndRestoreSelectedTab(selectedTabGroupKey);
            IsDirty = false;
            return true;
        }

        private async Task<bool> PrepareCommitAsync(bool withoutVerification = false)
        {
            if (_readOnly)
                return false;

            if (!await PrepareNestedTransactionsAsync(withoutVerification))
                return false;

            if (!withoutVerification)
            {
                ValidateTarget(_transientTarget, out var validationMessages);
                validationMessages.AddRange(GetEditorValidationMessages());
                if (validationMessages.Count > 0)
                {
                    await ShowMessageAsync(string.Join("\n", validationMessages.Distinct()),
                        FlowBloxResourceUtil.GetLocalizedString("Global_ValidationFailed_Title"));
                    OnValidationFailed();
                    return false;
                }
            }

            if (_transientTarget is FlowBloxComponent transientFlowBloxComponent &&
                transientFlowBloxComponent.HasUnusedFieldElements(out var unusedFieldElements))
            {
                var nativeDialogs = Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IUnusedRequiredFieldsDialogService>();
                IReadOnlyList<Core.Models.Components.FieldElement> selectedFieldElements;
                if (nativeDialogs != null)
                {
                    selectedFieldElements = await nativeDialogs.ShowAsync(unusedFieldElements);
                }
                else
                {
                    if (_unusedFieldsFallback == null)
                        throw new InvalidOperationException("The host has no unused-required-fields dialog service.");
                    selectedFieldElements = await _unusedFieldsFallback(unusedFieldElements);
                }
                if (selectedFieldElements == null)
                    return false;
                transientFlowBloxComponent.RemoveRequiredFields(selectedFieldElements);
            }

            return true;
        }

        public void Cancel(bool keepComponent = false)
        {
            CloseNestedTransactions();
            ReleaseSchema();
            _transactionEventHandler?.Rollback();
            _transactionEventHandler = null;

            if (keepComponent)
            {
                Tabs.Clear();

                _readOnly = false;
                _deepCopy = false;
                _detached = false;
                _target = null;
            }
        }

        public virtual void HandleClosing(object sender, CancelEventArgs e)
        {
            CloseNestedTransactions();
            _transactionEventHandler?.Rollback();
            ReleaseSchema();
        }

        public void CloseEmbeddedTransaction()
        {
            CloseNestedTransactions();
            _transactionEventHandler?.CloseEmbeddedTransaction();
        }

        private IEnumerable<IPropertyViewNestedTransaction> GetNestedTransactions() =>
            Tabs.SelectMany(x => x.Controls)
                .Select(x => x.NestedTransaction)
                .Where(x => x != null);

        private async Task<bool> PrepareNestedTransactionsAsync(bool withoutVerification)
        {
            foreach (var nestedTransaction in GetNestedTransactions().Reverse())
            {
                if (!await nestedTransaction.PrepareHostCommitAsync(withoutVerification))
                    return false;
            }

            return true;
        }

        private void CloseNestedTransactions()
        {
            foreach (var nestedTransaction in GetNestedTransactions().Reverse())
                nestedTransaction.Cancel();
        }

        protected virtual IEnumerable<string> GetEditorValidationMessages() => Array.Empty<string>();

        protected virtual void OnSchemaResolved()
        {
        }

        protected virtual void OnSchemaReleasing()
        {
        }

        private void ReleaseSchema()
        {
            OnSchemaReleasing();
            _schemaResolver?.Dispose();
            (ControlResolver as IDisposable)?.Dispose();
            _schemaResolver = null;
            ControlResolver = null;
        }

        private static Task ShowMessageAsync(string message, string title) =>
            FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
                .ShowMessageBoxAsync(message, title, FlowBloxMessageBoxTypes.Error);

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Cancel();
            Tabs.Clear();
            VisibleTabs.Dispose();
        }

        private bool ValidateTarget(object target, out List<string> messages)
        {
            messages = target is FlowBloxReactiveObject reactiveTarget
                ? FlowBloxComponentValidator.Validate(reactiveTarget)
                : new List<string>();
            return messages.Count == 0;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public event EventHandler ValidationFailed;

        protected virtual void OnValidationFailed()
        {
            ValidationFailed?.Invoke(this, EventArgs.Empty);
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
