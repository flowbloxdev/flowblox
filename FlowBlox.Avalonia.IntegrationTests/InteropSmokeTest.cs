using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Serializer;
using FlowBlox.AppWindow.Contents;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Interfaces;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.AvaloniaDesktop.Docking;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Dock.Avalonia.Controls;
using MainWindow = FlowBlox.AppWindow.AppWindow;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private readonly MainWindow _window;
    private DockControl Workspace => _window.FindControl<DockControl>("Workspace");
    private Menu MainMenu => _window.FindControl<Menu>("MainMenu");
    private ProjectPanel ProjectPanelView => _window.Panels().OfType<ProjectPanel>().Single();
    private FieldView FieldPanel => _window.Panels().OfType<FieldView>().Single();
    private TestView TestPanel => _window.Panels().OfType<TestView>().Single();
    private ManagedObjectsView ManagedObjectsPanel => _window.Panels().OfType<ManagedObjectsView>().Single();

    public WorkspaceIntegrationChecks(MainWindow window) => _window = window;

    // Runs inside the real desktop lifecycle, with an isolated workspace and project copy.
    public async Task<bool> RunAsync(
        string directory,
        string sourceProjectPath,
        bool fieldSelectionOnly = false,
        bool launcherOnly = false,
        bool quickStartsOnly = false,
        bool executionViewsOnly = false,
        bool passwordEditorsOnly = false,
        bool projectSpaceOnly = false,
        bool listViewEditOnly = false,
        bool dashboardOnly = false,
        bool gradientBackgroundOnly = false,
        bool workspaceSurfacesOnly = false,
        bool singleLineEditorsOnly = false,
        bool updatesOnly = false,
        bool notificationOptionsOnly = false,
        bool projectOpenErrorsOnly = false,
        bool nativeOptionsOnly = false,
        bool nativeViewsOnly = false,
        bool nativeHostedOnly = false,
        string nativeHostedView = null)
    {
        var results = new List<string>();
        string error = null;
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
            results.Add(name);
            Directory.CreateDirectory(directory);
            File.WriteAllLines(Path.Combine(directory, "progress.txt"), results);
        }
        try
        {
            if (nativeHostedOnly)
            {
                var defaultHostedViews = new[] { "problems", "fields", "subflows", "runtime", "library", "objects", "tests", "assistant", "project" };
                var requestedHostedViews = nativeHostedView == null ? defaultHostedViews : new[] { nativeHostedView };
                if (requestedHostedViews.Any(view => !defaultHostedViews.Contains(view) && view is not "fields-clipboard" and not "library-wire" and not "docking" and not "properties" and not "properties-compat" and not "property-dialogs" and not "property-deletions" and not "accounts" and not "tasks" and not "vault" and not "outputs" and not "execution" and not "test-definition" and not "component-assistant" and not "guidance" and not "extension-action"))
                    throw new ArgumentException("Unknown native hosted view filter.", nameof(nativeHostedView));

                foreach (var hostedView in requestedHostedViews)
                {
                    InitializeNativeHostedProject(directory);
                    switch (hostedView)
                    {
                        case "extension-action":
                            await CheckNativeExtensionActionAsync(Check);
                            break;
                        case "guidance":
                            await CheckNativeGuidanceAsync(Check, directory);
                            break;
                        case "component-assistant":
                            await CheckNativeComponentAssistantAsync(Check, directory);
                            break;
                        case "test-definition":
                            await CheckNativeTestDefinitionAsync(Check, directory);
                            break;
                        case "execution":
                            await CheckNativeProjectExecutionAsync(Check, directory);
                            break;
                        case "outputs":
                            await CheckNativeProjectOutputsAsync(Check, directory);
                            break;
                        case "vault":
                            await CheckNativeVaultAsync(Check, directory);
                            break;
                        case "tasks":
                            await CheckNativeTaskManagementAsync(Check, directory);
                            break;
                        case "accounts":
                            await CheckNativeAccountsAsync(Check, directory);
                            await CheckNativeProjectMetadataAsync(Check, directory);
                            await CheckNativeProjectSpaceAsync(Check, directory);
                            await CheckNativeProjectPublishAsync(Check, directory);
                            await CheckNativeExtensionFormsAsync(Check, directory);
                            await CheckNativeExtensionManagementAsync(Check, directory);
                            await CheckNativeExtensionsAsync(Check, directory);
                            break;
                        case "properties":
                            await RunNativePropertyChecksAsync(Check, directory);
                            break;
                        case "properties-compat":
                            await RunNativePropertyChecksAsync(Check, directory, compatibilityOnly: true);
                            break;
                        case "property-dialogs":
                            await RunNativePropertyChecksAsync(Check, directory, dialogsOnly: true);
                            break;
                        case "property-deletions":
                            await RunNativePropertyChecksAsync(Check, directory, deletionOnly: true);
                            break;
                        case "problems":
                            await CheckNativeProblemsAsync(Check, directory);
                            break;
                        case "fields":
                            await CheckNativeFieldsAsync(Check, directory);
                            break;
                        case "fields-clipboard":
                            await CheckNativeFieldsAsync(Check, directory, verifyClipboard: true);
                            break;
                        case "subflows":
                            await CheckNativeSubFlowsAsync(Check, directory);
                            break;
                        case "runtime":
                            await CheckNativeRuntimeAsync(Check, directory);
                            break;
                        case "library":
                            await CheckNativeLibraryAsync(Check, directory);
                            break;
                        case "library-wire":
                            await CheckNativeLibraryTransferAsync(Check, directory);
                            break;
                        case "objects":
                            await CheckNativeManagedObjectsAsync(Check, directory);
                            break;
                        case "tests":
                            await CheckNativeTestsAsync(Check, directory);
                            break;
                        case "assistant":
                            await CheckNativeAssistantAsync(Check, directory);
                            break;
                        case "project":
                            await CheckNativeProjectAsync(Check, directory);
                            break;
                        case "docking":
                            await CheckAutomaticLayoutSaveAsync(directory, Check);
                            break;
                    }
                }
                return true;
            }
            if (nativeViewsOnly)
            {
                await CheckNativeAboutAsync(Check, directory);
                await CheckNativeProjectFormAsync(Check, directory);
                await CheckNativeInsightAsync(Check, directory);
                await CheckNativeGenerationAsync(Check, directory);
                await CheckNativeInputFilesAsync(Check, directory);
                await CheckNativeLocalAISetupAsync(Check, directory);
                await CheckNativeExampleProjectsAsync(Check, directory);
                await CheckNativeVaultAsync(Check, directory);
                await CheckNativeExecutionApprovalAsync(Check, directory);
                await CheckNativeExecutionIndexAsync(Check, directory);
                await CheckNativeDashboardVisibilityAsync(Check, directory);
                await CheckNativeGridSettingsAsync(Check, directory);
                await CheckNativeGenericSelectionAsync(Check, directory);
                await CheckNativeDemoPromptsAsync(Check, directory);
                await CheckNativeUnusedFieldsAsync(Check, directory);
                await CheckNativeNotificationSettingsAsync(Check, directory);
                await CheckNativeTransactionMonitorAsync(Check, directory);
                return true;
            }
            if (nativeOptionsOnly)
            {
                await CheckNativeOptionsEditAsync(Check, directory);
                await CheckNativeOptionsInputTypesAsync(Check, directory);
                return true;
            }

            if (workspaceSurfacesOnly)
            {
                await CheckWorkspaceSurfacesAsync(Check, directory);
                return true;
            }

            if (gradientBackgroundOnly)
            {
                CheckGradientBackground(Check, directory);
                return true;
            }

            if (notificationOptionsOnly)
            {
                await CheckUpdateDownloadNotificationsAsync(Check);
                return true;
            }

            if (updatesOnly)
            {
                await CheckInstallerUpdatesAsync(Check, directory);
                await CheckUpdateDownloadNotificationsAsync(Check);
                return true;
            }
            if (projectOpenErrorsOnly)
            {
                await CheckProjectOpenFailureAsync(Check, directory);
                return true;
            }
            if (singleLineEditorsOnly)
            {
                await CheckSingleLineEditorSizingAsync(directory, Check);
                return true;
            }
            if (dashboardOnly)
            {
                await CheckDashboardSizingAsync(Check, directory);
                return true;
            }
            if (listViewEditOnly)
            {
                await CheckListViewEditRefreshAsync(null, directory, Check);
                return true;
            }
            Directory.CreateDirectory(directory);
            if (projectSpaceOnly)
            {
                CheckDockLayoutTitles(Check);
                CheckProjectSpaceCards(Check, directory);
                CheckExtensionCards(Check, directory);
                return true;
            }
            if (passwordEditorsOnly)
            {
                await CheckEditorPopupsAsync(directory, Check, passwordEditorsOnly: true);
                return true;
            }
            if (executionViewsOnly)
            {
                CheckProjectExecutionHistory(Check, directory);
                CheckExecutionCompletionViews(Check, directory);
                return true;
            }
            if (quickStartsOnly)
            {
                await CheckNativeGuidanceAsync(Check, directory, checkOnboarding: false);
                return true;
            }

            if (launcherOnly)
            {
                await CheckProjectLauncherAsync(Check, directory, sourceProjectPath);
                return true;
            }
            // Use a Windows-supplied, already installed family to exercise the
            // bootstrap's early exit without installing a font on the test machine.
            var systemFont = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
            using (var installedFonts = new System.Drawing.Text.InstalledFontCollection())
                if (!File.Exists(systemFont) || !installedFonts.Families.Any(family => family.Name == "Segoe UI"))
                    throw new InvalidOperationException("The installed-font check requires the standard Windows Segoe UI font.");
            var fontFileName = "flowblox-installed-font-check-" + Guid.NewGuid().ToString("N") + ".ttf";
            var fontCopy = Path.Combine(directory, fontFileName);
            File.Copy(systemFont, fontCopy);
            Check(!AvaloniaDesktop.Interop.Windows.FontInstaller.InstallFontForCurrentUser(fontCopy),
                "Font bootstrap skips an already installed system family");
            Check(!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Microsoft", "Windows", "Fonts", fontFileName)),
                "Installed system font is not copied into the user font directory");
            Check(_window.Menus.Count == 6 && _window.Menus.All(x => !x.Text.Contains("_Text")), "Localized menu hierarchy");
            var texts = AvaloniaDesktop.Resources.FlowBloxMainUITexts.ResourceManager;
            Check(texts.GetString("About_Text", System.Globalization.CultureInfo.GetCultureInfo("en")) == "About FlowBlox",
                "Application-owned English resources resolve after namespace migration");
            Check(texts.GetString("AppWindow_CloseProjectConfirm_Title", System.Globalization.CultureInfo.GetCultureInfo("de")) !=
                  texts.GetString("AppWindow_CloseProjectConfirm_Title", System.Globalization.CultureInfo.GetCultureInfo("en")),
                "Application-owned German satellite resources resolve after namespace migration");
            CheckSimplePropertyFieldSelection(Check);
            await CheckEnabledFieldSelectionEditorsAsync(Check);
            await CheckLiteralGridRenderingAsync(Check);
            await CheckManageInputFilesRemovalAsync(Check);
            await CheckNativeGuidanceAsync(Check, directory, checkOnboarding: false);
            await CheckManagedObjectActionsDropDownAsync(directory, Check);
            await CheckAssistantProviderSelectionAsync(Check);
            CheckAssistantEmptyHistory(Check, directory);
            await CheckFlowBlockIconsAsync(Check, directory);
            await CheckExecuteProjectEditorsAsync(Check, directory);
            CheckProjectSpaceCards(Check, directory);
            CheckExtensionCards(Check, directory);
            await CheckMissingProjectSpaceGuidAsync(Check);
            CheckFieldSelectionDialogScrolling(Check, directory);
            CheckFieldSelectionDialogContext(Check);
            await CaptureNotificationBarPreviewAsync(directory);
            if (fieldSelectionOnly)
            {
                await CheckEditorPopupsAsync(directory, Check, fieldEditorsOnly: true);
                return true;
            }
            await CheckDesktopDialogsAsync(Check, directory);
            Check(!_window.itmSaveProject.Enabled && !_window.itmCloseProject.Enabled, "Commands disabled without project");
            CheckWorkspaceObserver(Check);
            // Use the same entry-assembly pack URI and image decoder as ExtensionsWindow.xaml.
            var extensionIcon = BitmapFrame.Create(new Uri("pack://application:,,,/Icons/extension.ico"));
            Check(extensionIcon.PixelWidth > 0 && extensionIcon.PixelHeight > 0,
                "Extensions window icon resolves and decodes through WPF pack URI");
            var projectPath = Path.Combine(directory, "smoke.fbprj");
            File.Copy(sourceProjectPath, projectPath, true);
            var project = FlowBloxProject.FromFile(projectPath);
            _window.SetProjectFile(projectPath);
            FlowBloxProjectManager.Instance.ActiveProjectPath = projectPath;
            FlowBloxProjectManager.Instance.ActiveProject = project;
            _window.AfterProjectFullyInitialized();
            ProjectPanelView.OnAfterProjectOpened(project);
            _window.UpdateUI();
            _window.UpdateUI_ProjectName();
            Check(_window.itmSaveProject.Enabled && _window.itmCloseProject.Enabled, "Commands enabled with project");
            Check(_window.Panels().All(panel => panel is NativePanel), "The workspace contains only native Avalonia panels");
            await CheckNativeConnectionCancellationAsync(Check);
            await CheckHostedFocusAsync(Check);
            await CheckEditorPopupsAsync(directory, Check);
            await CheckContextMenusAsync(directory, Check);
            CheckProjectCenterDocking(Check);
            await CheckAutomaticLayoutSaveAsync(directory, Check);
            var state = FlowBloxServiceLocator.Instance.GetService<IRuntimeStateService>();
            state.SetExternalProjectEditActive(true);
            Check(!_window.itmSaveProject.Enabled && !_window.itmCreateProject.Enabled, "Runtime state service disables editing commands");
            state.SetExternalProjectEditActive(false);
            Check(_window.itmSaveProject.Enabled, "Runtime state service restores editing commands");
            var field = _window.WorkspaceFactory.GetDockable<IDockable>(nameof(FieldView));
            Check(field != null, "Dockable lookup");
            _window.WorkspaceFactory.HideDockable(field);
            _window.WorkspaceFactory.GetDockable<IDockable>("Left").Proportion = 0.2;
            _window.ActivatePanel(TestPanel);
            var serializer = new DockSerializer();
            var json = serializer.Serialize<IRootDock>((IRootDock)Workspace.Layout);
            var restored = serializer.Deserialize<IRootDock>(json);
            Check(restored.HiddenDockables.Any(x => x.Id == nameof(FieldView)), "Hidden panel survives layout serialization");
            _window.WorkspaceFactory.DetachContent(Workspace.Layout);
            Workspace.Layout = null;
            _window.UpdateLayout();
            _window.WorkspaceFactory.InitLayout(restored);
            Workspace.Layout = restored;
            Check(Math.Abs(_window.WorkspaceFactory.GetDockable<IDockable>("Left").Proportion - 0.2) < 0.00001, "Panel size survives layout reload");
            Check(_window.WorkspaceFactory.GetDockable<IDock>("Bottom").ActiveDockable.Id == nameof(TestView), "Selected tab survives layout reload");
            _window.ActivatePanel(FieldPanel);
            await Task.Delay(250);
            Check(!restored.HiddenDockables.Any(x => x.Id == nameof(FieldView)), "Hidden panel restored after layout reload");
            var restoredField = _window.WorkspaceFactory.GetDockable<IDockable>(nameof(FieldView));
            Check(restoredField.Owner is IDock visibleOwner && visibleOwner.VisibleDockables.Contains(restoredField), "Restored panel is attached to its saved dock");
            _window.ActivatePanel(ManagedObjectsPanel);
            _window.SaveLayout();
            Check(File.Exists(Path.Combine(directory, "layout.json")), "Layout persisted to disk");
            var savePath = Path.Combine(directory, "saved.fbprj");
            _window.SaveActiveProjectFile(savePath);
            Check(File.Exists(savePath) && FlowBloxProjectManager.Instance.ActiveProjectPath == savePath, "Project saved through shell save pipeline");
            _window.WorkspaceFactory.HideDockable(_window.WorkspaceFactory.GetDockable<IDockable>(nameof(FieldView)));
            _window.SaveLayout();
            Check(((WorkspaceRoot)Workspace.Layout).HiddenOwners.ContainsKey(nameof(FieldView)), "Hidden panel origin persisted for next process startup");
            await CheckProjectClosingHidesWorkspaceAsync(Check, directory);
        }
        catch (Exception ex) { error = ex.ToString(); }
        finally
        {
            File.WriteAllText(Path.Combine(directory, "smoke-result.json"), JsonSerializer.Serialize(new { Passed = error == null, Checks = results, Error = error }, new JsonSerializerOptions { WriteIndented = true }));
            _window.Close();
        }
        return error == null;
    }
}
