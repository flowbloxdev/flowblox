namespace FlowBlox.Core.Exceptions;

public sealed class TableHeaderException : InvalidOperationException
{
    public TableHeaderException(int headerIndex, string reason)
        : base($"No column headers could be determined at HeaderIndex={headerIndex} (row {(long)headerIndex + 1}). {reason}")
    {
    }
}
