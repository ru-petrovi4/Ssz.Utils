using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Ssz.Operator.Core.Constants;
using Ssz.Utils;

namespace Ssz.Operator.Core.VisualEditors.PropertyGridTypeEditors.DsConstantsCollection
{
    /// <summary>
    ///     The constants of a shape or a page, shown as a table. Where the author may add and remove
    ///     constants (the project and the drawings) every column is theirs to change; elsewhere what
    ///     constants there are comes from the shape itself, and only their values are.
    ///     <para>
    ///         Ported from the WPF editor. The table edits copies of the constants, which go into the
    ///         object as soon as a cell is done with, a row is added or removed, or values are pasted.
    ///         Copying and pasting a column of values, which is how a page of many shapes is filled
    ///         in, works as it did.
    ///     </para>
    /// </summary>
    public partial class CollectionTypeEditor : UserControl, ITypeEditor, IPropertyGridItem
    {
        #region construction and destruction

        public CollectionTypeEditor()
        {
            InitializeComponent();

            MainDataGrid.BeginningEdit += (_, _) => _isEditing = true;
            MainDataGrid.CellEditEnded += (_, _) =>
            {
                _isEditing = false;
                WriteBack();
            };

            // A change made to the constants elsewhere (an undo, for one) is picked up, and what is
            // typed is written even if no cell is ever left, as the WPF grid refreshed its editors.
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _refreshTimer.Tick += (_, _) =>
            {
                if (!_isEditing) RefreshForPropertyGrid();
            };
        }

        #endregion

        #region public functions

        public Control ResolveEditor(PropertyItemViewModel propertyItem)
        {
            DataContext = propertyItem;

            if (propertyItem.Value is ObservableCollection<DsConstant> sourceCollection)
            {
                _dsConstantsCollectionViewModel = new DsConstantsCollectionViewModel(sourceCollection);
                MainDataGrid.ItemsSource = _dsConstantsCollectionViewModel.EditedCollection;
            }

            // The collection itself cannot be replaced, so only the attribute says whether it may be edited.
            bool canEdit = !propertyItem.PropertyDescriptor.Attributes.OfType<ReadOnlyInEditorAttribute>().Any();
            MainDataGrid.IsReadOnly = !canEdit;
            foreach (int columnIndex in NameTypeDescColumns)
                MainDataGrid.Columns[columnIndex].IsReadOnly = !(WithAddRemove && canEdit);
            AddRemovePanel.IsVisible = WithAddRemove && canEdit;

            return this;
        }

        public bool RefreshForPropertyGridIsDisabled { get; set; }

        /// <summary>
        ///     Writes the table into the object, or, when the object has been changed elsewhere,
        ///     re-reads the table from it.
        /// </summary>
        public void RefreshForPropertyGrid()
        {
            _dsConstantsCollectionViewModel?.Refresh();
        }

        public void EndEditInPropertyGrid()
        {
            MainDataGrid.CommitEdit();

            RefreshForPropertyGrid();
        }

        #endregion

        #region protected functions

        /// <summary>
        ///     Whether the author may add constants of their own, which only the project and the
        ///     drawings allow.
        /// </summary>
        protected virtual bool WithAddRemove => false;

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);

            _refreshTimer.Start();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _refreshTimer.Stop();

            // The window is closing or the grid is showing another object: what is typed is kept.
            EndEditInPropertyGrid();

            base.OnDetachedFromVisualTree(e);
        }

        #endregion

        #region private functions

        private static readonly int[] NameTypeDescColumns = { 0, 2, 3 };

        private const int ValueColumnIndex = 1;

        private void WriteBack()
        {
            RefreshForPropertyGrid();
        }

        /// <summary>
        ///     An empty row. One of the project's own constants never says its value is inherited.
        /// </summary>
        private DsConstantViewModel NewRow()
        {
            bool isDsProjectDsConstant = _dsConstantsCollectionViewModel is not null &&
                                         ReferenceEquals(_dsConstantsCollectionViewModel.SourceCollection,
                                             DsProject.Instance.DsConstantsCollection);
            return new DsConstantViewModel(new DsConstant { IsDsProjectDsConstant = isDsProjectDsConstant });
        }

        private void AddButtonOnClick(object? sender, RoutedEventArgs e)
        {
            if (_dsConstantsCollectionViewModel is null) return;

            MainDataGrid.CommitEdit();

            var vm = NewRow();
            _dsConstantsCollectionViewModel.EditedCollection.Add(vm);

            // The new row starts with its name being typed in. Nothing is written until it has one.
            DataGridColumn nameColumn = MainDataGrid.Columns[0];
            MainDataGrid.SelectedItem = vm;
            MainDataGrid.CurrentColumn = nameColumn;
            MainDataGrid.ScrollIntoView(vm, nameColumn);
            Dispatcher.UIThread.Post(() =>
            {
                MainDataGrid.Focus();
                MainDataGrid.BeginEdit();
            }, DispatcherPriority.Background);
        }

        private void RemoveButtonOnClick(object? sender, RoutedEventArgs e)
        {
            if (_dsConstantsCollectionViewModel is null) return;
            if (MainDataGrid.SelectedItem is not DsConstantViewModel vm) return;

            MainDataGrid.CancelEdit();

            ObservableCollection<DsConstantViewModel> editedCollection =
                _dsConstantsCollectionViewModel.EditedCollection;
            int index = editedCollection.IndexOf(vm);
            editedCollection.Remove(vm);
            if (editedCollection.Count > 0)
                MainDataGrid.SelectedItem = editedCollection[Math.Min(index, editedCollection.Count - 1)];

            WriteBack();
        }

        private int CurrentColumnIndex =>
            MainDataGrid.CurrentColumn is { } column ? MainDataGrid.Columns.IndexOf(column) : ValueColumnIndex;

        private bool IsColumnEditable(int columnIndex)
        {
            return !MainDataGrid.IsReadOnly &&
                   columnIndex >= 0 && columnIndex < MainDataGrid.Columns.Count &&
                   !MainDataGrid.Columns[columnIndex].IsReadOnly;
        }

        private static string GetField(DsConstantViewModel vm, int columnIndex)
        {
            return columnIndex switch
            {
                0 => vm.Name,
                2 => vm.Type,
                3 => vm.Desc,
                _ => vm.Value
            };
        }

        private static void SetField(DsConstantViewModel vm, int columnIndex, string value)
        {
            switch (columnIndex)
            {
                case 0:
                    vm.Name = value;
                    break;
                case 2:
                    vm.Type = value;
                    break;
                case 3:
                    vm.Desc = value;
                    break;
                default:
                    vm.Value = value;
                    break;
            }
        }

        private async void CopyMenuItemOnClick(object? sender, RoutedEventArgs e)
        {
            if (MainDataGrid.SelectedItem is not DsConstantViewModel vm) return;

            await ClipboardHelper.SetTextAsync(GetField(vm, CurrentColumnIndex));
        }

        /// <summary>
        ///     Pastes what was copied from a table, a row per line and a column per tab, into the cells
        ///     from the current one down and to the right. Where rows may be added, lines beyond the
        ///     last row add rows.
        /// </summary>
        private async void PasteMenuItemOnClick(object? sender, RoutedEventArgs e)
        {
            if (_dsConstantsCollectionViewModel is null) return;

            MainDataGrid.CommitEdit();

            var text = await ClipboardHelper.GetTextAsync();
            if (String.IsNullOrEmpty(text)) return;

            ObservableCollection<DsConstantViewModel> editedCollection =
                _dsConstantsCollectionViewModel.EditedCollection;

            var rowIndex = MainDataGrid.SelectedItem is DsConstantViewModel selected
                ? editedCollection.IndexOf(selected)
                : 0;
            if (rowIndex < 0) rowIndex = 0;
            int firstColumnIndex = CurrentColumnIndex;

            List<string> lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).ToList();
            // What is copied from a table ends with a line break.
            if (lines.Count > 1 && lines[^1] == "") lines.RemoveAt(lines.Count - 1);

            foreach (var line in lines)
            {
                if (rowIndex >= editedCollection.Count)
                {
                    if (!WithAddRemove || MainDataGrid.IsReadOnly) break;
                    editedCollection.Add(NewRow());
                }

                // A line of several fields that are not tab-separated is a line of CSV, of which
                // only the first field is taken, as the WPF editor did for one column.
                string[] fields = line.Contains('\t')
                    ? line.Split('\t')
                    : new[] { CsvHelper.ParseCsvLine(@",", line).FirstOrDefault() ?? line };

                for (var i = 0; i < fields.Length; i += 1)
                {
                    int columnIndex = firstColumnIndex + i;
                    if (columnIndex >= MainDataGrid.Columns.Count) break;
                    if (IsColumnEditable(columnIndex))
                        SetField(editedCollection[rowIndex], columnIndex, fields[i]);
                }

                rowIndex += 1;
            }

            WriteBack();
        }

        /// <summary>
        ///     Empties the current cell, or, on the name of a constant the author may remove, removes it.
        /// </summary>
        private void DeleteMenuItemOnClick(object? sender, RoutedEventArgs e)
        {
            if (MainDataGrid.SelectedItem is not DsConstantViewModel vm) return;

            int columnIndex = CurrentColumnIndex;
            if (!IsColumnEditable(columnIndex)) return;

            MainDataGrid.CancelEdit();

            if (columnIndex == 0 && WithAddRemove)
            {
                RemoveButtonOnClick(sender, e);
                return;
            }

            SetField(vm, columnIndex, @"");

            WriteBack();
        }

        #endregion

        #region private fields

        private DsConstantsCollectionViewModel? _dsConstantsCollectionViewModel;

        private readonly DispatcherTimer _refreshTimer;

        private bool _isEditing;

        #endregion
    }

    /// <summary>
    ///     The same table, where the author may also add and remove constants and change their names,
    ///     types and descriptions.
    /// </summary>
    public class CollectionWithAddRemoveTypeEditor : CollectionTypeEditor
    {
        #region protected functions

        protected override bool WithAddRemove => true;

        #endregion
    }
}
