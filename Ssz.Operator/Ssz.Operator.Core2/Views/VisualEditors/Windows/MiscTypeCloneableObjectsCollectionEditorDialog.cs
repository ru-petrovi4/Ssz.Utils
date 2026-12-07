using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Ssz.Operator.Core.ViewModels;
using Res = Ssz.Operator.Core.Properties.Resources;

namespace Ssz.Operator.Core.VisualEditors.Windows
{
    /// <summary>
    ///     The dialog a collection of objects is edited in: the items on the left, which can be added,
    ///     removed and put in order, and the properties of the chosen one on the right.
    ///     <para>
    ///         Ported from the collection dialog of the Xceed toolkit the WPF editor used. The items are
    ///         edited as copies; the collection is only changed when the author presses OK, and is left
    ///         as it was on Cancel, Escape or closing the window - as in the Xceed dialog, which had OK
    ///         and Cancel too, unlike the other editor dialogs that accept on close.
    ///     </para>
    /// </summary>
    public class MiscTypeCloneableObjectsCollectionEditorDialog : EditorDialogWindow
    {
        #region construction and destruction

        /// <param name="items">The items of the collection; copies of them are edited.</param>
        /// <param name="newItemTypes">The kinds of item that can be added.</param>
        public MiscTypeCloneableObjectsCollectionEditorDialog(IEnumerable<ICloneable> items,
            IReadOnlyList<Type> newItemTypes)
            : base(@"MiscTypeCloneableObjectsCollectionEditorDialog", 900, 650)
        {
            foreach (ICloneable item in items)
                _items.Add(new CollectionItemViewModel((ICloneable) item.Clone()));

            Frame.MainContent = BuildContent(newItemTypes);

            if (_items.Count > 0) _listBox.SelectedIndex = 0;
            UpdateButtons();
        }

        #endregion

        #region public functions

        /// <summary>
        ///     The items as the author left them, in their order.
        /// </summary>
        public IReadOnlyList<ICloneable> Items => _items.Select(i => i.Item).ToArray();

        #endregion

        #region protected functions

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            base.OnClosing(e);

            DialogResult = _accepted;
        }

        #endregion

        #region private functions

        private Control BuildContent(IReadOnlyList<Type> newItemTypes)
        {
            // What can be added: the kind to add, when there is more than one, and the buttons.
            _typeComboBox = new ComboBox
            {
                ItemsSource = newItemTypes,
                SelectedIndex = newItemTypes.Count > 0 ? 0 : -1,
                IsVisible = newItemTypes.Count > 1,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 5, 0),
                ItemTemplate = new FuncDataTemplate<Type>((type, _) => new TextBlock { Text = type?.Name })
            };

            _addButton = new Button
            {
                Content = Res.CollectionEditorAddButtonText,
                MinWidth = 80,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsEnabled = newItemTypes.Count > 0
            };
            _addButton.Click += (_, _) => AddItem();

            _removeButton = new Button
            {
                Content = Res.CollectionEditorRemoveButtonText,
                MinWidth = 80,
                Margin = new Thickness(5, 0, 0, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            _removeButton.Click += (_, _) => RemoveItem();

            var addRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(@"*,Auto,Auto"),
                Margin = new Thickness(0, 0, 0, 5)
            };
            addRow.Children.Add(_typeComboBox);
            Grid.SetColumn(_addButton, 1);
            addRow.Children.Add(_addButton);
            Grid.SetColumn(_removeButton, 2);
            addRow.Children.Add(_removeButton);

            // The items, and the buttons that put them in order - as in the converter editors.
            _listBox = new ListBox
            {
                ItemsSource = _items,
                ItemTemplate = new FuncDataTemplate<CollectionItemViewModel>((_, _) =>
                    new TextBlock
                    {
                        [!TextBlock.TextProperty] = new Binding(nameof(CollectionItemViewModel.Text)),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    })
            };
            _listBox.SelectionChanged += (_, _) => OnSelectionChanged();

            _upButton = NewMoveButton(@"20,0 40,40 0,40", Res.ConverterMoveUp);
            _upButton.Click += (_, _) => MoveItem(-1);
            _downButton = NewMoveButton(@"20,40 0,0 40,0", Res.ConverterMoveDown);
            _downButton.Margin = new Thickness(0, 5, 0, 0);
            _downButton.Click += (_, _) => MoveItem(+1);

            var moveButtons = new StackPanel { Margin = new Thickness(5, 0, 0, 0) };
            moveButtons.Children.Add(_upButton);
            moveButtons.Children.Add(_downButton);

            var listRow = new Grid { ColumnDefinitions = new ColumnDefinitions(@"*,Auto") };
            listRow.Children.Add(_listBox);
            Grid.SetColumn(moveButtons, 1);
            listRow.Children.Add(moveButtons);

            var left = new Grid { RowDefinitions = new RowDefinitions(@"Auto,*") };
            left.Children.Add(addRow);
            Grid.SetRow(listRow, 1);
            left.Children.Add(listRow);

            // The properties of the chosen item.
            _propertyGrid = new PropertyGrid();
            var right = new Border
            {
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.LightGray,
                Child = _propertyGrid
            };

            // OK and Cancel.
            var okButton = new Button
            {
                Content = Res.OkButtonText,
                MinWidth = 90,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsDefault = true
            };
            okButton.Click += (_, _) =>
            {
                _accepted = true;
                Close();
            };
            var cancelButton = new Button
            {
                Content = Res.CancelButtonText,
                MinWidth = 90,
                Margin = new Thickness(5, 0, 0, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsCancel = true
            };
            cancelButton.Click += (_, _) => Close();
            var bottom = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 5, 0, 0)
            };
            bottom.Children.Add(okButton);
            bottom.Children.Add(cancelButton);

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(@"2*,8,3*"),
                RowDefinitions = new RowDefinitions(@"*,Auto")
            };
            grid.Children.Add(left);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);
            Grid.SetRow(bottom, 1);
            Grid.SetColumnSpan(bottom, 3);
            grid.Children.Add(bottom);

            return grid;
        }

        private static Button NewMoveButton(string points, string toolTip)
        {
            var button = new Button
            {
                Width = 30,
                Height = 30,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = new Polygon
                {
                    Points = points.Split(' ').Select(Point.Parse).ToList(),
                    Stretch = Stretch.Fill,
                    Width = 14,
                    Height = 14,
                    Fill = Brushes.Black
                }
            };
            ToolTip.SetTip(button, toolTip);
            return button;
        }

        private void AddItem()
        {
            if (_typeComboBox.SelectedItem is not Type type) return;

            ICloneable? item;
            try
            {
                item = Activator.CreateInstance(type) as ICloneable;
            }
            catch (Exception)
            {
                item = null;
            }

            if (item is null) return;

            var viewModel = new CollectionItemViewModel(item);
            _items.Add(viewModel);
            _listBox.SelectedItem = viewModel;
        }

        private void RemoveItem()
        {
            int index = _listBox.SelectedIndex;
            if (index < 0) return;

            _items.RemoveAt(index);
            if (_items.Count > 0) _listBox.SelectedIndex = Math.Min(index, _items.Count - 1);
            else OnSelectionChanged();
        }

        private void MoveItem(int delta)
        {
            int index = _listBox.SelectedIndex;
            int newIndex = index + delta;
            if (index < 0 || newIndex < 0 || newIndex >= _items.Count) return;

            _items.Move(index, newIndex);
            _listBox.SelectedIndex = newIndex;
        }

        private void OnSelectionChanged()
        {
            // What the item was changed into shows in the list once another one is chosen.
            foreach (CollectionItemViewModel viewModel in _items) viewModel.RefreshText();

            ICloneable? selectedItem = (_listBox.SelectedItem as CollectionItemViewModel)?.Item;
            _propertyGrid.SelectedObjectTypeName = selectedItem?.GetType().Name;
            _propertyGrid.SelectedObject = selectedItem;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            int index = _listBox.SelectedIndex;
            _removeButton.IsEnabled = index >= 0;
            _upButton.IsEnabled = index > 0;
            _downButton.IsEnabled = index >= 0 && index < _items.Count - 1;
        }

        #endregion

        #region private fields

        private readonly ObservableCollection<CollectionItemViewModel> _items = new();
        private ComboBox _typeComboBox = null!;
        private Button _addButton = null!;
        private Button _removeButton = null!;
        private Button _upButton = null!;
        private Button _downButton = null!;
        private ListBox _listBox = null!;
        private PropertyGrid _propertyGrid = null!;
        private bool _accepted;

        #endregion

        /// <summary>
        ///     One item in the list: the item, and what it says of itself - or the name of its kind,
        ///     when it says nothing.
        /// </summary>
        private class CollectionItemViewModel : ViewModelBase
        {
            public CollectionItemViewModel(ICloneable item)
            {
                Item = item;
                _text = GetText();
                if (item is INotifyPropertyChanged notifyPropertyChanged)
                    notifyPropertyChanged.PropertyChanged += (_, _) => RefreshText();
            }

            public ICloneable Item { get; }

            public string Text
            {
                get => _text;
                private set => SetProperty(ref _text, value);
            }

            public void RefreshText()
            {
                Text = GetText();
            }

            private string GetText()
            {
                string? text;
                try
                {
                    text = Item.ToString();
                }
                catch (Exception)
                {
                    text = null;
                }

                return String.IsNullOrWhiteSpace(text) ? @"(" + Item.GetType().Name + @")" : text;
            }

            private string _text;
        }
    }
}
