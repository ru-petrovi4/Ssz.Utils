using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Ssz.Operator.Core.Addons;
using Ssz.Operator.Core.VisualEditors.Windows;
using Ssz.Utils.MonitoredUndo;
using Res = Ssz.Operator.Core.Properties.Resources;

namespace Ssz.Operator.Core.VisualEditors.PropertyGridTypeEditors
{
    /// <summary>
    ///     The addons a project asks for, as the WPF editor showed them: one row per addon, which opens
    ///     into the properties of that addon, and the way to change the list.
    /// </summary>
    public class AddonsCollectionTypeEditor : UserControl, ITypeEditor, IPropertyGridItem
    {
        #region construction and destruction

        public AddonsCollectionTypeEditor()
        {
            _addonsItemsControl = new ItemsControl
            {
                ItemTemplate = new FuncDataTemplate<AddonBase>((addon, _) => NewAddonRow(addon))
            };

            var button = new Button
            {
                Width = 160,
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = Res.AddRemoveAddonsButtonText
            };
            button.Click += AddRemoveAddonsButtonOnClick;

            var stackPanel = new StackPanel();
            stackPanel.Children.Add(_addonsItemsControl);
            stackPanel.Children.Add(button);

            Content = stackPanel;
        }

        #endregion

        #region public functions

        public Control ResolveEditor(PropertyItemViewModel propertyItem)
        {
            DataContext = propertyItem;

            _addonCollection = propertyItem.Value as ObservableCollection<AddonBase>;
            RefreshAddons();

            return this;
        }

        public bool RefreshForPropertyGridIsDisabled { get; set; }

        public void RefreshForPropertyGrid()
        {
        }

        public void EndEditInPropertyGrid()
        {
            _addonsItemsControl.ItemsSource = null;
        }

        #endregion

        #region private functions

        /// <summary>
        ///     The row of one addon: its name, opening into its properties. The properties are built
        ///     only once the row is opened.
        /// </summary>
        private static Control NewAddonRow(AddonBase? addon)
        {
            var expander = new Expander
            {
                Header = addon?.Name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 1),
                Padding = new Thickness(0)
            };
            expander.PropertyChanged += (_, e) =>
            {
                if (e.Property == Expander.IsExpandedProperty && expander.IsExpanded && expander.Content is null)
                    expander.Content = new PropertyGrid
                    {
                        ShowTitle = false,
                        Margin = new Thickness(12, 0, 0, 0),
                        SelectedObject = addon
                    };
            };
            return expander;
        }

        private void RefreshAddons()
        {
            _addonsItemsControl.ItemsSource = _addonCollection?.OrderBy(a => a.Name).ToArray();
        }

        private async void AddRemoveAddonsButtonOnClick(object? sender, RoutedEventArgs e)
        {
            if (!DsProject.Instance.IsInitialized) return;
            if (TopLevel.GetTopLevel(this) is not Window ownerWindow) return;

            var dialog = new AddonsCollectionEditorDialog
            {
                Title = Res.AddRemoveAddonsButtonText
            };
            await dialog.ShowDialog(ownerWindow);

            RefreshAddons();
        }

        #endregion

        #region private fields

        private readonly ItemsControl _addonsItemsControl;
        private ObservableCollection<AddonBase>? _addonCollection;

        #endregion
    }

    /// <summary>
    ///     What a shape reads from the data source: one row per item, with its kind, its identifier and
    ///     the value to use until the server answers.
    ///     <para>
    ///         Ported from the WPF editor, including the way it works: the rows are edited on copies
    ///         and written back into the shape only once they differ, so that a shape being typed into
    ///         is not rebuilt on every keystroke.
    ///     </para>
    /// </summary>
    public class DataBindingItemsCollectionTypeEditor : UserControl, ITypeEditor, IPropertyGridItem
    {
        #region construction and destruction

        public DataBindingItemsCollectionTypeEditor()
        {
            _mainDataGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                CanUserResizeColumns = true,
                CanUserSortColumns = false,
                MaxHeight = 200
            };

            _mainDataGrid.Columns.Add(new DataGridTextColumn
            {
                Header = @"N",
                IsReadOnly = true,
                Binding = new Binding(nameof(DataBindingItemViewModel.Index))
            });
            _mainDataGrid.Columns.Add(new DataGridTemplateColumn
            {
                Header = Res.DataItemType,
                CellTemplate = new FuncDataTemplate<DataBindingItemViewModel>((_, _) =>
                {
                    var comboBox = new ComboBox
                    {
                        ItemsSource = Enum.GetValues<DataSourceType>(),
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    comboBox.Bind(SelectingItemsControl.SelectedItemProperty,
                        new Binding(nameof(DataBindingItemViewModel.Type)) { Mode = BindingMode.TwoWay });
                    return comboBox;
                })
            });
            _mainDataGrid.Columns.Add(new DataGridTextColumn
            {
                Header = Res.DataItemId,
                Binding = new Binding(nameof(DataBindingItemViewModel.IdString)) { Mode = BindingMode.TwoWay },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star)
            });
            _mainDataGrid.Columns.Add(new DataGridTextColumn
            {
                Header = Res.DataItemDefaultValue,
                Binding = new Binding(nameof(DataBindingItemViewModel.DefaultValue)) { Mode = BindingMode.TwoWay }
            });

            var addButton = new Button
            {
                Width = 30,
                Content = @"+",
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            addButton.Click += (sender, e) => _editedCollection.Add(new DataBindingItemViewModel());

            var removeButton = new Button
            {
                Width = 30,
                Margin = new Thickness(5, 0, 0, 0),
                Content = @"X",
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            removeButton.Click += (sender, e) =>
            {
                if (_mainDataGrid.SelectedItem is DataBindingItemViewModel vm) _editedCollection.Remove(vm);
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 5, 0, 0)
            };
            buttons.Children.Add(addButton);
            buttons.Children.Add(removeButton);

            var grid = new Grid { RowDefinitions = new RowDefinitions(@"*,Auto") };
            grid.Children.Add(_mainDataGrid);
            Grid.SetRow(buttons, 1);
            grid.Children.Add(buttons);

            Content = grid;

            _editedCollection.CollectionChanged += EditedCollectionChanged;
        }

        #endregion

        #region public functions

        public Control ResolveEditor(PropertyItemViewModel propertyItem)
        {
            DataContext = propertyItem;

            _sourceCollection = propertyItem.Value as ObservableCollection<DataBindingItem>;
            InitializeCollections();
            _mainDataGrid.ItemsSource = _editedCollection;

            return this;
        }

        public bool RefreshForPropertyGridIsDisabled { get; set; }

        /// <summary>
        ///     Writes the rows back into the shape, but only when they say something different from
        ///     what it already holds.
        /// </summary>
        public void RefreshForPropertyGrid()
        {
            if (_sourceCollection is null) return;

            if (!SameAs(_sourceCollectionCopy, _sourceCollection))
            {
                // Something other than this editor changed the shape; the rows follow it.
                InitializeCollections();
                return;
            }

            var equals = _editedCollection.Count == _sourceCollection.Count;
            if (equals)
                for (var i = 0; i < _editedCollection.Count; i += 1)
                {
                    DataBindingItemViewModel edited = _editedCollection[i];
                    if (edited.IsEmpty()) continue;
                    if (!edited.DataBindingItem.Equals(_sourceCollection[i]))
                    {
                        equals = false;
                        break;
                    }
                }

            if (equals) return;

            for (var i = _sourceCollection.Count - 1; i >= 0; i--) _sourceCollection.RemoveAt(i);
            _sourceCollectionCopy.Clear();

            foreach (DataBindingItemViewModel dataBindingItemViewModel in _editedCollection)
            {
                if (dataBindingItemViewModel.IsEmpty()) continue;

                _sourceCollection.Add(new DataBindingItem(dataBindingItemViewModel.DataBindingItem));
                _sourceCollectionCopy.Add(new DataBindingItem(dataBindingItemViewModel.DataBindingItem));
            }
        }

        public void EndEditInPropertyGrid()
        {
            RefreshForPropertyGrid();
        }

        #endregion

        #region private functions

        private static bool SameAs(List<DataBindingItem> copy, ObservableCollection<DataBindingItem> source)
        {
            if (copy.Count != source.Count) return false;

            for (var i = 0; i < copy.Count; i += 1)
                if (!copy[i].Equals(source[i]))
                    return false;

            return true;
        }

        private void InitializeCollections()
        {
            if (_sourceCollection is null) return;

            _sourceCollectionCopy.Clear();
            _editedCollection.Clear();

            foreach (DataBindingItem dataBindingItem in _sourceCollection)
            {
                _sourceCollectionCopy.Add(new DataBindingItem(dataBindingItem));
                _editedCollection.Add(new DataBindingItemViewModel(new DataBindingItem(dataBindingItem)));
            }
        }

        private void EditedCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            var index = 0;
            foreach (DataBindingItemViewModel dataBindingItemViewModel in _editedCollection)
            {
                dataBindingItemViewModel.Index = index;
                index += 1;
            }
        }

        #endregion

        #region private fields

        private readonly DataGrid _mainDataGrid;
        private ObservableCollection<DataBindingItem>? _sourceCollection;
        private readonly List<DataBindingItem> _sourceCollectionCopy = new();
        private readonly ObservableCollection<DataBindingItemViewModel> _editedCollection = new();

        #endregion
    }

    /// <summary>
    ///     A list of objects of one kind, edited as a table in a dialog.
    /// </summary>
    public class SameTypeCloneableObjectsListTypeEditor : DialogTypeEditorBase
    {
        #region protected functions

        protected override async Task OnButtonClickAsync()
        {
            if (PropertyItem.Value is null) return;

            var dialog = new SameTypeCloneableObjectsListEditorDialog
            {
                Collection = PropertyItem.Value
            };

            if (await ShowDialogAsync(dialog)) PropertyItem.Value = dialog.Collection;
        }

        #endregion
    }

    /// <summary>
    ///     A collection of objects that need not all be of one kind, edited in the collection dialog:
    ///     items are added, removed, put in order and edited there, and the collection takes them on OK.
    ///     <para>
    ///         Ported from the WPF editor, which opened the collection dialog of the Xceed toolkit. The
    ///         collection is changed in place, as there, so a property that only has a getter - which
    ///         is how the collections are declared - can still be edited.
    ///     </para>
    /// </summary>
    public class MiscTypeCloneableObjectsCollectionTypeEditor : DialogTypeEditorBase
    {
        #region public functions

        public override Control ResolveEditor(PropertyItemViewModel propertyItem)
        {
            base.ResolveEditor(propertyItem);

            // The collection itself is changed, not the property, so the property having no setter
            // does not make it read-only; only an explicit ReadOnlyInEditor does.
            ClearValue(IsEnabledProperty);
            IsEnabled = !propertyItem.PropertyDescriptor.Attributes.OfType<ReadOnlyInEditorAttribute>().Any();

            return this;
        }

        #endregion

        #region protected functions

        protected override async Task OnButtonClickAsync()
        {
            if (PropertyItem.Value is not IList originalCollection) return;

            var dialog = new MiscTypeCloneableObjectsCollectionEditorDialog(
                originalCollection.OfType<ICloneable>(), GetNewItemTypes(PropertyItem));

            if (!await ShowDialogAsync(dialog)) return;

            IReadOnlyList<ICloneable> items = dialog.Items;
            if (items.Count == originalCollection.Count &&
                items.Select((item, i) => item.Equals(originalCollection[i])).All(equal => equal))
                return;

            UndoService.Current.BeginChangeSetBatch(@"Cloneable Objects", true);

            for (var i = originalCollection.Count - 1; i >= 0; i--) originalCollection.RemoveAt(i);
            foreach (ICloneable item in items) originalCollection.Add(item);

            UndoService.Current.EndChangeSetBatch();

            PropertyItem.NotifyValueChanged();
        }

        #endregion

        #region private functions

        /// <summary>
        ///     The kinds of item that can be added: those the property names, or else the element type
        ///     of the collection when items of it can be made.
        /// </summary>
        private static IReadOnlyList<Type> GetNewItemTypes(PropertyItemViewModel propertyItem)
        {
            NewItemTypesAttribute? attribute =
                propertyItem.PropertyDescriptor.Attributes.OfType<NewItemTypesAttribute>().FirstOrDefault();
            if (attribute is not null) return attribute.Types;

            Type? elementType = propertyItem.PropertyType.GetInterfaces()
                .Append(propertyItem.PropertyType)
                .Where(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IList<>))
                .Select(t => t.GetGenericArguments()[0])
                .FirstOrDefault();
            if (elementType is null || elementType.IsAbstract || elementType.IsInterface ||
                elementType.GetConstructor(Type.EmptyTypes) is null)
                return Array.Empty<Type>();

            return new[] { elementType };
        }

        #endregion
    }

    /// <summary>
    ///     The look of a control of a shape, chosen from the styles that shape offers.
    /// </summary>
    public class DsUIElementPropertyTypeEditor<T> : DialogTypeEditorBase
        where T : DsUIElementPropertySupplier
    {
        #region protected functions

        protected override async Task OnButtonClickAsync()
        {
            if (PropertyItem.Value is not DsUIElementProperty original) return;

            var dialog = new DsUIElementPropertyEditorDialog(typeof(T))
            {
                StyleInfo = (DsUIElementProperty) original.Clone()
            };

            if (await ShowDialogAsync(dialog)) PropertyItem.Value = dialog.StyleInfo;
        }

        #endregion
    }
}
