using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ssz.Operator.Core.VisualEditors.Windows;
using Ssz.Operator.Core.Constants;

namespace Ssz.Operator.Core.VisualEditors.PropertyGridTypeEditors.DsConstantsCollection
{
    /// <summary>
    ///     The editor of the value of a constant: a box to type it into, and, when the type of the
    ///     constant has a list of known values, a drop-down to pick one of them. The value picked is put
    ///     into the box, where it can be kept as it is or changed.
    ///     <para>
    ///         Ported from the WPF editable combo box. As there, typing three letters or more narrows
    ///         the list to the values that contain what is typed before the caret, and the down arrow
    ///         opens it.
    ///     </para>
    /// </summary>
    public partial class ValueCellEditingControl : UserControl
    {
        #region construction and destruction

        public ValueCellEditingControl()
        {
            InitializeComponent();

            ValueTextBox.KeyDown += ValueTextBoxOnKeyDown;
            ValueTextBox.KeyUp += ValueTextBoxOnKeyUp;
            // The list never takes the focus, as that of a combo box does not: the cell stays in
            // editing, and a value clicked in the list is taken at once.
            ValuesListBox.SelectionChanged += (_, _) =>
            {
                if (!_isNavigating && ValuesPopup.IsOpen) AcceptSelectedValue();
            };
            ValuesPopup.Opened += (_, _) => RefreshFilter(force: true);
        }

        #endregion

        #region protected functions

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);

            _filter = null;
            ValuesPopup.IsOpen = false;
        }

        protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);

            // The cell has just gone into editing: the whole value is selected, ready to be typed
            // over, as it was in WPF.
            Dispatcher.UIThread.Post(() =>
            {
                if (ViewModel is { IsColor: true })
                {
                    ColorButton.Focus();
                    return;
                }

                ValueTextBox.Focus();
                ValueTextBox.SelectAll();
            });
        }

        #endregion

        #region private functions

        private DsConstantViewModel? ViewModel => DataContext as DsConstantViewModel;

        /// <summary>
        ///     While the list is open the arrows move through it, Enter takes the value and Escape
        ///     closes it; the down arrow opens it. None of them reaches the table, which would move to
        ///     another row or end the editing.
        /// </summary>
        private void ValueTextBoxOnKeyDown(object? sender, KeyEventArgs e)
        {
            if (ViewModel is not { HasValues: true }) return;

            if (!ValuesPopup.IsOpen)
            {
                if (e.Key != Key.Down) return;
                ValuesPopup.IsOpen = true;
                MoveSelection(0);
                e.Handled = true;
                return;
            }

            switch (e.Key)
            {
                case Key.Down:
                    MoveSelection(+1);
                    e.Handled = true;
                    break;
                case Key.Up:
                    MoveSelection(-1);
                    e.Handled = true;
                    break;
                case Key.PageDown:
                    MoveSelection(+10);
                    e.Handled = true;
                    break;
                case Key.PageUp:
                    MoveSelection(-10);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    if (ValuesListBox.SelectedItem is not null) AcceptSelectedValue();
                    else ValuesPopup.IsOpen = false;
                    e.Handled = true;
                    break;
                case Key.Escape:
                    ValuesPopup.IsOpen = false;
                    e.Handled = true;
                    break;
            }
        }

        private void ValueTextBoxOnKeyUp(object? sender, KeyEventArgs e)
        {
            if (ViewModel is not { HasValues: true }) return;

            if (e.Key is Key.Down or Key.Up or Key.PageDown or Key.PageUp or Key.Enter or Key.Escape or Key.Tab)
                return;

            RefreshFilter(force: false);
        }

        /// <summary>
        ///     Moves the highlighted value of the list by so many places; 0 highlights the first one
        ///     when none is.
        /// </summary>
        private void MoveSelection(int delta)
        {
            int count = ValuesListBox.ItemCount;
            if (count == 0) return;

            int index = ValuesListBox.SelectedIndex;
            index = index < 0 ? 0 : Math.Clamp(index + delta, 0, count - 1);

            _isNavigating = true;
            try
            {
                ValuesListBox.SelectedIndex = index;
            }
            finally
            {
                _isNavigating = false;
            }

            ValuesListBox.ScrollIntoView(index);
        }

        /// <summary>
        ///     Chooses a colour in the brush dialog, which offers one colour or none, as the WPF
        ///     editor did. None empties the value.
        /// </summary>
        private async void ColorButtonOnClick(object? sender, RoutedEventArgs e)
        {
            DsConstantViewModel? viewModel = ViewModel;
            if (viewModel is null) return;
            if (TopLevel.GetTopLevel(this) is not Window ownerWindow) return;

            // The table may end the editing of the cell while the dialog is open, which takes this
            // control out of it; the table itself is still there to write the colour chosen.
            CollectionTypeEditor? collectionEditor = this.FindAncestorOfType<CollectionTypeEditor>();

            var dialog = new BrushEditorDialog
            {
                DsBrush = ColorCellControl.GetSolidDsBrush(viewModel.Value)
            };
            dialog.MainControl.GradientBrushTabItem.IsVisible = false;
            dialog.MainControl.BlinkingBrushTabItem.IsVisible = false;
            dialog.MainControl.ParamNumBrushTabItem.IsVisible = false;

            await dialog.ShowDialog(ownerWindow);
            if (!dialog.DialogResult) return;

            viewModel.Value = (dialog.DsBrush as SolidDsBrush)?.ColorString ?? @"";

            collectionEditor?.RefreshForPropertyGrid();
        }

        /// <summary>
        ///     Puts the value picked in the list into the box and closes the list.
        /// </summary>
        private void AcceptSelectedValue()
        {
            if (ValuesListBox.SelectedItem is not ConstantValueViewModel selected) return;
            DsConstantViewModel? viewModel = ViewModel;
            if (viewModel is null) return;

            viewModel.Value = selected.Value;

            ValuesPopup.IsOpen = false;
            _isNavigating = true;
            try
            {
                ValuesListBox.SelectedItem = null;
            }
            finally
            {
                _isNavigating = false;
            }

            ValueTextBox.Focus();
            ValueTextBox.SelectAll();
        }

        /// <summary>
        ///     Shows the values that contain what is typed before the caret, once it is three letters
        ///     long; less than that shows them all.
        /// </summary>
        private void RefreshFilter(bool force)
        {
            ConstantValueViewModel[]? values = ViewModel?.ValuesItemsSource;
            if (values is null)
            {
                ValuesListBox.ItemsSource = null;
                return;
            }

            string text = ValueTextBox.Text ?? "";
            int caret = ValueTextBox.CaretIndex;
            string newFilter;
            if (caret <= 0 || text.Length == 0)
                newFilter = "";
            else if (caret >= text.Length)
                newFilter = text;
            else
                newFilter = text.Substring(0, caret);
            if (newFilter.Length < 3) newFilter = "";

            if (!force && newFilter == _filter) return;
            _filter = newFilter;

            _isNavigating = true;
            try
            {
                ValuesListBox.ItemsSource = newFilter.Length == 0
                    ? values
                    : values.Where(v => v.Value.IndexOf(newFilter, StringComparison.Ordinal) >= 0).ToArray();
            }
            finally
            {
                _isNavigating = false;
            }
        }

        #endregion

        #region private fields

        private string? _filter;

        private bool _isNavigating;

        #endregion
    }
}
