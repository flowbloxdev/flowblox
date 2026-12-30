using FlowBlox.Core.Provider.Registry;
using FlowBlox.UICore.Shared.Commands;
using Texts = FlowBlox.UICore.Shared.Resources.TransactionTexts;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.ViewModels
{
    public sealed class TransactionMonitorViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly Action<Action> _dispatch;
        private bool _disposed;
        private int _activeTransactionCount;
        private string _currentTransaction;

        public ObservableCollection<TransactionMonitorEntryViewModel> Transactions { get; } = new();

        public RelayCommand ClearInactiveTransactionsCommand { get; }

        public int ActiveTransactionCount
        {
            get => _activeTransactionCount;
            private set
            {
                _activeTransactionCount = value;
                OnPropertyChanged();
            }
        }

        public string CurrentTransaction
        {
            get => _currentTransaction;
            private set
            {
                _currentTransaction = value;
                OnPropertyChanged();
            }
        }

        public TransactionMonitorViewModel(Action<Action> dispatch)
        {
            _dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
            ClearInactiveTransactionsCommand = new RelayCommand(
                FlowBloxRegistryTransactionHistory.ClearInactiveTransactions,
                () => FlowBloxRegistryTransactionHistory.HasInactiveTransactions);
            FlowBloxRegistryTransactionHistory.TransactionsChanged += RegistryTransactionsChanged;
            Refresh();
        }

        private void RegistryTransactionsChanged(object sender, EventArgs e)
        {
            if (_disposed)
                return;
            _dispatch(Refresh);
        }

        private void Refresh()
        {
            if (_disposed)
                return;
            var snapshots = FlowBloxRegistryTransactionHistory.GetHistory();
            var current = snapshots.LastOrDefault(x => x.IsCurrent);

            ActiveTransactionCount = FlowBloxRegistryTransactionHistory.ActiveTransactionCount;
            CurrentTransaction = current == null
                ? Texts.Get("Current_Root")
                : $"#{current.Id} - {current.Target ?? Texts.Get("Target_Unknown")} - {Texts.Get("Depth")} {current.Depth}";

            Transactions.Clear();
            foreach (var snapshot in snapshots.OrderByDescending(x => x.Id))
                Transactions.Add(TransactionMonitorEntryViewModel.FromSnapshot(snapshot));

            ClearInactiveTransactionsCommand.Invalidate();
        }

        public void Dispose()
        {
            _disposed = true;
            FlowBloxRegistryTransactionHistory.TransactionsChanged -= RegistryTransactionsChanged;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
