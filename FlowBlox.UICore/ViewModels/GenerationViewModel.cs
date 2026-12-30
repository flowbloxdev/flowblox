using FlowBlox.Core.Models.FlowBlocks.Base;
using System.Collections.ObjectModel;
using System.ComponentModel;
using FlowBlox.UICore.Models;
using FlowBlox.UICore.Shared.Commands;
using System.Windows.Input;
using FlowBlox.Core.Models.Testing;

namespace FlowBlox.UICore.ViewModels
{
    public abstract class GenerationViewModelBase : INotifyPropertyChanged
    {
        private FlowBloxTestDefinition _testDefinition;
        private BaseFlowBlock _currentFlowBlock;
        private ObservableCollection<RuntimeLog> _runtimeLogs;

        protected GenerationViewModelBase()
        {
            OpenInEditorCommand = new RelayCommand(OpenInEditor);
            RuntimeLogs = new ObservableCollection<RuntimeLog>();
        }

        public ICommand OpenInEditorCommand { get; }

        protected abstract Task ReportErrorAsync(string message);

        protected abstract void OpenLog(RuntimeLog log);

        protected abstract void PostToUi(Action action);

        public FlowBloxTestDefinition TestDefinition
        {
            get => _testDefinition;
            set
            {
                if (_testDefinition != value)
                {
                    _testDefinition = value;
                    OnPropertyChanged(nameof(TestDefinition));
                }
            }
        }

        public BaseFlowBlock CurrentFlowBlock
        {
            get => _currentFlowBlock;
            set
            {
                if (_currentFlowBlock != value)
                {
                    _currentFlowBlock = value;
                    OnPropertyChanged(nameof(CurrentFlowBlock));
                }
            }
        }

        public ObservableCollection<RuntimeLog> RuntimeLogs
        {
            get => _runtimeLogs;
            set
            {
                if (_runtimeLogs != value)
                {
                    _runtimeLogs = value;
                    OnPropertyChanged(nameof(RuntimeLogs));
                }
            }
        }

        public async Task Generate()
        {
            RuntimeLogs.Clear();
            FlowBlockGenerationStrategyExecutor generationStrategyExecutor = new FlowBlockGenerationStrategyExecutor(CurrentFlowBlock);
            generationStrategyExecutor.LogCreated += GenerationStrategyExecutor_LogCreated;

            try
            {
                await Task.Run(() => generationStrategyExecutor.ExecuteGenerationAsync());
            }
            catch (Exception ex)
            {
                await ReportErrorAsync(ex.Message);
            }
            finally
            {
                generationStrategyExecutor.LogCreated -= GenerationStrategyExecutor_LogCreated;
            }
        }

        private void OpenInEditor(object target)
        {
            if (target is RuntimeLog runtimeLog)
                OpenLog(runtimeLog);
        }

        private void GenerationStrategyExecutor_LogCreated(object sender, LogCreatedEventArgs e)
        {
            var log = new RuntimeLog
            {
                Timestamp = DateTime.Now,
                Message = e.Message,
                LogLevel = e.LogLevel
            };

            PostToUi(() =>
            {
                RuntimeLogs.Add(log);
                OnPropertyChanged(nameof(RuntimeLogs));
            });
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
