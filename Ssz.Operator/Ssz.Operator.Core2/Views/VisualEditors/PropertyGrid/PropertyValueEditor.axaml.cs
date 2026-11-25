using Avalonia.Controls;

namespace Ssz.Operator.Core.VisualEditors
{
    /// <summary>
    ///     The right-hand half of one row of the property grid: whatever the property is edited with.
    ///     <para>
    ///         It is a control of its own because a row shows it in two places - on its own, and in the
    ///         header of the expander when the property opens into properties of its own.
    ///     </para>
    /// </summary>
    public partial class PropertyValueEditor : UserControl
    {
        #region construction and destruction

        public PropertyValueEditor()
        {
            InitializeComponent();

            // The list of an editable row never takes the focus, so a value clicked in it is
            // taken at once and the text box keeps the focus to be typed on.
            SourceItemsListBox.SelectionChanged += (_, _) =>
            {
                if (SourceItemsListBox.SelectedItem is not Item item) return;
                if (DataContext is PropertyItemViewModel propertyItem) propertyItem.PickSourceItem(item);

                SourceItemsPopup.IsOpen = false;
                SourceItemsListBox.SelectedItem = null;

                ValueTextBox.Focus();
                ValueTextBox.SelectAll();
            };
        }

        #endregion
    }
}
