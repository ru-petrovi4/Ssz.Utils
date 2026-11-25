using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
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

            // Once the table first has a width, its columns are fitted to what they hold.
            MainDataGrid.SizeChanged += (_, e) =>
            {
                if (_areColumnsFitted || e.NewSize.Width <= 0) return;
                _areColumnsFitted = true;
                Dispatcher.UIThread.Post(FitColumns, DispatcherPriority.Background);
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
        ///     Makes each column as wide as the longest text in it, its header included, so that the
        ///     values filled in are seen whole as far as the table is wide enough. The description
        ///     takes what is left. The author may resize the columns afterwards.
        /// </summary>
        private void FitColumns()
        {
            if (_dsConstantsCollectionViewModel is null) return;
            ObservableCollection<DsConstantViewModel> rows = _dsConstantsCollectionViewModel.EditedCollection;
            int columnsCount = MainDataGrid.Columns.Count;

            // The text is measured in the font the cells are drawn in, which the theme may set apart
            // from that of the table.
            TextBlock? cellTextBlock = MainDataGrid.GetVisualDescendants().OfType<DataGridCell>()
                .SelectMany(c => c.GetVisualDescendants().OfType<TextBlock>()).FirstOrDefault();
            Control fontSource = cellTextBlock ?? (Control)MainDataGrid;
            var typeface = new Typeface(TextElement.GetFontFamily(fontSource), TextElement.GetFontStyle(fontSource),
                TextElement.GetFontWeight(fontSource));
            double fontSize = TextElement.GetFontSize(fontSource);
            double MeasureText(string? text)
            {
                if (String.IsNullOrEmpty(text)) return 0;
                return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
                    fontSize, null).WidthIncludingTrailingWhitespace;
            }

            // A header takes more than its text: its padding, the line between the columns and the
            // room the theme keeps for the sort arrow even where nothing is sorted. How much is
            // seen on a header that is shown; its text has a font of its own.
            DataGridColumnHeader? shownHeader = MainDataGrid.GetVisualDescendants().OfType<DataGridColumnHeader>()
                .FirstOrDefault(h => h.Content is string && h.Bounds.Width > 0);
            ContentPresenter? shownHeaderPresenter = shownHeader?.GetVisualDescendants().OfType<ContentPresenter>()
                .FirstOrDefault(c => c.Name == @"PART_ContentPresenter");
            double headerExtra = shownHeader is not null && shownHeaderPresenter is not null
                ? shownHeader.Bounds.Width - shownHeaderPresenter.Bounds.Width + HeaderSlack
                : DefaultHeaderExtra;
            Control headerFontSource = (Control?)shownHeaderPresenter?.GetVisualDescendants().OfType<TextBlock>()
                .FirstOrDefault() ?? fontSource;
            var headerTypeface = new Typeface(TextElement.GetFontFamily(headerFontSource),
                TextElement.GetFontStyle(headerFontSource), TextElement.GetFontWeight(headerFontSource));
            double headerFontSize = TextElement.GetFontSize(headerFontSource);
            double MeasureHeader(string? text)
            {
                if (String.IsNullOrEmpty(text)) return 0;
                return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    headerTypeface, headerFontSize, null).WidthIncludingTrailingWhitespace;
            }

            var desired = new double[columnsCount];
            for (var columnIndex = 0; columnIndex < columnsCount; columnIndex += 1)
            {
                double width = MeasureHeader(MainDataGrid.Columns[columnIndex].Header as string) + headerExtra;
                foreach (DsConstantViewModel row in rows)
                {
                    double cellWidth = MeasureText(GetField(row, columnIndex));
                    if (columnIndex == ValueColumnIndex)
                        cellWidth += row.IsColor ? ValueCellPadding + ColorSwatchWidth : ValueCellPadding;
                    else
                        cellWidth += TextCellPadding;
                    width = Math.Max(width, cellWidth);
                }

                desired[columnIndex] = Math.Max(MinColumnWidth, Math.Ceiling(width));
            }

            // What the columns can have: the table less its border and, when the rows do not all fit
            // in its height, its vertical scroll bar.
            double available = MainDataGrid.Bounds.Width - 2;
            if (rows.Count * RowHeightEstimate + RowHeightEstimate > MainDataGrid.MaxHeight)
                available -= ScrollBarWidth;
            if (available <= 0) return;

            // The description is what matters least: the name, the value and the type are given what
            // they need first, the description what is left. Only when even those three do not fit
            // do they share the width, the narrowest first, each taking what it needs up to an equal
            // share of what is left.
            int descColumnIndex = columnsCount - 1;
            var widths = new double[columnsCount];
            double forOthers = available - Math.Min(desired[descColumnIndex], MinDescColumnWidth);
            double othersDesired = desired.Take(descColumnIndex).Sum();
            if (othersDesired <= forOthers)
            {
                Array.Copy(desired, widths, descColumnIndex);
            }
            else
            {
                double remaining = forOthers;
                int left = descColumnIndex;
                foreach (int columnIndex in Enumerable.Range(0, descColumnIndex).OrderBy(i => desired[i]))
                {
                    double width = Math.Max(MinColumnWidth, Math.Min(desired[columnIndex], remaining / left));
                    widths[columnIndex] = Math.Floor(width);
                    remaining -= widths[columnIndex];
                    left -= 1;
                }
            }

            for (var columnIndex = 0; columnIndex < descColumnIndex; columnIndex += 1)
                MainDataGrid.Columns[columnIndex].Width = new DataGridLength(widths[columnIndex]);
            // The description takes the rest of the width, whatever it is.
            DataGridColumn descColumn = MainDataGrid.Columns[descColumnIndex];
            descColumn.MinWidth = MinColumnWidth;
            descColumn.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
        }

        // What a cell or a header adds to its text: the margins of the text and the line between
        // the columns.
        private const double TextCellPadding = 26;
        private const double ValueCellPadding = 12;
        private const double ColorSwatchWidth = 28;
        private const double DefaultHeaderExtra = 45;
        private const double HeaderSlack = 2;
        private const double MinColumnWidth = 40;
        private const double MinDescColumnWidth = 60;
        private const double RowHeightEstimate = 24;
        private const double ScrollBarWidth = 14;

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

        private bool _areColumnsFitted;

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
