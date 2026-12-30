namespace FlowBlox.UICore.Shared.Interfaces;

public interface IComponentFilePicker
{
    Task<string?> PickAsync(string? title = null, string[]? patterns = null);
    Task<bool> SaveAsync(string fileName, byte[] content);
}
