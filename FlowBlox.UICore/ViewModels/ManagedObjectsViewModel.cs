using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Events;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Provider.Registry;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Models;
using FlowBlox.UICore.Shared.Provider;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Events;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Provider;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels.ManagedObjects;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using FlowBlox.Core.Provider;
using System.IO;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Util.Fields;

namespace FlowBlox.UICore.ViewModels
{
    public sealed class ManagedObjectsViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly Action<Action> _dispatch;
        private readonly IFlowBloxMessageBoxService _messageBoxService;
        private readonly IManagedObjectDialogs? _dialogs;
        private bool _disposed;
        private readonly IRuntimeStateService? _runtimeStateService;

        private FlowBloxRegistry? _registry;
        private FlowBloxProject? _project;
        private readonly Dictionary<IManagedObject, FlowBloxComponentChangeSubscription> _managedObjectChangeSubscriptions = new();

        public ObservableCollection<ManagedObjectTypeNodeViewModel> TypeNodes { get; } = new();

        public ObservableCollection<ManagedObjectEntryViewModel> ManagedObjects { get; } = new();
        public bool HasManagedObjects => ManagedObjects.Count > 0;

        private ManagedObjectTypeNodeViewModel? _selectedTypeNode;
        public ManagedObjectTypeNodeViewModel? SelectedTypeNode
        {
            get => _selectedTypeNode;
            set
            {
                if (ReferenceEquals(_selectedTypeNode, value))
                    return;

                _selectedTypeNode = value;
                OnPropertyChanged();
                RefreshManagedObjects();
                InvalidateCommands();
            }
        }

        private ManagedObjectEntryViewModel? _selectedEntry;
        public ManagedObjectEntryViewModel? SelectedEntry
        {
            get => _selectedEntry;
            set
            {
                if (ReferenceEquals(_selectedEntry, value))
                    return;

                _selectedEntry = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedEntryActions));
                OnPropertyChanged(nameof(HasSelectedEntryActions));
                InvalidateCommands();
            }
        }

        private bool _isReadOnly;
        public bool IsReadOnly
        {
            get => _isReadOnly;
            private set
            {
                if (_isReadOnly == value)
                    return;

                _isReadOnly = value;
                OnPropertyChanged();
                InvalidateCommands();
            }
        }

        public IEnumerable<WorkspaceAction> SelectedEntryActions
            => SelectedEntry?.Actions ?? Enumerable.Empty<WorkspaceAction>();
        public bool HasSelectedEntryActions => SelectedEntry != null && SelectedEntryActions.Any();

        public RelayCommand AddCommand { get; }
        public RelayCommand EditCommand { get; }
        public RelayCommand DeleteCommand { get; }

        public ManagedObjectsViewModel() : this(null)
        {
        }

        public ManagedObjectsViewModel(IManagedObjectDialogs? dialogs, Action<Action>? dispatch = null)
        {
            _dispatch = dispatch ?? Shared.Utilities.UiDispatch.Capture();
            _messageBoxService = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();
            _dialogs = dialogs ?? FlowBloxServiceLocator.Instance.GetService<IManagedObjectDialogs>();
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            ManagedObjects.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasManagedObjects));

            AddCommand = new RelayCommand(AddManagedObject, CanAddManagedObject);
            EditCommand = new RelayCommand(EditSelectedManagedObject, CanEditManagedObject);
            DeleteCommand = new RelayCommand(DeleteSelectedManagedObject, CanDeleteManagedObject);

            FlowBloxProjectManager.Instance.ProjectChanged += ProjectManager_ProjectChanged;
            if (_runtimeStateService != null)
            {
                _runtimeStateService.StateChanged += RuntimeStateService_StateChanged;
                SetProjectEditingReadOnly(_runtimeStateService.IsRuntimeActive || _runtimeStateService.IsExternalProjectEditActive);
            }

            RebindAndRefresh();
        }

        public void SetProjectEditingReadOnly(bool isReadOnly)
        {
            IsReadOnly = isReadOnly;
            // During project shutdown the shell may still propagate runtime state updates.
            // Avoid rebuilding entries/actions against a registry that has already been detached.
            if (_project == null || _registry == null)
            {
                TypeNodes.Clear();
                ManagedObjects.Clear();
                SelectedTypeNode = null;
                SelectedEntry = null;
                return;
            }

            RebuildTypeTree();
            RefreshManagedObjects();
        }

        private void RuntimeStateService_StateChanged(object? sender, RuntimeStateChangedEventArgs e)
            => Dispatch(() => SetProjectEditingReadOnly(e.IsRuntimeActive || e.IsExternalProjectEditActive));

        public void AfterProjectFullyInitialized()
        {
            RebindAndRefresh();
        }

        private void ProjectManager_ProjectChanged(object? sender, ProjectChangedEventArgs e)
        {
            RebindAndRefresh();
        }

        private void RebindAndRefresh()
        {
            Unsubscribe();

            _project = FlowBloxProjectManager.Instance.ActiveProject;
            _registry = _project?.FlowBloxRegistry;
            if (_registry != null)
            {
                _registry.OnManagedObjectAdded += Registry_OnManagedObjectAdded;
                _registry.OnManagedObjectRemoved += Registry_OnManagedObjectRemoved;
                foreach (var managedObject in _registry.GetManagedObjects()
                    .OfType<IManagedObject>()
                    .Where(x => IsSupportedManagedObjectType(x.GetType())))
                {
                    SubscribeManagedObjectChanged(managedObject);
                }
            }

            if (_project != null)
            {
                _project.ExtensionsReloaded += Project_ExtensionsReloaded;
                _project.BeforeUnloadExtension += Project_BeforeUnloadExtension;
            }

            RefreshAll();
        }

        private void Project_ExtensionsReloaded(object? sender, EventArgs e)
        {
            Dispatch(() =>
            {
                RebuildTypeTree();
                RefreshManagedObjects();
            });
        }

        private void Project_BeforeUnloadExtension(object? sender, AssemblyLoadContext loadContext)
        {
            var types = GetTypesFromLoadContext(loadContext)
                .Where(t => typeof(FlowBloxReactiveObject).IsAssignableFrom(t))
                .ToList();

            FlowBloxComponentIconCache.RemoveByTypes(types);
        }

        private void Registry_OnManagedObjectAdded(ManagedObjectAddedEventArgs eventArgs)
        {
            if (eventArgs?.AddedObject is not IManagedObject addedManagedObject ||
                !IsSupportedManagedObjectType(addedManagedObject.GetType()))
                return;

            SubscribeManagedObjectChanged(addedManagedObject);
            Dispatch(() =>
            {
                RebuildTypeTree();
                RefreshManagedObjects();
            });
        }

        private void Registry_OnManagedObjectRemoved(ManagedObjectRemovedEventArgs eventArgs)
        {
            if (eventArgs?.RemovedObject is not IManagedObject removedManagedObject ||
                !IsSupportedManagedObjectType(removedManagedObject.GetType()))
                return;

            UnsubscribeManagedObjectChanged(removedManagedObject);
            Dispatch(() =>
            {
                RebuildTypeTree();
                RefreshManagedObjects();
            });
        }

        private void SubscribeManagedObjectChanged(IManagedObject managedObject)
        {
            if (managedObject == null || _managedObjectChangeSubscriptions.ContainsKey(managedObject))
                return;

            _managedObjectChangeSubscriptions[managedObject] = new FlowBloxComponentChangeSubscription(
                managedObject,
                _ => ManagedObject_ComponentChanged(managedObject));
        }

        private void UnsubscribeManagedObjectChanged(IManagedObject managedObject)
        {
            if (managedObject == null)
                return;

            if (!_managedObjectChangeSubscriptions.Remove(managedObject, out var subscription))
                return;

            subscription.Dispose();
        }

        private void ManagedObject_ComponentChanged(IManagedObject managedObject)
        {
            Dispatch(() =>
            {
                if (managedObject != null && _managedObjectChangeSubscriptions.TryGetValue(managedObject, out var subscription))
                    subscription.Rebind();

                RebuildTypeTree();
                RefreshManagedObjects();
            });
        }

        private void RefreshAll()
        {
            if (!EnsureBoundToActiveProject())
                return;

            RebuildTypeTree();
            RefreshManagedObjects();
            InvalidateCommands();
        }

        private bool EnsureBoundToActiveProject()
        {
            var activeProject = FlowBloxProjectManager.Instance.ActiveProject;
            if (ReferenceEquals(_project, activeProject) &&
                ReferenceEquals(_registry, activeProject?.FlowBloxRegistry))
            {
                return true;
            }

            RebindAndRefresh();
            return false;
        }

        private void RebuildTypeTree()
        {
            if (_project == null || _registry == null)
            {
                TypeNodes.Clear();
                SelectedTypeNode = null;
                return;
            }

            var previouslySelectedType = SelectedTypeNode?.ManagedObjectType;
            var wasAllManagedObjectsRootSelected = SelectedTypeNode?.IsAllManagedObjectsRoot == true;

            var concreteManagedObjectTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(GetLoadableTypes)
                .Where(IsSupportedManagedObjectType)
                .ToList();

            var includedTypes = new HashSet<Type>();
            foreach (var concreteType in concreteManagedObjectTypes)
            {
                var current = concreteType;
                while (current != null && current != typeof(object))
                {
                    if (!typeof(IManagedObject).IsAssignableFrom(current))
                        break;

                    if (current == typeof(FieldElement))
                        break;

                    if (current == typeof(ManagedObject))
                        break;

                    includedTypes.Add(current);

                    current = current.BaseType;
                }
            }

            var nodeByType = new Dictionary<Type, ManagedObjectTypeNodeViewModel>();
            foreach (var type in includedTypes.OrderBy(GetHierarchyDepth).ThenBy(t => t.Name))
            {
                nodeByType[type] = CreateTypeNode(type);
            }

            TypeNodes.Clear();
            var categorizedRootNodes = new List<ManagedObjectTypeNodeViewModel>();
            var uncategorizedRootNodes = new List<ManagedObjectTypeNodeViewModel>();

            foreach (var node in nodeByType.Values)
            {
                var parentType = node.ManagedObjectType.BaseType;
                if (parentType == null || !nodeByType.TryGetValue(parentType, out var parentNode))
                {
                    var isConcreteDirectManagedObject =
                        node.ManagedObjectType.BaseType == typeof(ManagedObject) &&
                        !node.ManagedObjectType.IsAbstract;

                    if (isConcreteDirectManagedObject)
                    {
                        uncategorizedRootNodes.Add(node);
                        continue;
                    }

                    if (node.ManagedObjectType != typeof(ManagedObject))
                        categorizedRootNodes.Add(node);

                    continue;
                }

                parentNode.Children.Add(node);
            }

            var managedObjectsRootNode = new ManagedObjectTypeNodeViewModel(
                typeof(ManagedObject),
                ManagedObjectsTexts.Get("Title"),
                Array.Empty<byte>(),
                canCreateInstance: false,
                isCategoryOnly: false,
                isAllManagedObjectsRoot: true,
                isExpanded: true);

            foreach (var node in categorizedRootNodes.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase))
                managedObjectsRootNode.Children.Add(node);

            foreach (var node in uncategorizedRootNodes.OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase))
                managedObjectsRootNode.Children.Add(node);

            TypeNodes.Add(managedObjectsRootNode);

            var selected = wasAllManagedObjectsRootSelected
                ? TypeNodes.FirstOrDefault(x => x.IsAllManagedObjectsRoot)
                : FindNodeByType(previouslySelectedType)
                ?? TypeNodes.FirstOrDefault(x => !x.IsCategoryOnly)
                ?? TypeNodes.FirstOrDefault();

            if (!ReferenceEquals(SelectedTypeNode, selected))
                SelectedTypeNode = selected;
        }

        private ManagedObjectTypeNodeViewModel CreateTypeNode(Type type)
        {
            var displayName = FlowBloxResourceUtil.GetPluralDisplayName(type);
            var icon = ResolveTypeIcon(type);
            var canCreateInstance = !IsReadOnly && !type.IsAbstract && HasDefaultConstructor(type);

            return new ManagedObjectTypeNodeViewModel(type, displayName, icon, canCreateInstance);
        }

        private static FlowBloxReactiveObject? CreateIconComponent(Type type)
        {
            try
            {
                return Activator.CreateInstance(type) as FlowBloxReactiveObject;
            }
            catch
            {
                return null;
            }
        }

        private byte[] ResolveTypeIcon(Type type)
        {
            if (type.IsAbstract)
                return Array.Empty<byte>();

            return FlowBloxComponentIconCache.GetOrCreateIcon16Png(type, () => CreateIconComponent(type));
        }

        private void RefreshManagedObjects()
        {
            var selectedTypeNode = SelectedTypeNode;
            var selectedType = selectedTypeNode?.ManagedObjectType;
            if (_registry == null || 
                selectedType == null || 
                selectedTypeNode.IsCategoryOnly)
            {
                ManagedObjects.Clear();
                SelectedEntry = null;
                OnPropertyChanged(nameof(SelectedEntryActions));
                OnPropertyChanged(nameof(HasSelectedEntryActions));
                return;
            }

            var selectedObjectRef = SelectedEntry?.ManagedObject;

            List<IManagedObject> items;
            if (selectedTypeNode.IsAllManagedObjectsRoot)
            {
                items = _registry.GetManagedObjects()
                    .OfType<IManagedObject>()
                    .Where(x => IsSupportedManagedObjectType(x.GetType()))
                    .OrderBy(x => x.Name)
                    .ToList();
            }
            else
            {
                items = _registry.GetManagedObjects(selectedType)
                    .OfType<IManagedObject>()
                    .Where(x => IsSupportedManagedObjectType(x.GetType()))
                    .OrderBy(x => x.Name)
                    .ToList();
            }

            ManagedObjects.Clear();
            foreach (var managedObject in items)
            {
                var entry = BuildEntry(managedObject);
                ManagedObjects.Add(entry);
            }

            SelectedEntry = ManagedObjects.FirstOrDefault(x => ReferenceEquals(x.ManagedObject, selectedObjectRef))
                ?? ManagedObjects.FirstOrDefault();

            OnPropertyChanged(nameof(SelectedEntryActions));
            OnPropertyChanged(nameof(HasSelectedEntryActions));
        }

        private ManagedObjectEntryViewModel BuildEntry(IManagedObject managedObject)
        {
            var iconPng = FlowBloxComponentIconCache.GetOrCreateIcon16Png((FlowBloxReactiveObject)managedObject);
            var entry = new ManagedObjectEntryViewModel(managedObject, iconPng)
            {
                Name = managedObject.Name,
                DisplayableProperties = BuildDisplayableProperties(managedObject),
                UsedIn = BuildUsedIn(managedObject)
            };

            foreach (var action in BuildActions(managedObject))
            {
                entry.Actions.Add(action);
            }

            return entry;
        }

        private IEnumerable<WorkspaceAction> BuildActions(IManagedObject managedObject)
        {
            try
            {
                var provider = new WorkspaceActionsProvider();
                return provider.GetToolStripItemsForComponent((IFlowBloxComponent)managedObject, includePropertyWindowOnlyActions: false);
            }
            catch
            {
                return Enumerable.Empty<WorkspaceAction>();
            }
        }

        private string BuildDisplayableProperties(IManagedObject managedObject)
        {
            var noneText = ManagedObjectsTexts.Get("DisplayableProperties_None");
            var propertyNames = managedObject.GetDisplayableProperties()
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Where(x => !string.Equals(x, nameof(IFlowBloxComponent.Name), StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (!propertyNames.Any())
                return noneText;

            var values = new List<string>();
            foreach (var propertyName in propertyNames)
            {
                var property = managedObject.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
                if (property == null)
                    continue;

                var propertyValue = FlowBloxFieldHelper.GetPropertyValueOrSelectedField(managedObject, property);
                var propertyText = FormatDisplayablePropertyValue(propertyValue);
                if (string.IsNullOrWhiteSpace(propertyText))
                    continue;

                var propertyDisplayName = GetPropertyDisplayName(property);
                values.Add($"{propertyDisplayName}: {propertyText}");
            }

            if (!values.Any())
                return noneText;

            return string.Join(", ", values);
        }

        private static string FormatDisplayablePropertyValue(object? propertyValue)
        {
            if (propertyValue == null)
                return string.Empty;

            if (propertyValue is string s)
                return TextHelper.ShortenString(s, 30, true);

            if (propertyValue is Enum e)
                return e.GetDisplayName();

            if (propertyValue is IFlowBloxComponent component)
                return component.Name;

            if (propertyValue is IEnumerable<IFlowBloxComponent> components)
            {
                return string.Join(", ", components.Select(x => x?.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Take(3));
            }

            if (propertyValue is System.Collections.IEnumerable enumerable and not string)
            {
                var values = new List<string>();
                foreach (var item in enumerable)
                {
                    if (item == null)
                        continue;

                    values.Add(item.ToString() ?? string.Empty);
                    if (values.Count >= 3)
                        break;
                }

                return string.Join(", ", values.Where(x => !string.IsNullOrWhiteSpace(x)));
            }

            return propertyValue.ToString() ?? string.Empty;
        }

        private static string GetPropertyDisplayName(PropertyInfo property)
        {
            var displayAttribute = property.GetCustomAttribute<DisplayAttribute>();
            return FlowBloxResourceUtil.GetDisplayName(displayAttribute, false) ?? property.Name;
        }

        private string BuildUsedIn(IManagedObject target)
        {
            var noneText = ManagedObjectsTexts.Get("UsedIn_None");
            if (_registry == null)
                return noneText;

            var usedIn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var originalTarget = _registry.GetOriginalRef(target) as IManagedObject ?? target;

            var flowBlocks = _registry.GetFlowBlocks().ToList();
            foreach (var flowBlock in flowBlocks)
            {
                if (ReferencesTarget(flowBlock, originalTarget))
                    usedIn.Add(flowBlock.Name);
            }

            foreach (var managedObject in _registry.GetManagedObjects()
                .OfType<IManagedObject>()
                .Where(x => IsSupportedManagedObjectType(x.GetType())))
            {
                if (ReferenceEquals(managedObject, target))
                    continue;

                if (ReferencesTarget(managedObject, originalTarget))
                    usedIn.Add(managedObject.Name);
            }

            if (!usedIn.Any())
                return noneText;

            return string.Join(", ", usedIn.OrderBy(x => x));
        }

        private bool ReferencesTarget(IFlowBloxComponent source, IManagedObject originalTarget)
        {
            if (_registry == null)
                return false;

            if (source is BaseFlowBlock flowBlock && flowBlock.DefinedManagedObjects.Any(x => IsSameManagedObject(x, originalTarget)))
                return true;

            return source.GetAssociatedManagedObjects().Any(x => IsSameManagedObject(x, originalTarget));
        }

        private bool IsSameManagedObject(IManagedObject? a, IManagedObject? b)
        {
            if (_registry == null || a == null || b == null)
                return false;

            if (ReferenceEquals(a, b))
                return true;

            var originalA = _registry.GetOriginalRef(a) as IManagedObject ?? a;
            var originalB = _registry.GetOriginalRef(b) as IManagedObject ?? b;
            return ReferenceEquals(originalA, originalB);
        }

        private async void AddManagedObject()
        {
            var selectedType = SelectedTypeNode?.ManagedObjectType;
            var registry = _registry;
            if (registry == null || selectedType == null || _dialogs == null || IsReadOnly)
                return;

            if (!HasDefaultConstructor(selectedType))
            {
                await _messageBoxService.ShowMessageBoxAsync(
                    string.Format(ManagedObjectsTexts.Get("Message_CannotCreateInstance_Description"), selectedType.Name),
                    ManagedObjectsTexts.Get("Message_CannotCreateInstance_Title"),
                    FlowBloxMessageBoxTypes.Warning);
                return;
            }

            if (Activator.CreateInstance(selectedType) is not IManagedObject newManagedObject)
                return;

            registry.PostProcessManagedObjectCreated(newManagedObject);
            var result = await _dialogs.EditAsync(newManagedObject, readOnly: false, isNew: true);
            if (result && !_disposed && !IsReadOnly && ReferenceEquals(registry, _registry))
            {
                registry.RegisterManagedObject(newManagedObject);
            }
        }

        private bool CanAddManagedObject()
            => !IsReadOnly && SelectedTypeNode?.CanCreateInstance == true && _dialogs != null;

        private async void EditSelectedManagedObject()
        {
            var managedObject = SelectedEntry?.ManagedObject;
            if (managedObject == null || _dialogs == null)
                return;

            await _dialogs.EditAsync(managedObject, readOnly: IsReadOnly, isNew: false);
        }

        private bool CanEditManagedObject()
            => SelectedEntry?.ManagedObject != null && _dialogs != null;

        private async void DeleteSelectedManagedObject()
        {
            if (IsReadOnly)
                return;

            var managedObject = SelectedEntry?.ManagedObject;
            var registry = _registry;
            if (registry == null || managedObject == null || _dialogs == null)
                return;

            var report = FlowBloxDeletionHelper.Analyze(registry, managedObject);
            if (!await _dialogs.ConfirmDeleteAsync(report) || _disposed || IsReadOnly || !ReferenceEquals(registry, _registry))
                return;

            var action = FlowBloxDeletionHelper.CreateAction(registry, report);
            action.Invoke();
            FlowBloxServiceLocator.Instance.GetService<IFlowBloxActionHistoryService>()?.RegisterAction(action);
        }

        private bool CanDeleteManagedObject()
            => !IsReadOnly && SelectedEntry?.ManagedObject != null && _dialogs != null;

        private ManagedObjectTypeNodeViewModel? FindNodeByType(Type? type)
        {
            if (type == null)
                return null;

            foreach (var root in TypeNodes)
            {
                var result = FindNodeByTypeRecursive(root, type);
                if (result != null)
                    return result;
            }

            return null;
        }

        private static ManagedObjectTypeNodeViewModel? FindNodeByTypeRecursive(ManagedObjectTypeNodeViewModel node, Type type)
        {
            if (node.ManagedObjectType == type)
                return node;

            foreach (var child in node.Children)
            {
                var result = FindNodeByTypeRecursive(child, type);
                if (result != null)
                    return result;
            }

            return null;
        }

        private static int GetHierarchyDepth(Type type)
        {
            var depth = 0;
            var current = type;
            while (current?.BaseType != null)
            {
                depth++;
                current = current.BaseType;
            }

            return depth;
        }

        private static bool HasDefaultConstructor(Type type)
            => type.GetConstructor(Type.EmptyTypes) != null;

        private static bool IsSupportedManagedObjectType(Type type)
        {
            if (type == null || !type.IsClass || type.IsInterface)
                return false;

            if (!typeof(IManagedObject).IsAssignableFrom(type))
                return false;

            if (typeof(FieldElement).IsAssignableFrom(type))
                return false;

            if (typeof(FlowBloxTestDefinition).IsAssignableFrom(type))
                return false;

            return true;
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null)!;
            }
            catch
            {
                return Enumerable.Empty<Type>();
            }
        }

        private static IEnumerable<Type> GetTypesFromLoadContext(AssemblyLoadContext? loadContext)
        {
            if (loadContext == null)
                return Enumerable.Empty<Type>();

            return loadContext.Assemblies.SelectMany(GetLoadableTypes);
        }

        private void InvalidateCommands()
        {
            AddCommand.Invalidate();
            EditCommand.Invalidate();
            DeleteCommand.Invalidate();
            OnPropertyChanged(nameof(SelectedEntryActions));
            OnPropertyChanged(nameof(HasSelectedEntryActions));
        }

        private void Unsubscribe()
        {
            foreach (var subscription in _managedObjectChangeSubscriptions.Values)
                subscription.Dispose();
            _managedObjectChangeSubscriptions.Clear();

            if (_registry != null)
            {
                _registry.OnManagedObjectAdded -= Registry_OnManagedObjectAdded;
                _registry.OnManagedObjectRemoved -= Registry_OnManagedObjectRemoved;
            }

            if (_project != null)
            {
                _project.ExtensionsReloaded -= Project_ExtensionsReloaded;
                _project.BeforeUnloadExtension -= Project_BeforeUnloadExtension;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            FlowBloxProjectManager.Instance.ProjectChanged -= ProjectManager_ProjectChanged;
            if (_runtimeStateService != null)
                _runtimeStateService.StateChanged -= RuntimeStateService_StateChanged;

            Unsubscribe();
            TypeNodes.Clear();
            ManagedObjects.Clear();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void Dispatch(Action action)
        {
            _dispatch(() =>
            {
                if (!_disposed)
                    action();
            });
        }
    }
}
