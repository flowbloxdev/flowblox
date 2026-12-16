using System;
using System.Collections.Generic;
using System.Linq;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Provider.Registry;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Models;

namespace FlowBlox.AvaloniaDesktop.Providers
{
    public class FlowBloxProjectComponentProvider : IFlowBloxProjectComponentProvider
    {
        private FlowBloxRegistry _currentRegistry;
        private ProjectChangelist _currentChangelist;
        private IReadOnlyCollection<BaseFlowBlock> _selectedFlowBlocks = Array.Empty<BaseFlowBlock>();

        public FlowBloxProjectComponentProvider()
        {
            FlowBloxProjectManager.Instance.ProjectChanged += HandleProjectChanged;
        }

        private void HandleProjectChanged(object sender, ProjectChangedEventArgs eventArgs)
        {
            if (eventArgs.OldProject != null)
                eventArgs.OldProject.State.ExternalWriteBatchCompleted -= ExternalWriteBatchCompleted;
            if (_currentChangelist != null)
                _currentChangelist.Changed -= ChangelistChanged;
            var project = eventArgs.NewProject;
            if (project != null)
            {
                project.State.ExternalWriteBatchCompleted += ExternalWriteBatchCompleted;
                _currentRegistry = project.FlowBloxRegistry;
                _currentChangelist = new ProjectChangelist();
                _currentChangelist.Changed += ChangelistChanged;
            }
            else
            {
                _currentRegistry = null;
                _currentChangelist = null;
            }

            SetSelectedFlowBlocks(Array.Empty<BaseFlowBlock>());
        }

        private void ExternalWriteBatchCompleted(object sender, EventArgs args) => _currentChangelist?.ClearChanges();

        private void ChangelistChanged(object sender, EventArgs args)
        {
            FlowBloxProjectManager.Instance.ActiveProject?.State.NotifyChange(_currentChangelist.ChangeReason);
        }

        public event EventHandler SelectedFlowBlocksChanged;

        public ProjectChangelist GetCurrentChangelist() => _currentChangelist;
        public FlowBloxRegistry GetCurrentRegistry() => _currentRegistry;

        public IReadOnlyCollection<BaseFlowBlock> GetSelectedFlowBlocks() => _selectedFlowBlocks;

        public void SetSelectedFlowBlocks(IEnumerable<BaseFlowBlock> flowBlocks)
        {
            var snapshot = (flowBlocks ?? Enumerable.Empty<BaseFlowBlock>())
                .Where(x => x != null)
                .Distinct()
                .ToList();

            if (_selectedFlowBlocks.SequenceEqual(snapshot))
                return;

            _selectedFlowBlocks = snapshot;
            SelectedFlowBlocksChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}