namespace FlowBlox.UICore.Interfaces
{
    public interface IPropertyViewNestedTransaction
    {
        bool HasPendingChanges { get; }

        Task<bool> PrepareHostCommitAsync(bool withoutVerification);

        void Cancel();
    }
}
