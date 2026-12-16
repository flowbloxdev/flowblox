using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Avalonia.Controls;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Components.IO;
using FlowBlox.Core.Models.Components.Knowledge;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Models.FlowBlocks.Media;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.FlowBlocks.Web.InternalWebBrowser;
using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Execution;
using FlowBlox.UICore.PopUp.Views;
using OpenQA.Selenium;
using UglyToad.PdfPig.Writer;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckExecutionPrerequisiteGuidanceAsync(Action<bool, string> check, string directory)
    {
        var quickStarts = FlowBloxServiceLocator.Instance.GetService<IQuickStartService>();
        var otherTargets = new[]
        {
            typeof(VectorStore), typeof(FFmpegTool), typeof(FFmpegMediaDownloadProvider),
            typeof(YtDlpMediaDownloadProvider), typeof(PDF2TextFlowBlock), typeof(OnnxModelFlowBlock)
        };
        foreach (var target in otherTargets)
            check(quickStarts.Get(target.FullName, target.Assembly.GetName().Name)?.Steps.Count > 0,
                $"Runner prerequisite resolves registered guidance for {target.Name}");

        var onnxBlocks = new[]
        {
            typeof(OnnxGenAIFlowBlock), typeof(OnnxQAFlowBlock), typeof(OnnxContextSelectionFlowBlock),
            typeof(OnnxContextCompressionFlowBlock), typeof(OnnxTextClassificationFlowBlock)
        };
        check(quickStarts.GetTargetTypes().Where(typeof(OnnxModelFlowBlock).IsAssignableFrom).Count() == 1
            && onnxBlocks.All(block => quickStarts.Get(block)?.TargetType == typeof(OnnxModelFlowBlock)),
            "All ONNX model blocks share one Local AI Quick Start");

        var chromeFailure = new WebDriverException("Cannot find Chrome binary", new InvalidOperationException("Browser discovery failed"));
        PrerequisiteTestBrowser.Failure = chromeFailure;
        try
        {
            await CheckBrowserSetupAsync(check, directory, "Chrome binary missing",
                nameof(PrerequisiteTestBrowser), chromeFailure.GetBaseException().Message);
        }
        finally
        {
            PrerequisiteTestBrowser.Failure = null;
        }
        await CheckMissingDriverAsync(check, directory, "ChromeDriver missing", nameof(ChromeWebBrowser), "SE_CHROMEDRIVER");
        await CheckMissingDriverAsync(check, directory, "Firefox WebDriver missing", nameof(FirefoxWebBrowser), "SE_GECKODRIVER");
        await CheckMissingOcrLanguageAsync(check, directory);

        var python = CreatePrerequisiteProject("Python setup check");
        var missingInterpreter = Path.Combine(directory, "Absent Python", "python.exe");
        python.InputFiles =
        [
            new FlowBloxInputFile
            {
                RelativePath = "download_onnx_model.py",
                ContentBytes = "raise AssertionError('The interpreter is deliberately missing')"u8.ToArray(),
                SyncMode = FlowBloxInputFileSyncMode.CreateIfNotExists,
                ExecuteBeforeRuntime = true,
                Command = $"\"{missingInterpreter}\" \"$InputFile::Path\""
            }
        ];
        using (FlowBloxRegistryProvider.BeginScopedRegistry(python.FlowBloxRegistry))
        {
            var start = python.FlowBloxRegistry.GetFlowBlocks<StartFlowBlock>().Single();
            var onnx = new OnnxGenAIFlowBlock { Name = "Use model", ModelFolder = "$Project::InputDirectory/model" };
            python.FlowBloxRegistry.RegisterFlowBlock(onnx);
            onnx.ReferencedFlowBlocks.Add(start);
            onnx.ResultField = python.FlowBloxRegistry.CreateField(onnx);
        }

        var inputOption = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir);
        var previousInputDirectory = inputOption.Value;
        var projectFile = Path.Combine(directory, "python-setup.fbprj");
        string pythonInputDirectory;
        try
        {
            inputOption.Value = directory;
            pythonInputDirectory = python.ProjectInputDirectory;
            await ExpectSetupGuidanceAsync(check, directory, "Python in debugger", typeof(PythonRuntime),
                () => RunPrerequisiteProjectInDebuggerAsync(python, typeof(PythonRuntime), missingInterpreter, check));

            using (FlowBloxRegistryProvider.BeginScopedRegistry(python.FlowBloxRegistry))
                python.Save(projectFile);
        }
        finally
        {
            inputOption.Value = previousInputDirectory;
        }

        await ExpectSetupGuidanceAsync(check, directory, "Python in Dashboard", typeof(PythonRuntime), async () =>
        {
            var executions = ProjectExecutions.Instance;
            var entry = executions.Start(
                new ProjectShortcut { Name = python.ProjectName, ProjectFile = projectFile },
                python,
                new RunnerRequest { EnableAppNotifications = false, OptionOverrides = { [OptionsConstants.PathsInputDir] = directory } },
                pythonInputDirectory, directory);
            if (!string.IsNullOrEmpty(entry.LaunchError))
                throw new InvalidOperationException(entry.LaunchError);

            var timeout = DateTime.UtcNow.AddSeconds(25);
            do
            {
                executions.Refresh();
                entry = executions.GetAll().Single(candidate => candidate.Id == entry.Id);
                if (entry.IsRunning)
                    await Task.Delay(100);
            }
            while (entry.IsRunning && DateTime.UtcNow < timeout);

            check(entry.Response?.ExecutionEnvironmentPrerequisiteFailures.SingleOrDefault()?.QuickStartTargetTypeName
                == typeof(PythonRuntime).FullName, "Dashboard runner response preserves the Python setup target");
        });
    }

    private async Task CheckMissingOcrLanguageAsync(Action<bool, string> check, string directory)
    {
        var project = CreatePrerequisiteProject("OCR setup check");
        using (FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry))
        {
            var pdf = new PdfDocumentBuilder();
            pdf.AddPage(100, 100);
            var field = new FieldElement(FieldTypes.ByteArray)
            {
                Name = "InputPdf",
                UserField = true,
                UserFieldType = UserFieldTypes.Memory,
                StringValue = Convert.ToBase64String(pdf.Build())
            };
            project.FlowBloxRegistry.Register(field);
            var block = project.FlowBloxRegistry.CreateFlowBlockUnregistered<PDF2TextFlowBlock>();
            block.UseOcr = true;
            block.OcrMode = PdfOcrMode.AllPages;
            block.OcrLanguages = "missing_language";
            block.OcrDataDirectory = Path.Combine(directory, "Missing tessdata");
            block.DataSource = new MemoryObject { FileName = "input.pdf", Field = field };
            project.FlowBloxRegistry.PostProcessFlowBlockCreated(block);
            project.FlowBloxRegistry.Register(block);
            block.ReferencedFlowBlocks.Add(project.FlowBloxRegistry.GetFlowBlocks<StartFlowBlock>().Single());
        }

        await ExpectSetupGuidanceAsync(check, directory, "OCR language missing", typeof(PDF2TextFlowBlock),
            () => RunPrerequisiteProjectInDebuggerAsync(project, typeof(PDF2TextFlowBlock), "missing_language.traineddata", check));
    }

    private async Task CheckMissingDriverAsync(
        Action<bool, string> check, string directory, string scenario, string serviceName, string environmentVariable)
    {
        var previousPath = Environment.GetEnvironmentVariable(environmentVariable);
        var missingPath = Path.Combine(directory, "Absent drivers", environmentVariable + ".exe");
        try
        {
            Environment.SetEnvironmentVariable(environmentVariable, missingPath);
            await CheckBrowserSetupAsync(check, directory, scenario, serviceName, missingPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(environmentVariable, previousPath);
        }
    }

    private async Task CheckBrowserSetupAsync(
        Action<bool, string> check, string directory, string scenario, string serviceName, string diagnostic)
    {
        var project = CreatePrerequisiteProject(scenario);
        using (FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry))
        {
            var start = project.FlowBloxRegistry.GetFlowBlocks<StartFlowBlock>().Single();
            var browser = new WebBrowserFlowBlock { Name = "Browser", Url = "https://example.test/" };
            project.FlowBloxRegistry.RegisterFlowBlock(browser);
            browser.ReferencedFlowBlocks.Add(start);
            browser.ResultField = project.FlowBloxRegistry.CreateField(browser);
        }

        var options = FlowBloxOptions.GetOptionInstance();
        var service = options.GetOption(OptionsConstants.WebBrowserServiceName);
        var settings = options.GetOption(OptionsConstants.WebBrowserServiceSettings);
        var previousService = service.Value;
        var previousSettings = settings.Value;
        try
        {
            service.Value = serviceName;
            settings.Value = "{}";
            await ExpectSetupGuidanceAsync(check, directory, scenario, typeof(WebBrowserFlowBlock),
                () => RunPrerequisiteProjectInDebuggerAsync(project, typeof(WebBrowserFlowBlock), diagnostic, check));
        }
        finally
        {
            service.Value = previousService;
            settings.Value = previousSettings;
        }
    }

    private static FlowBloxProject CreatePrerequisiteProject(string name)
    {
        var project = new FlowBloxProject { ProjectName = name };
        project.FlowBloxRegistry.RegisterFlowBlock(new StartFlowBlock { Name = "Start" });
        return project;
    }

    private async Task RunPrerequisiteProjectInDebuggerAsync(
        FlowBloxProject project, Type expectedTarget, string diagnostic, Action<bool, string> check)
    {
        using var runtime = new FlowBloxRuntime(project) { AutoRestart = false, StepwiseExecution = false, StopOnWarning = false };
        ExecutionEnvironmentPrerequisiteFailure failure = null;
        runtime.ExecutionEnvironmentPrerequisiteFailed += (_, reported) => failure ??= reported;
        _window.AttachRuntimeSetupGuidance(runtime);
        await Task.Run(runtime.Execute);
        check(failure?.QuickStartTargetTypeName == expectedTarget.FullName
            && failure.Message.Contains(diagnostic, StringComparison.Ordinal),
            $"Debugger preserves the prerequisite target and cause for {project.ProjectName}");
    }

    private async Task ExpectSetupGuidanceAsync(
        Action<bool, string> check, string directory, string scenario, Type target, Func<Task> run)
    {
        var expected = FlowBloxServiceLocator.Instance.GetService<IQuickStartService>().Get(target);
        var opened = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var accepted = false;
        var confirmation = new global::Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        confirmation.Tick += (_, _) =>
        {
            var question = _window.OwnedWindows.OfType<MessageBoxWindow>().FirstOrDefault(window => window.IsVisible);
            var yes = question?.FindControl<global::Avalonia.Controls.Button>("Affirmative");
            if (yes?.IsVisible != true)
                return;

            confirmation.Stop();
            accepted = true;
            yes.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(global::Avalonia.Controls.Button.ClickEvent));
        };
        var quickStart = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        quickStart.Tick += (_, _) =>
        {
            var popup = Application.Current.Windows.OfType<ComponentPopupWindow>().FirstOrDefault(window => window.IsVisible);
            if (popup == null)
                return;

            quickStart.Stop();
            try
            {
                var image = (FlowBlox.UICore.Views.ZoomableImageView)popup.FindName("StepImage");
                opened.TrySetResult(popup.Title == expected.Title && image.Source != null);
                SaveMenuImage(directory, (FrameworkElement)popup.Content, $"setup-{scenario.Replace(' ', '-')}.png");
            }
            catch (Exception exception)
            {
                opened.TrySetException(exception);
            }
            finally
            {
                popup.Close();
            }
        };
        confirmation.Start();
        quickStart.Start();
        try
        {
            await run();
            var result = await Task.WhenAny(opened.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            check(accepted && result == opened.Task && await opened.Task, $"{scenario} opens the matching Quick Start");
        }
        finally
        {
            confirmation.Stop();
            quickStart.Stop();
        }
    }

    private sealed class PrerequisiteTestBrowser : WebBrowserBase
    {
        public static Exception Failure { get; set; }

        public PrerequisiteTestBrowser(string settings) => throw Failure;
    }
}
