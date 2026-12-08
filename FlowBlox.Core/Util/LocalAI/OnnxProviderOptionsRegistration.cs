using FlowBlox.Core.Constants;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Initializes the provider once, retaining saved selections and persisting the initialization marker.
/// Hardware detection never loads an ONNX runtime because its provider is fixed for the process.
/// </summary>
public sealed class OnnxProviderOptionsRegistration : IOptionsRegistration
{
    private readonly IOnnxProviderDetector _onnxProviderDetector;
    private bool _savePending;

    public OnnxProviderOptionsRegistration(IOnnxProviderDetector onnxProviderDetector)
    {
        _onnxProviderDetector = onnxProviderDetector;
    }

    public void OptionsInit(List<OptionElement> defaults, List<OptionElement> currentOptions)
    {
        var provider = FindOption(OptionsConstants.AIOnnxProvider, defaults, currentOptions);
        if (!provider.IsPlaceholderEnabled)
        {
            provider.IsPlaceholderEnabled = true;
            _savePending = true;
        }
        var initialized = FindOption(OptionsConstants.AIOnnxProviderInitialized, defaults, currentOptions);
        if (bool.TryParse(initialized.PersistentValue, out var completed) && completed)
            return;

        // Existing non-CPU values include explicit custom selections and must remain untouched.
        if (string.IsNullOrWhiteSpace(provider.PersistentValue)
            || string.Equals(provider.PersistentValue, nameof(AiExecutionProviders.Default), StringComparison.OrdinalIgnoreCase))
        {
            var detectedProvider = AiExecutionProviders.Default;
            try
            {
                detectedProvider = _onnxProviderDetector.Detect();
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Initial ONNX provider detection failed; using CPU.", exception);
            }
            provider.PersistentValue = detectedProvider.ToString();
        }

        initialized.PersistentValue = bool.TrueString;
        _savePending = true;
    }

    public void OptionsInitialized(FlowBloxOptions options)
    {
        if (!_savePending)
            return;

        _savePending = false;
        try
        {
            options.Save(throwOnError: true);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Could not persist initial ONNX provider selection.", exception);
        }
    }

    private static OptionElement FindOption(
        string name,
        List<OptionElement> defaults,
        List<OptionElement> currentOptions)
    {
        var current = currentOptions.FirstOrDefault(option => option.Name == name);
        return current != null && !string.IsNullOrWhiteSpace(current.PersistentValue)
            ? current
            : defaults.Single(option => option.Name == name);
    }
}
