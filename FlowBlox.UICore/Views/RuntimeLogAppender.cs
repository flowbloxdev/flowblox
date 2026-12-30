using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using FlowBlox.Core.Enums;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Batches native log rendering, retaining the original 100 ms flush and 30,000 character limit.
/// </summary>
internal sealed class RuntimeLogAppender : IDisposable
{
    private const int MaximumLength = 30000;
    private readonly SelectableTextBlock _output;
    private readonly InlineCollection _inlines;
    private readonly ScrollViewer _scroll;
    private readonly DispatcherTimer _timer;
    private readonly object _sync = new();
    private readonly Queue<(string Text, FlowBloxLogLevel Level)> _pending = new();
    private bool _scheduled;
    private bool _disposed;
    private int _length;

    public RuntimeLogAppender(SelectableTextBlock output, ScrollViewer scroll)
    {
        _output = output;
        _inlines = _output.Inlines ??= new InlineCollection();
        _scroll = scroll;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += Flush;
    }

    public void Append(string message, FlowBloxLogLevel level)
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _pending.Enqueue(($"{DateTime.Now} {level} {message}{Environment.NewLine}", level));
            if (_scheduled)
                return;

            _scheduled = true;
        }

        Dispatcher.UIThread.Post(StartTimer);
    }

    private void StartTimer()
    {
        lock (_sync)
        {
            if (!_disposed && _scheduled)
                _timer.Start();
        }
    }

    private void Flush(object? sender, EventArgs e)
    {
        _timer.Stop();
        (string Text, FlowBloxLogLevel Level)[] entries;
        lock (_sync)
        {
            if (_disposed)
                return;

            entries = _pending.ToArray();
            _pending.Clear();
            _scheduled = false;
        }

        foreach (var entry in entries)
        {
            var brush = GetBrush(entry.Level);
            var last = _inlines.LastOrDefault() as Run;
            if (last != null && ReferenceEquals(last.Foreground, brush))
                last.Text += entry.Text;
            else
                _inlines.Add(new Run(entry.Text) { Foreground = brush });

            _length += entry.Text.Length;
        }

        while (_length > MaximumLength && _inlines.FirstOrDefault() is Run first)
        {
            var text = first.Text ?? string.Empty;
            var remove = Math.Min(_length - MaximumLength, text.Length);
            if (remove == text.Length)
                _inlines.Remove(first);
            else
                first.Text = text[remove..];

            _length -= remove;
        }

        _scroll.ScrollToEnd();
    }

    public void Clear()
    {
        lock (_sync)
        {
            _pending.Clear();
            _scheduled = false;
        }

        _timer.Stop();
        _inlines.Clear();
        _length = 0;
    }

    private static IBrush GetBrush(FlowBloxLogLevel level) => level switch
    {
        FlowBloxLogLevel.Error => Brushes.LightCoral,
        FlowBloxLogLevel.Success => Brushes.LightGreen,
        FlowBloxLogLevel.Warning => Brushes.Yellow,
        _ => Brushes.White
    };

    public void Dispose()
    {
        lock (_sync)
        {
            _disposed = true;
            _pending.Clear();
            _scheduled = false;
        }

        _timer.Stop();
        _timer.Tick -= Flush;
    }
}
