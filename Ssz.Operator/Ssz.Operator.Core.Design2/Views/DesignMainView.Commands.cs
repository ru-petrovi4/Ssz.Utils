using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.Logging;
using Ssz.Operator.Core.ControlsDesign;
using Ssz.Operator.Core.Design.Controls;
using Ssz.Operator.Core.Drawings;
using Ssz.Operator.Core.FindReplace;
using Ssz.Operator.Core.VisualEditors.AddDrawingsFromLibrary;
using Ssz.Operator.Core.Utils;
using Ssz.Operator.Core.Utils.Serialization;
using Ssz.Operator.Core.VisualEditors.Windows;
using Ssz.Utils;

namespace Ssz.Operator.Core.Design.Views;

/// <summary>
///     The commands of the editor and what they do.
///     <para>
///         Ported from the WPF editor's MainWindow. The commands keep their names, their handlers keep
///         their signatures, and the bindings are added in one place as they were - what changed is
///         that a WPF RoutedCommand is the command class of this port (see
///         <see cref="Ssz.Operator.Core.Utils.RoutedCommand" />) and that the dialogs are awaited.
///     </para>
/// </summary>
public partial class DesignMainView
{
    #region public functions

    public static readonly RoutedCommand New = new();
    public static readonly RoutedCommand Open = new();
    public static readonly RoutedCommand Save = new();
    public static readonly RoutedCommand SaveAs = new();
    public static readonly RoutedCommand Print = new();
    public static readonly RoutedCommand Properties = new();
    public static readonly RoutedCommand Find = new();
    public static readonly RoutedCommand Replace = new();
    public static readonly RoutedCommand Undo = new();
    public static readonly RoutedCommand Redo = new();
    public static readonly RoutedCommand Cut = new();
    public static readonly RoutedCommand Copy = new();
    public static readonly RoutedCommand Paste = new();
    public static readonly RoutedCommand Delete = new();
    public static readonly RoutedCommand SelectAll = new();
    public static readonly RoutedCommand Help = new();
    public static readonly RoutedCommand Stop = new();

    public static readonly RoutedCommand ExportToXaml = new();
    public static readonly RoutedCommand ImportFromXaml = new();
    public static readonly RoutedCommand AddDsPagesAndDsShapesFromLibrary = new();
    public static readonly RoutedCommand CreateDsPages = new();
    public static readonly RoutedCommand UpdateDsPages = new();
    public static readonly RoutedCommand Run = new();
    public static readonly RoutedCommand RunCurrent = new();    
    public static readonly RoutedCommand SaveAll = new();
    public static readonly RoutedCommand NewDsPageDrawing = new();
    public static readonly RoutedCommand NewDsShapeDrawing = new();
    public static readonly RoutedCommand UpdateComplexDsShapesOnAllDsPages = new();
    public static readonly RoutedCommand OpenDsPages = new();
    public static readonly RoutedCommand OpenFilesLocationOfDsPages = new();
    public static readonly RoutedCommand SetAsDsProjectStartDsPage = new();
    public static readonly RoutedCommand RenameDsPage = new();
    public static readonly RoutedCommand DeleteDsPages = new();
    public static readonly RoutedCommand DeleteComplexDsShapes = new();
    public static readonly RoutedCommand UpdateComplexDsShapesOnDsPages = new();
    public static readonly RoutedCommand UpdateComplexDsShapesExtended = new();
    public static readonly RoutedCommand ShowDsPageTypeObjectPropertiesCommand = new();
    public static readonly RoutedCommand ShowDrawingPropertiesCommand = new();
    public static readonly RoutedCommand OpenComplexDsShapes = new();
    public static readonly RoutedCommand OpenFilesLocationOfComplexDsShapes = new();
    public static readonly RoutedCommand RenameComplexDsShape = new();
    public static readonly RoutedCommand UpdateComplexDsShapesSize = new();
    public static readonly RoutedCommand OpenDsShapeDrawingFromComplexDsShape = new();
    public static readonly RoutedCommand DiscreteMode = new();
    public static readonly RoutedCommand ShowHideDsShapesInfoTooltips = new();
    public static readonly RoutedCommand DebugFindDuplicates = new();
    public static readonly RoutedCommand DebugFindIncorrectDsPagesRefs = new();
    public static readonly RoutedCommand DebugFindIncorrectOpcTags = new();
    public static readonly RoutedCommand DebugFindIncorrectExpressions = new();

    public static readonly RoutedCommand SetMark0 = new();
    public static readonly RoutedCommand SetMark1 = new();
    public static readonly RoutedCommand SetMark2 = new();
    public static readonly RoutedCommand SetMark3 = new();
    public static readonly RoutedCommand SetMark4 = new();
    public static readonly RoutedCommand SetMark5 = new();
    public static readonly RoutedCommand SetMark6 = new();

    /// <summary>
    ///     The keys that run the commands above.
    ///     <para>
    ///         In the WPF editor most of these were WPF's own application commands, and WPF gave each
    ///         of them its usual keys - Ctrl+C to copy, Ctrl+V to paste, Delete to delete. The port
    ///         has commands of its own, which come with no keys, so the same ones are named here. The
    ///         keys of the commands that work on shapes are named by the view model that owns them.
    ///     </para>
    /// </summary>
    static DesignMainView()
    {
        New.InputGestures.Add(new KeyGesture(Key.N, KeyModifiers.Control));
        Open.InputGestures.Add(new KeyGesture(Key.O, KeyModifiers.Control));
        Save.InputGestures.Add(new KeyGesture(Key.S, KeyModifiers.Control));
        SaveAll.InputGestures.Add(new KeyGesture(Key.S, KeyModifiers.Control | KeyModifiers.Shift));
        Print.InputGestures.Add(new KeyGesture(Key.P, KeyModifiers.Control));
        Properties.InputGestures.Add(new KeyGesture(Key.F4));
        Find.InputGestures.Add(new KeyGesture(Key.F, KeyModifiers.Control));
        Replace.InputGestures.Add(new KeyGesture(Key.H, KeyModifiers.Control));
        Undo.InputGestures.Add(new KeyGesture(Key.Z, KeyModifiers.Control));
        Redo.InputGestures.Add(new KeyGesture(Key.Y, KeyModifiers.Control));
        Cut.InputGestures.Add(new KeyGesture(Key.X, KeyModifiers.Control));
        Copy.InputGestures.Add(new KeyGesture(Key.C, KeyModifiers.Control));
        Paste.InputGestures.Add(new KeyGesture(Key.V, KeyModifiers.Control));
        Delete.InputGestures.Add(new KeyGesture(Key.Delete));
        SelectAll.InputGestures.Add(new KeyGesture(Key.A, KeyModifiers.Control));
        Help.InputGestures.Add(new KeyGesture(Key.F1));
    }

    #endregion

    #region private functions

    private void AddCommandBindings()
    {
        DesignDsProjectViewModel vm = DesignDsProjectViewModel.Instance;

        CommandBindings.Add(new CommandBinding(Help, vm.HelpExecuted));
        CommandBindings.Add(new CommandBinding(Stop, vm.StopExecuted));
        CommandBindings.Add(new CommandBinding(Cut, vm.CutExecuted, vm.CutEnabled));
        CommandBindings.Add(new CommandBinding(Copy, vm.CopyExecuted, vm.CopyEnabled));
        CommandBindings.Add(new CommandBinding(Paste, vm.PasteExecuted, vm.PasteEnabled));
        CommandBindings.Add(new CommandBinding(Delete, vm.DeleteExecuted, vm.DeleteEnabled));
        CommandBindings.Add(new CommandBinding(SelectAll, vm.SelectAllExecuted));
        CommandBindings.Add(new CommandBinding(New, NewExecutedAsync));
        CommandBindings.Add(new CommandBinding(Open, OpenExecutedAsync));
        CommandBindings.Add(new CommandBinding(Save, SaveExecuted, SaveEnabled));
        CommandBindings.Add(new CommandBinding(SaveAs, SaveAsExecuted, SaveAsEnabled));
        CommandBindings.Add(new CommandBinding(Print, PrintExecuted, PrintEnabled));
        CommandBindings.Add(new CommandBinding(Undo, vm.UndoExecuted, vm.UndoEnabled));
        CommandBindings.Add(new CommandBinding(Redo, vm.RedoExecuted, vm.RedoEnabled));
        CommandBindings.Add(new CommandBinding(Properties, PropertiesExecuted, DsProjectLoaded));

        CommandBindings.Add(new CommandBinding(SaveAll, SaveAllExecuted, SaveAllEnabled));
        CommandBindings.Add(new CommandBinding(NewDsPageDrawing, NewDsPageDrawingExecuted, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(NewDsShapeDrawing, NewDsShapeDrawingExecuted, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(UpdateComplexDsShapesOnAllDsPages,
            (sender, e) => DoToolkitOperationAsync(UpdateComplexDsShapesOnAllDsPagesToolkitOperation, true),
            DsProjectLoaded));

        CommandBindings.Add(new CommandBinding(OpenDsPages, OpenDsPagesExecutedAsync, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(OpenFilesLocationOfDsPages, OpenFilesLocationOfDsPagesExecuted,
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(SetAsDsProjectStartDsPage, SetAsDsProjectStartDsPageExecuted,
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(OpenComplexDsShapes, OpenComplexDsShapesExecutedAsync,
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(OpenFilesLocationOfComplexDsShapes,
            OpenFilesLocationOfComplexDsShapesExecuted, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(ShowDsPageTypeObjectPropertiesCommand,
            ShowDsPageTypeObjectPropertiesExecuted, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(ShowDrawingPropertiesCommand, ShowDrawingPropertiesExecuted,
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(OpenDsShapeDrawingFromComplexDsShape,
            OpenDsShapeDrawingFromComplexDsShapeExecuted, OpenDsShapeDrawingFromComplexDsShapeEnabled));

        CommandBindings.Add(new CommandBinding(Run, RunExecuted, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(RunCurrent, RunCurrentExecuted, RunCurrentEnabled));

        CommandBindings.Add(new CommandBinding(ExportToXaml,
            (sender, e) => DoToolkitOperationAsync(ExportToXamlToolkitOperation, true), DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(ImportFromXaml,
            (sender, e) => DoToolkitOperationAsync(ImportFromXamlToolkitOperation, true), DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(AddDsPagesAndDsShapesFromLibrary,
            AddDsPagesAndDsShapesFromLibraryExecutedAsync, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(CreateDsPages,
            (sender, e) => DoToolkitOperationAsync(CreateDsPagesToolkitOperation, false), DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(UpdateDsPages,
            (sender, e) => DoToolkitOperationAsync(UpdateDsPagesToolkitOperation, true), DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(UpdateComplexDsShapesExtended,
            (sender, e) => DoToolkitOperationAsync(UpdateComplexDsShapesExtendedToolkitOperation, true),
            DsProjectLoaded));        

        CommandBindings.Add(new CommandBinding(Find, FindExecuted, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(Replace, ReplaceExecuted, DsProjectLoaded));

        CommandBindings.Add(new CommandBinding(DebugFindDuplicates,
            (sender, e) => ShowDebugFind(FindReplaceViewModel.DuplicatesQueryString), DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(DebugFindIncorrectDsPagesRefs,
            (sender, e) => ShowDebugFind(FindReplaceViewModel.IncorrectDsPagesRefsQueryString),
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(DebugFindIncorrectOpcTags,
            (sender, e) => ShowDebugFind(FindReplaceViewModel.IncorrectOpcTagsQueryString), DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(DebugFindIncorrectExpressions,
            (sender, e) => ShowDebugFind(FindReplaceViewModel.IncorrectExpressionsQueryString),
            DsProjectLoaded));

        CommandBindings.Add(new CommandBinding(RenameDsPage, RenameDsPageExecutedAsync, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(RenameComplexDsShape, RenameComplexDsShapeExecuted,
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(DeleteDsPages, DeleteDsPagesExecutedAsync, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(DeleteComplexDsShapes, DeleteComplexDsShapesExecutedAsync,
            DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(UpdateComplexDsShapesOnDsPages,
            UpdateComplexDsShapesOnSelectedDsPagesExecutedAsync, DsProjectLoaded));
        CommandBindings.Add(new CommandBinding(UpdateComplexDsShapesSize,
            (sender, e) => DoToolkitOperationAsync(
                UpdateComplexDsShapesSizeToolkitOperation, true,
                DsShapeDrawingInfosSelectionService.SelectedItems.Select(vm => vm.DrawingInfo).ToArray()),
            DsProjectLoaded));

        CommandBindings.Add(new CommandBinding(DiscreteMode, DiscreteModeExecuted));
        CommandBindings.Add(new CommandBinding(ShowHideDsShapesInfoTooltips,
            ShowHideDsShapesInfoTooltipsExecuted));

        CommandBindings.Add(new CommandBinding(SetMark0, SetMark0Executed));
        CommandBindings.Add(new CommandBinding(SetMark1, SetMark1Executed));
        CommandBindings.Add(new CommandBinding(SetMark2, SetMark2Executed));
        CommandBindings.Add(new CommandBinding(SetMark3, SetMark3Executed));
        CommandBindings.Add(new CommandBinding(SetMark4, SetMark4Executed));
        CommandBindings.Add(new CommandBinding(SetMark5, SetMark5Executed));
        CommandBindings.Add(new CommandBinding(SetMark6, SetMark6Executed));

        vm.AddCommandBindings(CommandBindings);
    }

    private DesignDrawingViewModel? FocusedDesignDrawingViewModel =>
        DesignDsProjectViewModel.Instance.FocusedDesignDrawingViewModel;

    private DesignDrawingCanvas? FocusedDesignDrawingCanvas =>
        FocusedDesignDrawingViewModel?.DesignControlsInfo?.DesignDrawingCanvas;

    private ScrollViewer? FocusedScrollViewer =>
        FocusedDesignDrawingViewModel?.DesignControlsInfo?.ScrollViewer;

    private SelectionService<DsPageDrawingInfoViewModel> DsPageDrawingInfosSelectionService =>
        DsPagesListView.ViewModel.DsPageDrawingInfosSelectionService;

    private SelectionService<DrawingInfoViewModel> DsShapeDrawingInfosSelectionService =>
        DsShapesListView.ViewModel.DsShapeDrawingInfosSelectionService;

    private void DsProjectLoaded(object? sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = DsProject.Instance.IsInitialized;
    }

    #region Project

    private async void NewExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        string? newDsProjectName = await InputBoxHelper.ShowAsync(
            Design.Properties.Resources.NewDsProjectNameInputDialogPrompt,
            Design.Properties.Resources.ProgressInfo_CreatingDsProject_Header,
            @"NewProject");
        if (String.IsNullOrWhiteSpace(newDsProjectName)) return;

        IStorageFolder? storageFolder = await FolderDialogHelper.OpenFolderAsync(
            Design.Properties.Resources.NewDsProjectFolderDialogDescription);
        if (storageFolder is null) return;

        var parentPath = storageFolder.TryGetLocalPath();
        if (String.IsNullOrEmpty(parentPath)) return;

        var newDsProjectDirectoryInfo = new DirectoryInfo(parentPath);
        if (!newDsProjectDirectoryInfo.Exists)
        {
            MessageBoxHelper.ShowError(Design.Properties.Resources.NewDsProjectDirectoryDoesNotExsist);
            return;
        }

        newDsProjectDirectoryInfo = new DirectoryInfo(Path.Combine(newDsProjectDirectoryInfo.FullName,
            Path.GetInvalidPathChars()
                .Aggregate(newDsProjectName, (current, c) => current.Replace(c.ToString(), @"_"))));

        if (!newDsProjectDirectoryInfo.Exists)
            try
            {
                newDsProjectDirectoryInfo.Create();
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex,
                    @"Cannot create dsProject directory: " + newDsProjectDirectoryInfo.FullName);
                MessageBoxHelper.ShowError(Design.Properties.Resources.NewDsProjectCannotCreateDirectory + @" " +
                                           Core.Properties.Resources.SeeErrorLogForDetails);
                return;
            }

        if (await DesignDsProjectViewModel.Instance.PrepareCloseDsProjectAsync()) return;

        await DesignDsProjectViewModel.Instance.CloseDsProjectAsync();

        DsPagesListView.ViewModel.DsPagesTreeViewItemsSource = null;

        var dsProjectFileName = Path.Combine(newDsProjectDirectoryInfo.FullName,
            Path.GetInvalidFileNameChars()
                .Aggregate(newDsProjectName, (current, c) => current.Replace(c.ToString(), @"_")) +
            DsProject.DsProjectFileExtension);

        using (DesignDsProjectViewModel.BusyCloser busyCloser =
               DesignDsProjectViewModel.Instance.GetBusyCloser())
        {
            await busyCloser.SetHeaderAsync(Design.Properties.Resources.ProgressInfo_CreatingDsProject_Header);

            await DsProject.CreateNewAsync(dsProjectFileName, DsProject.DsProjectModeEnum.DesktopDesignMode,
                busyCloser);
        }

        DesignDsProjectViewModel.Instance.RecentFilesCollectionManager.Add(dsProjectFileName);
    }

    private async void OpenExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        var dsProjectFileName = e.Parameter as string;

        if (String.IsNullOrEmpty(dsProjectFileName))
        {
            IStorageFile? storageFile = await FileDialogHelper.OpenFileAsync(
                Design.Properties.Resources.OpenMenu,
                new FilePickerFileType(@"*" + DsProject.DsProjectFileExtension)
                {
                    Patterns = new[] { @"*" + DsProject.DsProjectFileExtension }
                },
                FileDialogHelper.AllFilesFileType);
            if (storageFile is null) return;

            dsProjectFileName = storageFile.TryGetLocalPath();
            if (String.IsNullOrEmpty(dsProjectFileName)) return;
        }

        if (await DesignDsProjectViewModel.Instance.PrepareCloseDsProjectAsync()) return;

        await DesignDsProjectViewModel.Instance.CloseDsProjectAsync();

        DsPagesListView.ViewModel.DsPagesTreeViewItemsSource = null;

        await ReadDsProjectFromBinFileAsync(dsProjectFileName!);
    }

    /// <summary>
    ///     Opens a project, read-only when its directory cannot be written to.
    /// </summary>
    public async Task ReadDsProjectFromBinFileAsync(string dsProjectFileName)
    {
        var dsProjectDirectoryName = Path.GetDirectoryName(dsProjectFileName);
        var isReadOnly = false;
        if (Directory.Exists(dsProjectDirectoryName) &&
            !FileSystemHelper.IsDirectoryWritable(dsProjectDirectoryName))
        {
            MessageBoxHelper.ShowError(Design.Properties.Resources.DsProjectDirectoryWriteAccessError);
            isReadOnly = true;
        }

        using (DesignDsProjectViewModel.BusyCloser busyCloser =
               DesignDsProjectViewModel.Instance.GetBusyCloser())
        {
            await busyCloser.SetHeaderAsync(Design.Properties.Resources.ProgressInfo_LoadingDsProject_Header);

            await DsProject.ReadDsProjectFromBinFileAsync(dsProjectFileName,
                DsProject.DsProjectModeEnum.DesktopDesignMode,
                isReadOnly, CommandLineOptions.AutoConvert, @"", busyCloser);
        }

        if (!String.IsNullOrEmpty(DsProject.Instance.DsProjectFileFullName))
            DesignDsProjectViewModel.Instance.RecentFilesCollectionManager.Add(
                DsProject.Instance.DsProjectFileFullName!);
    }

    private void PropertiesExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        if (!DsProject.Instance.IsInitialized) return;

        switch (e.Parameter as string)
        {
            case @"Drawing":
            {
                if (FocusedDesignDrawingViewModel is null) return;
                DesignDsProjectViewModel.Instance.ShowDrawingPropertiesWindow(FocusedDesignDrawingViewModel);
            }
                return;
            case @"DsShape":
            {
                if (FocusedDesignDrawingViewModel is null) return;
                DesignDsProjectViewModel.Instance.ShowFirstSelectedDsShapePropertiesWindow(
                    FocusedDesignDrawingViewModel);
            }
                return;
            default:
            {
                Constants.ConstantsHelper.UpdateDsConstants(DsProject.Instance.DsConstantsCollection,
                    DsProject.Instance.DsConstantsCollection.OrderBy(gpi => gpi.Name).ToArray());
                byte[] originalBytes = GetDsProjectShortBytes();
                PropertiesWindow.Show(ClipboardHelper.GetTopLevel() as Window, DsProject.Instance,
                    DsProject.Instance.DsProjectFileFullName,
                    propertiesWindow =>
                    {
                        // The project is saved only when its properties were changed, which is what
                        // the WPF editor did on closing this window: what the project says about
                        // itself is compared with what it said when the window was opened.
                        if (originalBytes.AsSpan().SequenceEqual(GetDsProjectShortBytes())) return;

                        if (DsProject.Instance.SaveUnconditionally())
                        {
                            DsPagesListView.OnStartDsPageChanged();
                            MessageBoxHelper.ShowInfo(Design.Properties.Resources.DsProjectFileSavedToDiskMessageBox);
                        }
                    });
                return;
            }
        }
    }

    /// <summary>
    ///     The properties of the project as bytes, to tell whether they were changed.
    /// </summary>
    private static byte[] GetDsProjectShortBytes()
    {
        using (var memoryStream = new MemoryStream(1024 * 1024))
        {
            using (var writer = new SerializationWriter(memoryStream))
            {
                DsProject.Instance.SerializeOwnedData(writer, SerializationContext.ShortBytes);
            }

            return memoryStream.ToArray();
        }
    }

    #endregion

    #region Drawings

    private void SaveEnabled(object? sender, CanExecuteRoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel is null)
        {
            e.CanExecute = false;
            return;
        }

        e.CanExecute = FocusedDesignDrawingViewModel.Drawing.DataChangedFromLastSave;
    }

    private void SaveExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel is null) return;

        DesignDsProjectViewModel.SaveDrawings(new[] { FocusedDesignDrawingViewModel });
    }

    private void SaveAsEnabled(object? sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = FocusedDesignDrawingViewModel is not null;
    }

    private async void SaveAsExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel is null) return;

        DrawingBase drawing = FocusedDesignDrawingViewModel.Drawing;

        var xaml = XamlHelper.Save(drawing);
        var copyDrawing = XamlHelper.Load(xaml) as DrawingBase;
        if (copyDrawing is null) return;

        var cancelled = await DsProject.Instance.AskAndSetNewFileNameAsync(copyDrawing,
            Path.GetFileName(drawing.FileFullName));
        if (cancelled) return;

        var errorMessages = new List<string>();

        if (FileSystemHelper.Compare(drawing.FileFullName, copyDrawing.FileFullName))
            cancelled = await DsProject.Instance.SaveUnconditionallyAsync(drawing,
                DsProject.IfFileExistsActions.CreateBackup, true, errorMessages);
        else
            cancelled = await DsProject.Instance.SaveUnconditionallyAsync(copyDrawing,
                DsProject.IfFileExistsActions.CreateBackup, true, errorMessages);

        if (errorMessages.Count > 0) MessageBoxHelper.ShowError(String.Join("\n", errorMessages));

        if (!cancelled)
        {
            if (copyDrawing is DsPageDrawing)
                DsProject.Instance.OnDsPageDrawingsListChanged();
            else
                DsProject.Instance.OnDsShapeDrawingsListChanged();

            await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(
                new FileInfo(copyDrawing.FileFullName));
        }
    }

    private void PrintEnabled(object? sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = FocusedDesignDrawingViewModel is not null;
    }

    private void PrintExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel is null || FocusedDesignDrawingCanvas is null) return;

        FocusedDesignDrawingCanvas.DesignDrawingViewModel.SelectionService.ClearSelection();

        // Avalonia has no print dialog of its own, so the drawing goes out as a picture the author
        // can print from anywhere. The WPF editor printed the same visual directly.
        _ = PrintHelper.SaveDrawingAsImageAsync(FocusedDesignDrawingCanvas,
            FocusedDesignDrawingViewModel.Drawing.Name);
    }

    private void SaveAllEnabled(object? sender, CanExecuteRoutedEventArgs e)
    {
        if (!DsProject.Instance.IsInitialized)
        {
            e.CanExecute = false;
            return;
        }

        e.CanExecute = false;

        foreach (DesignDrawingViewModel designerDrawingViewModel in
                 DesignDsProjectViewModel.Instance.OpenedDesignDrawingViewModels)
            if (designerDrawingViewModel.Drawing.DataChangedFromLastSave)
                e.CanExecute = true;
    }

    private void SaveAllExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DesignDsProjectViewModel.SaveDrawings(DesignDsProjectViewModel.Instance.OpenedDesignDrawingViewModels);
    }

    private void NewDsPageDrawingExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DesignDsProjectViewModel.Instance.NewDsPageDrawingWithFileAndOpenAsync();
    }

    private void NewDsShapeDrawingExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DesignDsProjectViewModel.Instance.NewDsShapeDrawingWithFileAndOpenAsync();
    }

    private async void OpenDsPagesExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        foreach (DsPageDrawingInfoViewModel dsPageDrawingInfoViewModel in
                 DsPageDrawingInfosSelectionService.SelectedItems.OrderBy(pvm => pvm.Number).Take(30))
            await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(
                new FileInfo(dsPageDrawingInfoViewModel.DrawingInfo.FileFullName));
    }

    private async void OpenComplexDsShapesExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        foreach (DrawingInfoViewModel drawingInfoViewModel in
                 DsShapeDrawingInfosSelectionService.SelectedItems.Take(30))
            await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(
                new FileInfo(drawingInfoViewModel.DrawingInfo.FileFullName));
    }

    private void OpenFilesLocationOfDsPagesExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        OpenFilesLocations(DsPageDrawingInfosSelectionService.SelectedItems
            .Select(vm => vm.DrawingInfo).ToArray());
    }

    private void OpenFilesLocationOfComplexDsShapesExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        OpenFilesLocations(DsShapeDrawingInfosSelectionService.SelectedItems
            .Select(vm => vm.DrawingInfo).ToArray());
    }

    private void OpenFilesLocations(DrawingInfo[] drawingInfos)
    {
        if (drawingInfos.Length == 0) return;

        FileLocationHelper.OpenFolderAndSelectFiles(
            Path.GetDirectoryName(drawingInfos[0].FileFullName),
            drawingInfos.Select(di => di.FileFullName).ToArray());
    }

    private void SetAsDsProjectStartDsPageExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DsPageDrawingInfoViewModel? dsPageDrawingInfoViewModel =
            DsPageDrawingInfosSelectionService.SelectedItems.FirstOrDefault();
        if (dsPageDrawingInfoViewModel is null) return;

        DsProject.Instance.RootWindowProps.FileRelativePath =
            DsProject.Instance.GetFileRelativePath(dsPageDrawingInfoViewModel.DrawingInfo.FileFullName);
        DsProject.Instance.SaveUnconditionally();

        DsPagesListView.OnStartDsPageChanged();
    }

    private void ShowDsPageTypeObjectPropertiesExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        ShowDsPageTypeObjectProperties(DsPageDrawingInfosSelectionService.SelectedItems.FirstOrDefault());
    }

    private async void ShowDrawingPropertiesExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DrawingInfoViewModel? drawingInfoViewModel =
            DsPageDrawingInfosSelectionService.SelectedItems.FirstOrDefault() as DrawingInfoViewModel ??
            DsShapeDrawingInfosSelectionService.SelectedItems.FirstOrDefault();
        if (drawingInfoViewModel is null) return;

        DesignDrawingViewModel? designDrawingViewModel =
            await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(
                new FileInfo(drawingInfoViewModel.DrawingInfo.FileFullName));
        if (designDrawingViewModel is null) return;

        DesignDsProjectViewModel.Instance.ShowDrawingPropertiesWindow(designDrawingViewModel);
    }

    private void OpenDsShapeDrawingFromComplexDsShapeEnabled(object? sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = FocusedDesignDrawingViewModel is not null &&
                       FocusedDesignDrawingViewModel.SelectionService.SelectedItems
                           .Any(svm => svm.DsShape is DsShapes.ComplexDsShape);
    }

    private void OpenDsShapeDrawingFromComplexDsShapeExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DesignDsProjectViewModel.Instance.OpenDsShapeDrawingFromComplexDsShapeAsync();
    }

    #endregion

    #region Library and toolkit

    /// <summary>
    ///     Copies pages and shapes the author picks from a library into the project.
    /// </summary>
    private async void AddDsPagesAndDsShapesFromLibraryExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        Window? ownerWindow = OwnerWindow;
        if (ownerWindow is null) return;

        var dialog = new AddDrawingsFromLibraryDialog();
        await dialog.ShowDialog(ownerWindow);
        if (!dialog.DialogResult) return;

        DrawingInfo[] drawingInfos = dialog.DrawingInfos.ToArray();

        string? filesExists = null;
        string? filesNotCopied = null;

        foreach (DrawingInfo drawingInfo in drawingInfos)
            try
            {
                await DsProject.Instance.CopyDrawingToDsProjectAsync(new FileInfo(drawingInfo.FileFullName));
            }
            catch (ArgumentException)
            {
                filesExists += drawingInfo.Name + @"; ";
            }
            catch (Exception)
            {
                filesNotCopied += drawingInfo.Name + @"; ";
            }

        DsProject.Instance.OnDsShapeDrawingsListChanged();
        DsProject.Instance.OnDsPageDrawingsListChanged();

        string? errorString = null;
        if (filesExists is not null)
            errorString += Design.Properties.Resources.FilesExists + @" " + filesExists + Environment.NewLine;
        if (filesNotCopied is not null)
            errorString += Design.Properties.Resources.UncknownReason + @" " + filesNotCopied +
                           Environment.NewLine;

        if (errorString is not null)
            MessageBoxHelper.ShowWarning(Core.Properties.Resources.DoneWithErrors + @". " +
                                         Design.Properties.Resources.CannotCopyFiles + @"." +
                                         Environment.NewLine + errorString);
        else
            MessageBoxHelper.ShowInfo(Core.Properties.Resources.Done);
    }

    /// <summary>
    ///     Writes the pages the author picks out as one XAML file.
    /// </summary>
    private async Task<ToolkitOperationResult> ExportToXamlToolkitOperation(IProgressInfo progressInfo,
        object? parameter)
    {
        IStorageFile? file = await FileDialogHelper.SaveFileAsync(
            Design.Properties.Resources.ExportToXamlSaveAsDialogTitle, null,
            XamlFileType, FileDialogHelper.AllFilesFileType);
        if (file is null) return ToolkitOperationResult.Cancelled;

        var xamlFileName = file.TryGetLocalPath();
        if (String.IsNullOrEmpty(xamlFileName)) return ToolkitOperationResult.Cancelled;

        MessageBoxHelper.ShowInfo(Design.Properties.Resources.ExportToXamlGetDsPageDrawingInfosListFromUser);

        List<DrawingInfo>? drawingInfos = await DsProject.Instance.GetDrawingInfosListFromUserAsync();
        if (drawingInfos is null || drawingInfos.Count == 0) return ToolkitOperationResult.Cancelled;

        return await DsProject.Instance.ExportToXamlAsync(xamlFileName, drawingInfos, progressInfo);
    }

    /// <summary>
    ///     Reads pages back in from a XAML file written that way.
    /// </summary>
    private async Task<ToolkitOperationResult> ImportFromXamlToolkitOperation(IProgressInfo progressInfo,
        object? parameter)
    {
        IReadOnlyList<IStorageFile> files = await FileDialogHelper.OpenFilesAsync(
            Design.Properties.Resources.ImportFromXamlDialogTitle, DsProject.Instance.DsProjectPath,
            XamlFileType, FileDialogHelper.AllFilesFileType);
        if (files.Count == 0) return ToolkitOperationResult.Cancelled;

        var xamlFileName = files[0].TryGetLocalPath();
        if (String.IsNullOrEmpty(xamlFileName)) return ToolkitOperationResult.Cancelled;

        return await DsProject.Instance.ImportFromXamlAsync(xamlFileName, progressInfo);
    }

    /// <summary>
    ///     Makes a page out of each picture the author chooses.
    /// </summary>
    private async Task<ToolkitOperationResult> CreateDsPagesToolkitOperation(IProgressInfo progressInfo,
        object? parameter)
    {
        var toolkitOperationOptions = await ToolkitOperationOptionsDialog.ShowDialogAsync(
            new DsProjectExtensions.CreateDsPagesToolkitOperationOptions(),
            Core.Properties.Resources.SpecifyToolkitOperationOptionsMessage)
            as DsProjectExtensions.CreateDsPagesToolkitOperationOptions;
        if (toolkitOperationOptions is null) return ToolkitOperationResult.Cancelled;

        MessageBoxHelper.ShowInfo(Design.Properties.Resources.CreateDsPagesSelectImageFilesMessageBox);

        string[] fileNames = await PickFilesAsync();
        if (fileNames.Length == 0) return ToolkitOperationResult.Cancelled;

        return await DsProject.Instance.CreateDsPagesToolkitOperationAsync(fileNames, toolkitOperationOptions,
            progressInfo);
    }

    /// <summary>
    ///     Brings the pages made that way up to date with the pictures they came from.
    /// </summary>
    private async Task<ToolkitOperationResult> UpdateDsPagesToolkitOperation(IProgressInfo progressInfo,
        object? parameter)
    {
        var toolkitOperationOptions = await ToolkitOperationOptionsDialog.ShowDialogAsync(
            new DsProjectExtensions.UpdateDsPagesToolkitOperationOptions(),
            Core.Properties.Resources.SpecifyToolkitOperationOptionsMessage)
            as DsProjectExtensions.UpdateDsPagesToolkitOperationOptions;
        if (toolkitOperationOptions is null) return ToolkitOperationResult.Cancelled;

        MessageBoxHelper.ShowInfo(Design.Properties.Resources.UpdateDsPagesSelectImageFilesMessageBox);

        string[] fileNames = await PickFilesAsync();
        if (fileNames.Length == 0) return ToolkitOperationResult.Cancelled;

        return await DsProject.Instance.UpdateDsPagesToolkitOperationAsync(fileNames, toolkitOperationOptions,
            progressInfo);
    }

    /// <summary>
    ///     Brings the complex shapes up to date with options the author gives, over the pages they
    ///     pick or over all of them.
    /// </summary>
    private async Task<ToolkitOperationResult> UpdateComplexDsShapesExtendedToolkitOperation(
        IProgressInfo progressInfo, object? parameter)
    {
        var toolkitOperationOptions = await ToolkitOperationOptionsDialog.ShowDialogAsync(
            new DsProjectExtensions.UpdateComplexDsShapesToolkitOperationOptions(),
            Core.Properties.Resources.SpecifyToolkitOperationOptionsMessage)
            as DsProjectExtensions.UpdateComplexDsShapesToolkitOperationOptions;
        if (toolkitOperationOptions is null) return ToolkitOperationResult.Cancelled;

        DrawingInfo[]? updatingDrawingInfos = null;
        if (!toolkitOperationOptions.UpdateOnAllDsPages)
        {
            MessageBoxHelper.ShowInfo(
                Design.Properties.Resources.UpdateComplexDsShapes_GetDsPageDrawingInfosListFromUser);

            List<DrawingInfo>? drawingInfos = await DsProject.Instance.GetDrawingInfosListFromUserAsync();
            if (drawingInfos is null || drawingInfos.Count == 0) return ToolkitOperationResult.Cancelled;

            updatingDrawingInfos = drawingInfos.ToArray();
        }

        return await DsProject.Instance.UpdateComplexDsShapesAsync(updatingDrawingInfos,
            toolkitOperationOptions, progressInfo);
    }

    private static async Task<string[]> PickFilesAsync()
    {
        IReadOnlyList<IStorageFile> files = await FileDialogHelper.OpenFilesAsync(
            Core.Properties.Resources.SpecifyToolkitOperationOptionsMessage,
            DsProject.Instance.DsProjectPath, FileDialogHelper.AllFilesFileType);

        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
    }

    private static FilePickerFileType XamlFileType => new(@"XAML files")
    {
        Patterns = new[] { @"*.xaml", @"*.axaml" }
    };

    #endregion

    #region Find and replace

    private void FindExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        FindReplaceDialog.ShowAsFind(OwnerWindow);
    }

    private void ReplaceExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        FindReplaceDialog.ShowAsReplace(OwnerWindow);
    }

    /// <summary>
    ///     One of the four searches of the Debug tab. They are the find dialog with a query it knows
    ///     by name, which is what the WPF editor did.
    /// </summary>
    private void ShowDebugFind(string queryString)
    {
        FindReplaceDialog.ShowAsDebugFind(queryString, OwnerWindow);
    }

    private Window? OwnerWindow => TopLevel.GetTopLevel(this) as Window;

    #endregion

    #region Pages and shapes lists

    /// <summary>
    ///     Renames a page: the file is copied under the new name and the old one is deleted, so that
    ///     the folder of files belonging to the page comes along.
    /// </summary>
    private async void RenameDsPageExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        var oldDrawingInfo = e.Parameter as DrawingInfo;
        if (oldDrawingInfo is null) return;

        string? newName = await InputBoxHelper.ShowAsync(
            Design.Properties.Resources.InputNewDsPageDrawingName,
            Design.Properties.Resources.RenameDsPageText,
            oldDrawingInfo.Name);
        if (String.IsNullOrWhiteSpace(newName) ||
            StringHelper.CompareIgnoreCase(newName, oldDrawingInfo.Name)) return;

        var oldDrawingFileInfo = new FileInfo(oldDrawingInfo.FileFullName);
        var newDrawingFileInfo = new FileInfo(Path.Combine(oldDrawingFileInfo.DirectoryName ?? @"",
            newName + DsProject.DsPageFileExtension));

        if (newDrawingFileInfo.Exists)
        {
            MessageBoxHelper.ShowInfo(Design.Properties.Resources.NameErrorDsPageDrawing);
            return;
        }

        DesignDrawingViewModel? designDrawingViewModel =
            DesignDsProjectViewModel.Instance.FindOpenedDrawingViewModel(oldDrawingFileInfo);
        if (designDrawingViewModel is not null)
            if (await DesignDsProjectViewModel.Instance.CloseDrawingAsync(designDrawingViewModel))
                return;

        try
        {
            await DsProject.Instance.DrawingCopyAsync(oldDrawingFileInfo, newDrawingFileInfo);

            DsProject.Instance.DrawingDelete(oldDrawingFileInfo);

            if (designDrawingViewModel is not null)
                await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(newDrawingFileInfo);
        }
        catch (Exception ex)
        {
            DsProject.LoggersSet.Logger.LogError(ex, @"");
            MessageBoxHelper.ShowError(Design.Properties.Resources.RenameDsPageError + @" " +
                                       Core.Properties.Resources.SeeErrorLogForDetails);
        }

        DsProject.Instance.OnDsPageDrawingsListChanged();
    }

    /// <summary>
    ///     Renaming a complex shape does nothing, as in the WPF editor: its note there says the
    ///     picture of the shape stays in memory after the drawing is closed, so the renamed file
    ///     would go on being drawn under its old name.
    /// </summary>
    private void RenameComplexDsShapeExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
    }

    private async void DeleteDsPagesExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        DrawingInfo[] drawingInfos = DsPageDrawingInfosSelectionService.SelectedItems
            .Select(vm => vm.DrawingInfo).ToArray();
        if (drawingInfos.Length == 0) return;

        if (await MessageBoxHelper.AskYesNoCancelAsync(
                Core.Properties.Resources.MessageDeleteDsPagesQuestion) != true) return;

        DeleteDrawings(drawingInfos);

        DsProject.Instance.OnDsPageDrawingsListChanged();
    }

    private async void DeleteComplexDsShapesExecutedAsync(object? sender, ExecutedRoutedEventArgs e)
    {
        DrawingInfo[] drawingInfos = DsShapeDrawingInfosSelectionService.SelectedItems
            .Select(vm => vm.DrawingInfo).ToArray();
        if (drawingInfos.Length == 0) return;

        if (await MessageBoxHelper.AskYesNoCancelAsync(
                Core.Properties.Resources.MessageDeleteComplexDsShapesQuestion) != true) return;

        DeleteDrawings(drawingInfos);

        DsProject.Instance.OnDsShapeDrawingsListChanged();
    }

    /// <summary>
    ///     Closes each drawing that is open and deletes its file. The first failure stops the run, as
    ///     in the WPF editor.
    /// </summary>
    private void DeleteDrawings(DrawingInfo[] drawingInfos)
    {
        foreach (DrawingInfo drawingInfo in drawingInfos)
        {
            var drawingFileInfo = new FileInfo(drawingInfo.FileFullName);

            DesignDrawingViewModel? designDrawingViewModel =
                DesignDsProjectViewModel.Instance.FindOpenedDrawingViewModel(drawingFileInfo);
            if (designDrawingViewModel is not null)
                DesignDsProjectViewModel.Instance.CloseDrawingUnconditionally(designDrawingViewModel);

            try
            {
                DsProject.Instance.DrawingDelete(drawingFileInfo);
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"");
                MessageBoxHelper.ShowError(Design.Properties.Resources.DeleteDrawingError + @" " +
                                           Core.Properties.Resources.SeeErrorLogForDetails);
                break;
            }
        }
    }

    /// <summary>
    ///     Brings the complex shapes used on the selected pages up to date with the shape drawings
    ///     they came from. Only those pages are touched; the pages that were open are reopened after.
    /// </summary>
    private async void UpdateComplexDsShapesOnSelectedDsPagesExecutedAsync(object? sender,
        ExecutedRoutedEventArgs e)
    {
        DrawingInfo[] drawingInfos = DsPageDrawingInfosSelectionService.SelectedItems
            .Select(vm => vm.DrawingInfo).ToArray();
        if (drawingInfos.Length == 0) return;

        ToolkitOperationResult toolkitOperationResult;

        var closedDrawingFileInfos = new List<FileInfo>();

        foreach (DrawingInfo drawingInfo in drawingInfos)
        {
            DesignDrawingViewModel? drawingViewModel =
                DesignDsProjectViewModel.Instance.FindOpenedDrawingViewModel(
                    new FileInfo(drawingInfo.FileFullName));
            if (drawingViewModel is not null)
            {
                closedDrawingFileInfos.Add(new FileInfo(drawingViewModel.Drawing.FileFullName));

                if (await DesignDsProjectViewModel.Instance.CloseDrawingAsync(drawingViewModel)) return;
            }
        }

        try
        {
            using (DesignDsProjectViewModel.BusyCloser busyCloser =
                   DesignDsProjectViewModel.Instance.GetBusyCloser())
            {
                toolkitOperationResult =
                    await DsProject.Instance.UpdateComplexDsShapesAsync(drawingInfos, null, busyCloser);
            }
        }
        catch (Exception ex)
        {
            DsProject.LoggersSet.Logger.LogError(ex, @"");
            MessageBoxHelper.ShowError(Core.Properties.Resources.ToolkitOperationError + @". " +
                                       Core.Properties.Resources.SeeErrorLogForDetails);
            return;
        }

        foreach (FileInfo closedDrawingFileInfo in closedDrawingFileInfos)
            await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(closedDrawingFileInfo);

        switch (toolkitOperationResult)
        {
            case ToolkitOperationResult.Done:
                MessageBoxHelper.ShowInfo(Core.Properties.Resources.Done);
                break;
            case ToolkitOperationResult.DoneWithErrors:
                MessageBoxHelper.ShowWarning(Core.Properties.Resources.DoneWithErrors + @". " +
                                             Core.Properties.Resources.SeeErrorLogForDetails);
                break;
        }
    }

    /// <summary>
    ///     Puts the complex shapes named by the selection back to the size of the shape drawing they
    ///     came from, on the pages the author picks.
    /// </summary>
    private async Task<ToolkitOperationResult> UpdateComplexDsShapesSizeToolkitOperation(
        IProgressInfo progressInfo, object? parameter)
    {
        var dsShapeDrawingInfos = parameter as DrawingInfo[];
        if (dsShapeDrawingInfos is null || dsShapeDrawingInfos.Length == 0)
            return ToolkitOperationResult.Cancelled;

        MessageBoxHelper.ShowInfo(
            Design.Properties.Resources.UpdateComplexDsShapes_GetDsPageDrawingInfosListFromUser);

        List<DrawingInfo>? drawingInfos = await DsProject.Instance.GetDrawingInfosListFromUserAsync();
        if (drawingInfos is null || drawingInfos.Count == 0) return ToolkitOperationResult.Cancelled;

        var toolkitOperationOptions = new DsProjectExtensions.UpdateComplexDsShapesToolkitOperationOptions
        {
            ComplexDsShapeNames = String.Join(@",", dsShapeDrawingInfos.Select(di => di.Name)),
            ResetSizeToOriginal = true
        };

        return await DsProject.Instance.UpdateComplexDsShapesAsync(drawingInfos.ToArray(),
            toolkitOperationOptions, progressInfo);
    }

    #endregion

    #region Marks

    private void SetMark0Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(0);

    private void SetMark1Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(1);

    private void SetMark2Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(2);

    private void SetMark3Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(3);

    private void SetMark4Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(4);

    private void SetMark5Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(5);

    private void SetMark6Executed(object? sender, ExecutedRoutedEventArgs e) => SetMarkAsync(6);

    /// <summary>
    ///     Marks the selected pages with a colour, which is the dot the pages list shows in front of
    ///     them.
    /// </summary>
    private async void SetMarkAsync(int drawingMark)
    {
        DsPageDrawingInfoViewModel[] selectedItems = DsPageDrawingInfosSelectionService.SelectedItems;
        if (selectedItems.Length == 0) return;

        using (DesignDsProjectViewModel.BusyCloser busyCloser =
               DesignDsProjectViewModel.Instance.GetBusyCloser())
        {
            await busyCloser.RefreshProgressBarAsync(0, selectedItems.Length);

            var i = 0;
            foreach (DsPageDrawingInfoViewModel dsPageDrawingInfoViewModel in selectedItems)
            {
                await SetMarkAsync(drawingMark, dsPageDrawingInfoViewModel.DrawingInfo);

                i += 1;
                await busyCloser.RefreshProgressBarAsync(i, selectedItems.Length);
            }
        }

        DsProject.Instance.OnDsPageDrawingsListChanged();
    }

    private async Task SetMarkAsync(int drawingMark, DrawingInfo drawingInfo)
    {
        DesignDrawingViewModel? openedDrawingViewModel =
            DesignDsProjectViewModel.Instance.OpenedDesignDrawingViewModels.FirstOrDefault(
                dvm => FileSystemHelper.Compare(dvm.Drawing.FileFullName, drawingInfo.FileFullName));
        if (openedDrawingViewModel is not null)
        {
            openedDrawingViewModel.Drawing.Mark = drawingMark;
            return;
        }

        DrawingBase? drawing =
            await DsProject.ReadDrawingAsync(drawingInfo.FileFullName, true, true);
        if (drawing is null) return;

        drawing.Mark = drawingMark;

        await DsProject.Instance.SaveUnconditionallyAsync(drawing,
            DsProject.IfFileExistsActions.CreateBackupAndWarn, false);
    }

    #endregion

    #region View

    private void DiscreteModeExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DesignDsProjectViewModel.Instance.DiscreteMode = DiscreteModeButton.IsChecked == true;
    }

    private void ShowHideDsShapesInfoTooltipsExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        DesignDsProjectViewModel.Instance.ShowDsShapesInfoTooltips =
            ShowHideDsShapesInfoTooltipsButton.IsChecked == true;
    }

    private void Button100PercentOnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        DesignDsProjectViewModel.Instance.SetDesignDrawingViewScale(1, new Point(0.5, 0.5));
    }

    private void ButtonFullDrawingOnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel is null) return;
        ScrollViewer? focusedScrollViewer = FocusedScrollViewer;
        double viewScale;
        if (focusedScrollViewer is not null)
            viewScale = DesignDrawingView.GetFullDrawingViewScale(focusedScrollViewer,
                FocusedDesignDrawingViewModel);
        else viewScale = 1;
        DesignDsProjectViewModel.Instance.SetDesignDrawingViewScale(viewScale, new Point(0.5, 0.5));
        DesignDrawingView.ShowOnViewportCenter(FocusedDesignDrawingViewModel,
            FocusedDesignDrawingViewModel.Width / 2, FocusedDesignDrawingViewModel.Height / 2);
    }

    private void ButtonCenterOnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel is null) return;
        DesignDrawingView.ShowOnViewportCenter(FocusedDesignDrawingViewModel,
            FocusedDesignDrawingViewModel.Width / 2, FocusedDesignDrawingViewModel.Height / 2);
    }

    #endregion

    #region Running the interface being edited

    private void RunExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        RunDsProjectAsync();
    }

    private void RunCurrentEnabled(object? sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = DsProject.Instance.IsInitialized &&
                       FocusedDesignDrawingViewModel?.Drawing is DsPageDrawing;
    }

    private void RunCurrentExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        if (FocusedDesignDrawingViewModel?.Drawing is not DsPageDrawing) return;

        RunDsProjectAsync(new FileInfo(FocusedDesignDrawingViewModel.Drawing.FileFullName));
    }

    #endregion

    #region Toolkit

    private async Task<ToolkitOperationResult> UpdateComplexDsShapesOnAllDsPagesToolkitOperation(
        IProgressInfo progressInfo, object? parameter)
    {
        return await DsProject.Instance.UpdateComplexDsShapesAsync(null, null, progressInfo);
    }

    /// <summary>
    ///     Runs a toolkit operation: closes the drawings it needs closed, shows the busy indicator
    ///     while it works, opens the drawings again and says how it went.
    /// </summary>
    private async void DoToolkitOperationAsync(
        Func<IProgressInfo, object?, Task<ToolkitOperationResult>> toolkitOperationFunc,
        bool closeAllDrawings, object? parameter = null)
    {
        var selectedDrawingViewModelIndex = DesignDsProjectViewModel.Instance.SelectedDesignDrawingIndex;
        var closedDrawingInfos = new List<DrawingInfo>();
        if (closeAllDrawings)
            if (await DesignDsProjectViewModel.Instance.CloseAllDrawingsAsync(closedDrawingInfos))
                return;

        ToolkitOperationResult toolkitOperationResult;

        try
        {
            using (DesignDsProjectViewModel.BusyCloser busyCloser =
                   DesignDsProjectViewModel.Instance.GetBusyCloser())
            {
                toolkitOperationResult = await toolkitOperationFunc(busyCloser, parameter);
            }
        }
        catch (Exception ex)
        {
            DsProject.LoggersSet.Logger.LogError(ex, Core.Properties.Resources.ToolkitOperationError);
            MessageBoxHelper.ShowError(Core.Properties.Resources.ToolkitOperationError + @". " +
                                       Core.Properties.Resources.SeeErrorLogForDetails);
            toolkitOperationResult = ToolkitOperationResult.Cancelled;
        }

        foreach (DrawingInfo closedDrawingInfo in closedDrawingInfos)
            await DesignDsProjectViewModel.Instance.ShowOrOpenDrawingAsync(
                new FileInfo(closedDrawingInfo.FileFullName));
        DesignDsProjectViewModel.Instance.SelectedDesignDrawingIndex = selectedDrawingViewModelIndex;

        switch (toolkitOperationResult)
        {
            case ToolkitOperationResult.Done:
                MessageBoxHelper.ShowInfo(Core.Properties.Resources.Done);
                break;
            case ToolkitOperationResult.DoneWithErrors:
                MessageBoxHelper.ShowWarning(Core.Properties.Resources.DoneWithErrors + @". " +
                                             Core.Properties.Resources.SeeErrorLogForDetails);
                break;
        }
    }

    /// <summary>
    ///     Runs the toolkit operation an addon registered under this name, which is how the editor is
    ///     asked from a command line to do one thing and be done.
    /// </summary>
    private void DoToolkitOperationByName(string toolkitOperationName)
    {
        ToolkitOperation? toolkitOperation = Addons.AddonsManager.GetToolkitOperations()
            .FirstOrDefault(o => StringHelper.CompareIgnoreCase(o.GetType().Name, toolkitOperationName));
        if (toolkitOperation is null) return;
        if (!toolkitOperation.IsLicensed)
        {
            MessageBoxHelper.ShowError(@"Toolkit is not licensed. The operation is not available.");
            return;
        }

        ToolkitOperation o = toolkitOperation;
        DoToolkitOperationAsync(
            (pi, p) => o.DoWork(pi, p, CommandLineOptions.ToolkitOperationsSilent), o.CloseAllDrawings);
    }

    /// <summary>
    ///     Adds to the Toolkit tab of the ribbon a button for every operation the addons bring.
    /// </summary>
    private void FillInToolkitRibbonTab()
    {
        Avalonia.Collections.AvaloniaList<Controls.Ribbon.RibbonGroupBox> groups =
            ToolkitRibbonTabItem.Groups;

        groups.Clear();
        groups.Add(DsPagesToolkitRibbonGroupBox);

        foreach (ToolkitOperation toolkitOperation in Addons.AddonsManager.GetToolkitOperations())
        {
            // An operation whose addon licence is not held is left out of the ribbon entirely.
            if (!toolkitOperation.IsLicensed) continue;

            Controls.Ribbon.RibbonGroupBox? group = groups.FirstOrDefault(
                rg => StringHelper.CompareIgnoreCase(rg.Header as string, toolkitOperation.RibbonGroup));
            if (group is null)
            {
                group = new Controls.Ribbon.RibbonGroupBox { Header = toolkitOperation.RibbonGroup };
                groups.Add(group);
            }

            ToolkitOperation o = toolkitOperation;
            var button = new Controls.Ribbon.RibbonButton
            {
                Tag = toolkitOperation,
                Padding = new Thickness(5, 2, 5, 2),
                Header = toolkitOperation.ButtonText,
                SizeDefinition = Controls.Ribbon.RibbonControlSize.Small,
                Command = new RelayCommand(
                    obj => DoToolkitOperationAsync(
                        (pi, p) => o.DoWork(pi, p, CommandLineOptions.ToolkitOperationsSilent),
                        o.CloseAllDrawings),
                    obj => DsProject.Instance.IsInitialized, true)
            };
            ToolTip.SetTip(button, toolkitOperation.ButtonToolTip);

            group.Items.Add(button);
        }
    }

    #endregion

    #region Running the interface being edited

    /// <summary>
    ///     Saves what is open and starts the player on this project, beside the executable of the
    ///     editor. Starting it again closes the one started before.
    /// </summary>
    private async void RunDsProjectAsync(FileInfo? startDsPageFileInfo = null)
    {
        var designerFileFullName = Process.GetCurrentProcess().MainModule?.FileName ?? @"";
        var binDirectoryFullName = Path.GetDirectoryName(designerFileFullName) ?? @"";
        var playExeFileFullName = Path.Combine(binDirectoryFullName, PlayExeFileName);

        if (!File.Exists(playExeFileFullName))
        {
            DsProject.LoggersSet.Logger.LogCritical($"Cannot find '{playExeFileFullName}'");
            MessageBoxHelper.ShowError(Core.Properties.Resources.SeeErrorLogForDetails);
            return;
        }

        DesignDsProjectViewModel.SaveDrawings(DesignDsProjectViewModel.Instance.OpenedDesignDrawingViewModels);

        await DsProject.Instance.AllDsPagesCacheSaveAsync();

        string exeFileFullName;
        string arguments;
        if (OperatingSystem.IsWindows())
        {
            exeFileFullName = playExeFileFullName;
            arguments = @"";
        }
        else
        {
            exeFileFullName = @"/usr/bin/dotnet";
            arguments = Path.Combine(binDirectoryFullName, @"Cdt.Operator.Play.dll") + " ";
        }

        arguments += @"-p """ + DsProject.Instance.DsProjectFileFullName + @"""";

        if (startDsPageFileInfo is not null)
            arguments += @" -start """ +
                         DsProject.Instance.GetFileRelativePath(startDsPageFileInfo.FullName) +
                         @"""";

        // Tells the player it was started from the editor.
        arguments += @" -r 1";

        if (_previewSszOperatorProcess is not null && !_previewSszOperatorProcess.HasExited)
            try
            {
                _previewSszOperatorProcess.CloseMainWindow();
            }
            catch (Exception)
            {
            }

        _previewSszOperatorProcess = Process.Start(new ProcessStartInfo(exeFileFullName, arguments)
        {
            WorkingDirectory = binDirectoryFullName
        });
    }

    #endregion

    #region private fields

    /// <summary>
    ///     The player that goes with this editor. The WPF editor derived the name from its own by
    ///     replacing the ending; here the editor and the player are one pair of names.
    /// </summary>
    private const string PlayExeFileName = @"Cdt.Operator.Play.exe";

    private Process? _previewSszOperatorProcess;

    #endregion

    #endregion
}
