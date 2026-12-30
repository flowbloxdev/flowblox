using FlowBlox.UICore.Enums;

namespace FlowBlox.UICore.Interfaces
{
    public interface IFlowBloxMessageBoxService
    {
        /// <summary>
        /// Native hosts implement asynchronous messages without blocking a UI dispatcher.
        /// The default keeps synchronous legacy host implementations source-compatible.
        /// </summary>
        Task<FlowBloxMessageBoxDialogResult> ShowMessageBoxAsync(
            string message,
            string title,
            FlowBloxMessageBoxTypes flowBloxMessageBoxType)
            => throw new NotSupportedException("This host does not implement asynchronous message boxes.");

        FlowBloxMessageBoxDialogResult ShowMessageBox(string message, string title, FlowBloxMessageBoxTypes flowBloxMessageBoxType);

        Task<FlowBloxMessageBoxDialogResult> ShowMessageBoxAsync(
            string message,
            string title,
            string yesButtonText,
            string noButtonText,
            FlowBloxMessageBoxDialogResult defaultResult)
            => ShowMessageBoxAsync(message, title, FlowBloxMessageBoxTypes.Question);

        FlowBloxMessageBoxDialogResult ShowMessageBox(
            string message,
            string title,
            string yesButtonText,
            string noButtonText,
            FlowBloxMessageBoxDialogResult defaultResult)
            => ShowMessageBox(message, title, FlowBloxMessageBoxTypes.Question);
    }
}
