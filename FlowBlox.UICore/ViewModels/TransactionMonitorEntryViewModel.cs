using FlowBlox.Core.Provider.Registry;
using Texts = FlowBlox.UICore.Shared.Resources.TransactionTexts;

namespace FlowBlox.UICore.ViewModels
{
    public sealed class TransactionMonitorEntryViewModel
    {
        public long Id { get; init; }

        public bool IsCurrent { get; init; }

        public string Target { get; init; }

        public string RegistryType { get; init; }

        public string Mode { get; init; }

        public string TransactionType { get; init; }

        public int Depth { get; init; }

        public string OpenedAt { get; init; }

        public string ClosedAt { get; init; }

        public string State { get; init; }

        public static TransactionMonitorEntryViewModel FromSnapshot(
            FlowBloxRegistryTransactionSnapshot snapshot)
        {
            return new TransactionMonitorEntryViewModel
            {
                Id = snapshot.Id,
                IsCurrent = snapshot.IsCurrent,
                Target = string.IsNullOrWhiteSpace(snapshot.Target)
                    ? Texts.Get("Target_Unknown")
                    : snapshot.Target,
                RegistryType = snapshot.RegistryType,
                Mode = snapshot.IsDetached
                    ? Texts.Get("Mode_Detached")
                    : Texts.Get("Mode_Standard"),
                TransactionType = snapshot.IsNested
                    ? Texts.Get("Type_Nested")
                    : Texts.Get("Type_Regular"),
                Depth = snapshot.Depth,
                OpenedAt = snapshot.OpenedAt.ToString("HH:mm:ss.fff"),
                ClosedAt = snapshot.ClosedAt?.ToString("HH:mm:ss.fff") ?? "-",
                State = GetStateText(snapshot.State)
            };
        }

        private static string GetStateText(FlowBloxRegistryTransactionState state) => state switch
        {
            FlowBloxRegistryTransactionState.Active => Texts.Get("State_Active"),
            FlowBloxRegistryTransactionState.Committed => Texts.Get("State_Committed"),
            FlowBloxRegistryTransactionState.Cancelled => Texts.Get("State_Cancelled"),
            _ => state.ToString()
        };
    }
}
