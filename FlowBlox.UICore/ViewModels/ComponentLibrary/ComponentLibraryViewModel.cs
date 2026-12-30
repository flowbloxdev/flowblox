using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Events;
using FlowBlox.UICore.Interfaces;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace FlowBlox.UICore.ViewModels.ComponentLibrary
{
    public sealed class ComponentLibraryViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly IRuntimeStateService _runtimeStateService;
        private readonly Action<Action> _dispatch;
        private bool _disposed;
        private FlowBloxProject _project;
        private string _filterText;
        private bool _isProjectEditingReadOnly;

        public ObservableCollection<ComponentLibraryNodeViewModel> Nodes { get; } = new();
        public RelayCommand ManageExtensionsCommand { get; }
        public event EventHandler ManageExtensionsRequested;

        public ComponentLibraryViewModel() : this(null)
        {
        }

        public ComponentLibraryViewModel(Action<Action> dispatch)
        {
            var context = SynchronizationContext.Current;
            _dispatch = dispatch ?? Shared.Utilities.UiDispatch.Capture(context);
            _runtimeStateService = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            ManageExtensionsCommand = new RelayCommand(() => ManageExtensionsRequested?.Invoke(this, EventArgs.Empty), () => _project != null);
            InitializeProject();
            RefreshLibrary();
            FlowBloxProjectManager.Instance.ProjectChanged += OnProjectChanged;
            if (_runtimeStateService != null)
            {
                _runtimeStateService.StateChanged += RuntimeStateService_StateChanged;
                UpdateProjectEditingReadOnly(_runtimeStateService.IsRuntimeActive || _runtimeStateService.IsExternalProjectEditActive);
            }
        }

        public string FilterText
        {
            get => _filterText;
            set
            {
                if (_filterText == value)
                    return;

                _filterText = value;
                OnPropertyChanged();
                RefreshLibrary();
            }
        }

        public bool IsLibraryEnabled => _project != null && !IsProjectEditingReadOnly;

        public bool IsProjectEditingReadOnly
        {
            get => _isProjectEditingReadOnly;
            private set
            {
                if (_isProjectEditingReadOnly == value)
                    return;

                _isProjectEditingReadOnly = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsLibraryEnabled));
            }
        }

        public void UpdateProjectEditingReadOnly(bool isReadOnly)
        {
            if (_disposed)
                return;

            IsProjectEditingReadOnly = isReadOnly;
            ManageExtensionsCommand.Invalidate();
        }

        private void RuntimeStateService_StateChanged(object? sender, RuntimeStateChangedEventArgs e)
            => _dispatch(() => UpdateProjectEditingReadOnly(e.IsRuntimeActive || e.IsExternalProjectEditActive));

        private static bool TypeMatchesFilter(Type type, string filter)
        {
            if (type == null)
                throw new ArgumentNullException(nameof(type));

            if (string.IsNullOrWhiteSpace(filter))
                return true;

            if (type.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            var displayAttribute = type.GetCustomAttribute<DisplayAttribute>();
            if (displayAttribute == null)
                return false;

            var displayName = FlowBloxResourceUtil.GetDisplayName(displayAttribute, false);
            return !string.IsNullOrEmpty(displayName) &&
                displayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void InitializeProject()
        {
            _project = FlowBloxProjectManager.Instance.ActiveProject;

            if (_project != null)
            {
                _project.ExtensionsReloaded += OnExtensionsReloaded;
                _project.BeforeUnloadExtension += OnBeforeUnloadExtension;
            }

            OnPropertyChanged(nameof(IsLibraryEnabled));
            ManageExtensionsCommand.Invalidate();
        }

        private void OnProjectChanged(object sender, ProjectChangedEventArgs eventArgs)
        {
            DetachProject();
            _project = eventArgs.NewProject;

            if (_project != null)
            {
                _project.ExtensionsReloaded += OnExtensionsReloaded;
                _project.BeforeUnloadExtension += OnBeforeUnloadExtension;
            }

            RefreshLibrary();
            OnPropertyChanged(nameof(IsLibraryEnabled));
            ManageExtensionsCommand.Invalidate();
        }

        private void OnExtensionsReloaded(object sender, EventArgs e)
        {
            _dispatch(RefreshLibrary);
        }

        private void OnBeforeUnloadExtension(object sender, AssemblyLoadContext loadContext)
        {
            var flowBlockTypes = loadContext.Assemblies
                .SelectMany(a => a.GetTypes())
                .Where(t => typeof(BaseFlowBlock).IsAssignableFrom(t))
                .ToHashSet();

            RemoveFlowBlockTypes(Nodes, flowBlockTypes);
        }

        private static void RemoveFlowBlockTypes(ObservableCollection<ComponentLibraryNodeViewModel> nodes, HashSet<Type> flowBlockTypes)
        {
            for (var i = nodes.Count - 1; i >= 0; i--)
            {
                var node = nodes[i];

                if (node.FlowBlock != null && flowBlockTypes.Contains(node.FlowBlock.GetType()))
                {
                    nodes.RemoveAt(i);
                    continue;
                }

                RemoveFlowBlockTypes(node.Children, flowBlockTypes);

                if (!node.IsFlowBlock && node.Children.Count == 0)
                    nodes.RemoveAt(i);
            }
        }

        public void RefreshLibrary()
        {
            if (_disposed)
                return;

            Nodes.Clear();

            if (_project == null)
                return;

            var flowBlocksByCategory = _project.CreateInstances<BaseFlowBlock>(type => TypeMatchesFilter(type, FilterText))
                .GroupBy(fb => fb.GetCategory())
                .ToDictionary(g => g.Key, g => g.ToList());

            var rootCategories = FlowBlockCategory.GetAll()
                .Where(c => c.ParentCategory == null)
                .OrderBy(c => c.DisplayName, StringComparer.CurrentCultureIgnoreCase);

            foreach (var rootCategory in rootCategories)
            {
                var categoryNode = BuildCategoryNodeRecursive(rootCategory, flowBlocksByCategory);
                if (categoryNode != null)
                    Nodes.Add(categoryNode);
            }

            SortNodes(Nodes);
        }

        private ComponentLibraryNodeViewModel BuildCategoryNodeRecursive(FlowBlockCategory category, Dictionary<FlowBlockCategory, List<BaseFlowBlock>> flowBlocksByCategory)
        {
            var categoryNode = new ComponentLibraryNodeViewModel
            {
                DisplayName = category.DisplayName,
                Category = category
            };

            var childCategories = FlowBlockCategory.GetAll()
                .Where(c => c.ParentCategory == category)
                .OrderBy(c => c.DisplayName, StringComparer.CurrentCultureIgnoreCase);

            var hasFlowBlocks = flowBlocksByCategory.TryGetValue(category, out var blocks);
            if (!childCategories.Any() && !hasFlowBlocks)
                return null;

            foreach (var childCategory in childCategories)
            {
                var childNode = BuildCategoryNodeRecursive(childCategory, flowBlocksByCategory);
                if (childNode != null)
                    categoryNode.Children.Add(childNode);
            }

            if (hasFlowBlocks)
            {
                foreach (var block in blocks.OrderBy(FlowBloxComponentHelper.GetDisplayName, StringComparer.CurrentCultureIgnoreCase))
                    categoryNode.Children.Add(CreateFlowBlockNode(block));
            }

            SortNodes(categoryNode.Children);

            return categoryNode.Children.Count == 0 ? null : categoryNode;
        }

        private static void SortNodes(ObservableCollection<ComponentLibraryNodeViewModel> nodes)
        {
            foreach (var node in nodes)
                SortNodes(node.Children);

            var orderedNodes = nodes
                .OrderBy(node => node.IsCategory ? 0 : 1)
                .ThenBy(node => node.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            nodes.Clear();
            foreach (var node in orderedNodes)
                nodes.Add(node);
        }

        private static ComponentLibraryNodeViewModel CreateFlowBlockNode(BaseFlowBlock flowBlock)
        {
            return new ComponentLibraryNodeViewModel
            {
                DisplayName = FlowBloxComponentHelper.GetDisplayName(flowBlock),
                FlowBlock = flowBlock
            };
        }

        private void DetachProject()
        {
            if (_project == null)
                return;

            _project.ExtensionsReloaded -= OnExtensionsReloaded;
            _project.BeforeUnloadExtension -= OnBeforeUnloadExtension;
        }

        public void Dispose()
        {
            _disposed = true;
            FlowBloxProjectManager.Instance.ProjectChanged -= OnProjectChanged;
            if (_runtimeStateService != null)
                _runtimeStateService.StateChanged -= RuntimeStateService_StateChanged;

            DetachProject();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    }
}
