using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.ViewModels.ProblemsView;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace FlowBlox.UICore.ViewModels
{
    public class ProblemsViewModel : INotifyPropertyChanged
    {
        private readonly Action<ProblemTrace> _openDetails;
        private ProblemTraceEntryViewModel _selectedProblemTrace;

        public ProblemsViewModel() : this(null)
        {
        }

        public ProblemsViewModel(Action<ProblemTrace> openDetails)
        {
            _openDetails = openDetails;
            OpenProblemTraceCommand = new RelayCommand(OpenSelectedProblemTrace, CanOpenSelectedProblemTrace);
            ClearProblemTracesCommand = new RelayCommand(ClearProblemTraces, () => HasProblemTraces);
        }

        public ObservableCollection<ProblemTraceEntryViewModel> ProblemTraces { get; } = new ObservableCollection<ProblemTraceEntryViewModel>();

        public ProblemTraceEntryViewModel SelectedProblemTrace
        {
            get => _selectedProblemTrace;
            set
            {
                if (ReferenceEquals(_selectedProblemTrace, value))
                    return;

                _selectedProblemTrace = value;
                OnPropertyChanged(nameof(SelectedProblemTrace));
                InvalidateCommands();
            }
        }

        public bool HasProblemTraces => ProblemTraces.Count > 0;

        public ICommand OpenProblemTraceCommand { get; }

        public ICommand ClearProblemTracesCommand { get; }

        public void Append(ProblemTrace problemTrace)
        {
            if (problemTrace == null)
                return;

            ProblemTraces.Add(new ProblemTraceEntryViewModel(problemTrace));
            OnPropertyChanged(nameof(HasProblemTraces));
            InvalidateCommands();
        }

        public void ClearProblemTraces()
        {
            if (ProblemTraces.Count == 0)
                return;

            SelectedProblemTrace = null;
            ProblemTraces.Clear();
            OnPropertyChanged(nameof(HasProblemTraces));
            InvalidateCommands();
        }

        private bool CanOpenSelectedProblemTrace()
        {
            return SelectedProblemTrace?.ProblemTrace != null && _openDetails != null;
        }

        private void OpenSelectedProblemTrace()
        {
            var problemTrace = SelectedProblemTrace?.ProblemTrace;
            if (problemTrace == null)
                return;

            _openDetails?.Invoke(problemTrace);
        }

        private void InvalidateCommands()
        {
            ((RelayCommand)OpenProblemTraceCommand).Invalidate();
            ((RelayCommand)ClearProblemTracesCommand).Invalidate();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
