using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Ssz.Operator.Core.ControlsCommon;
using Ssz.Operator.Core.Drawings;
using Ssz.Utils;

namespace Ssz.Operator.Core.VisualEditors.Windows
{
    /// <summary>
    ///     Lets the author tick, among all the pages of the project, those an operation is to work on.
    ///     <para>
    ///         Each page is shown with its type and group, and the list can be narrowed by a filter
    ///         over these and by type, so that, say, all the pages of one type are picked in two clicks.
    ///         Select all and Select none work on the pages the list shows.
    ///     </para>
    /// </summary>
    public class DsPagesSelectionDialog : LocationMindfulWindow
    {
        #region construction and destruction

        /// <summary>
        ///     For using in the previewer.
        /// </summary>
        public DsPagesSelectionDialog()
        {
            _items = new List<Item>();
            BuildContent(null);
        }

        private DsPagesSelectionDialog(IEnumerable<DsPageDrawingInfo> dsPageDrawingInfos, string? description)
            : base(@"DsPagesSelectionDialog", 900, 700)
        {
            Title = Properties.Resources.GetDsPageDrawingsListDialogTitle;
            _items = dsPageDrawingInfos
                .OrderBy(i => i.Name, StringComparer.InvariantCultureIgnoreCase)
                .Select(i => new Item(i))
                .ToList();
            foreach (Item item in _items)
                item.PropertyChanged += (s, e) => UpdateCountText();
            BuildContent(description);
            ApplyFilter();
        }

        #endregion

        #region public functions

        /// <summary>
        ///     Asks the author which of the pages of the project to work on.
        /// </summary>
        /// <param name="description">What the pages are chosen for, shown above the list.</param>
        /// <param name="excludedFileFullNames">Pages not to offer, for example the template of the operation.</param>
        /// <returns>The pages ticked, or null when the author cancelled.</returns>
        public static async Task<List<DrawingInfo>?> ShowDialogAsync(string? description,
            IEnumerable<string>? excludedFileFullNames = null)
        {
            var errorMessages = new List<string>();
            CaseInsensitiveOrderedDictionary<DsPageDrawingInfo> all =
                await DsProject.Instance.GetAllDsPageDrawingInfosAsync(errorMessages);
            var excluded = new HashSet<string>(
                (excludedFileFullNames ?? Enumerable.Empty<string>()).Select(NormalizedPath),
                StringComparer.InvariantCultureIgnoreCase);

            return await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var dialog = new DsPagesSelectionDialog(
                    all.Values.Where(i => !excluded.Contains(NormalizedPath(i.FileFullName))), description);

                Window? ownerWindow = MessageBoxHelper.GetRootWindow();
                if (ownerWindow is not null)
                    await dialog.ShowDialog(ownerWindow);
                else
                    dialog.Show();

                if (!dialog._accepted) return null;

                return dialog._items.Where(i => i.IsChecked).Select(i => (DrawingInfo) i.DrawingInfo).ToList();
            });
        }

        #endregion

        #region private functions

        private void BuildContent(string? description)
        {
            var root = new Grid
            {
                Margin = new Thickness(8),
                RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto")
            };

            if (!String.IsNullOrWhiteSpace(description))
            {
                var descriptionTextBlock = new TextBlock
                {
                    Text = description,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                Grid.SetRow(descriptionTextBlock, 0);
                root.Children.Add(descriptionTextBlock);
            }

            // The filters.
            var filterGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,8,Auto"),
                Margin = new Thickness(0, 0, 0, 6)
            };
            _filterTextBox = new TextBox { Watermark = @"Filter by name, type, group or description" };
            _filterTextBox.TextChanged += (s, e) => ApplyFilter();
            filterGrid.Children.Add(_filterTextBox);

            var typeNames = new List<string> { AllTypesText };
            typeNames.AddRange(_items.Select(i => i.TypeName).Distinct(StringComparer.InvariantCultureIgnoreCase)
                .OrderBy(n => n, StringComparer.InvariantCultureIgnoreCase));
            _typeComboBox = new ComboBox { ItemsSource = typeNames, SelectedIndex = 0, MinWidth = 200 };
            _typeComboBox.SelectionChanged += (s, e) => ApplyFilter();
            Grid.SetColumn(_typeComboBox, 2);
            filterGrid.Children.Add(_typeComboBox);
            Grid.SetRow(filterGrid, 1);
            root.Children.Add(filterGrid);

            // The pages.
            var listGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
            // The header is laid out as the rows are, an unseen check box standing for theirs, so that
            // its columns stand over theirs.
            var headerCheckBox = new CheckBox { Classes = { @"page" }, Opacity = 0, IsHitTestVisible = false, Focusable = false };
            var headerRowGrid = NewRowGrid(
                new TextBlock { Text = @"Page", FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = @"Type", FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = @"Group", FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = @"Description", FontWeight = FontWeight.SemiBold },
                new Thickness(0));
            Grid.SetColumn(headerRowGrid, 1);
            listGrid.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(@"Auto,*"),
                Margin = new Thickness(ItemPadding.Left + 1, 0, ItemPadding.Right + 1, 2),
                Children = { headerCheckBox, headerRowGrid }
            });

            _listBox = new ListBox
            {
                ItemsSource = _visibleItems,
                ItemTemplate = new FuncDataTemplate<Item>((item, ns) =>
                {
                    var checkBox = new CheckBox
                    {
                        Classes = { @"page" },
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        Content = NewRowGrid(
                            NewCellTextBlock(nameof(Item.Name)),
                            NewCellTextBlock(nameof(Item.TypeName)),
                            NewCellTextBlock(nameof(Item.Group)),
                            NewCellTextBlock(nameof(Item.Desc)),
                            new Thickness(0))
                    };
                    checkBox.Bind(ToggleButton_IsCheckedProperty, new Binding(nameof(Item.IsChecked)) { Mode = BindingMode.TwoWay });
                    return checkBox;
                }),
                // The tick is what counts, the selection only moves the keyboard focus.
                SelectionMode = SelectionMode.Single
            };
            _listBox.KeyDown += ListBoxOnKeyDown;
            Grid.SetRow(_listBox, 1);
            listGrid.Children.Add(_listBox);
            Grid.SetRow(listGrid, 2);
            root.Children.Add(listGrid);

            // The buttons.
            var buttonsGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,6,Auto,12,*,Auto,6,Auto"),
                Margin = new Thickness(0, 8, 0, 0)
            };
            var selectAllButton = new Button { Content = @"Select All" };
            selectAllButton.Click += (s, e) => SetVisibleChecked(true);
            buttonsGrid.Children.Add(selectAllButton);
            var selectNoneButton = new Button { Content = @"Select None" };
            selectNoneButton.Click += (s, e) => SetVisibleChecked(false);
            Grid.SetColumn(selectNoneButton, 2);
            buttonsGrid.Children.Add(selectNoneButton);
            _countTextBlock = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_countTextBlock, 4);
            buttonsGrid.Children.Add(_countTextBlock);
            _okButton = new Button { Content = @"OK", MinWidth = 80, IsDefault = true,
                HorizontalContentAlignment = HorizontalAlignment.Center };
            _okButton.Click += (s, e) =>
            {
                _accepted = true;
                Close();
            };
            Grid.SetColumn(_okButton, 5);
            buttonsGrid.Children.Add(_okButton);
            var cancelButton = new Button { Content = @"Cancel", MinWidth = 80, IsCancel = true,
                HorizontalContentAlignment = HorizontalAlignment.Center };
            cancelButton.Click += (s, e) => Close();
            Grid.SetColumn(cancelButton, 7);
            buttonsGrid.Children.Add(cancelButton);
            Grid.SetRow(buttonsGrid, 3);
            root.Children.Add(buttonsGrid);

            // Dense rows, as in the lists of the editor.
            Styles.Add(new Avalonia.Styling.Style(x => x.OfType<ListBoxItem>())
            {
                Setters =
                {
                    new Avalonia.Styling.Setter(PaddingProperty, ItemPadding),
                    new Avalonia.Styling.Setter(MinHeightProperty, 0.0)
                }
            });
            Styles.Add(new Avalonia.Styling.Style(x => x.OfType<CheckBox>().Class(@"page"))
            {
                Setters =
                {
                    new Avalonia.Styling.Setter(MinHeightProperty, 0.0),
                    new Avalonia.Styling.Setter(PaddingProperty, new Thickness(CheckBoxContentPaddingLeft, 0, 0, 0))
                }
            });

            Content = root;
            UpdateCountText();
        }

        private static readonly AvaloniaProperty ToggleButton_IsCheckedProperty =
            Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty;

        private static Grid NewRowGrid(Control name, Control type, Control group, Control desc, Thickness margin)
        {
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(@"220,170,140,*"),
                Margin = margin
            };
            grid.Children.Add(name);
            Grid.SetColumn(type, 1);
            grid.Children.Add(type);
            Grid.SetColumn(group, 2);
            grid.Children.Add(group);
            Grid.SetColumn(desc, 3);
            grid.Children.Add(desc);
            return grid;
        }

        private static TextBlock NewCellTextBlock(string path)
        {
            var textBlock = new TextBlock
            {
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            textBlock.Bind(TextBlock.TextProperty, new Binding(path));
            textBlock.Bind(ToolTip.TipProperty, new Binding(path));
            return textBlock;
        }

        private void ListBoxOnKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Space || _listBox?.SelectedItem is not Item item) return;
            item.IsChecked = !item.IsChecked;
            e.Handled = true;
        }

        private void ApplyFilter()
        {
            if (_filterTextBox is null || _typeComboBox is null) return;

            string filter = _filterTextBox.Text?.Trim() ?? @"";
            string? typeName = _typeComboBox.SelectedIndex > 0 ? _typeComboBox.SelectedItem as string : null;

            _visibleItems.Clear();
            foreach (Item item in _items)
            {
                if (typeName is not null && !StringHelper.CompareIgnoreCase(item.TypeName, typeName))
                    continue;
                if (filter != @"" &&
                    !Contains(item.Name, filter) && !Contains(item.TypeName, filter) &&
                    !Contains(item.Group, filter) && !Contains(item.Desc, filter))
                    continue;
                _visibleItems.Add(item);
            }

            UpdateCountText();
        }

        private static string NormalizedPath(string fileFullName)
        {
            try
            {
                return System.IO.Path.GetFullPath(fileFullName);
            }
            catch (Exception)
            {
                return fileFullName;
            }
        }

        private static bool Contains(string text, string part)
        {
            return text.IndexOf(part, StringComparison.InvariantCultureIgnoreCase) >= 0;
        }

        private void SetVisibleChecked(bool isChecked)
        {
            foreach (Item item in _visibleItems)
                item.IsChecked = isChecked;
        }

        private void UpdateCountText()
        {
            int checkedCount = _items.Count(i => i.IsChecked);
            if (_countTextBlock is not null)
                _countTextBlock.Text = $"Selected: {checkedCount} of {_items.Count}" +
                                       (_visibleItems.Count != _items.Count ? $" (shown {_visibleItems.Count})" : @"");
            if (_okButton is not null)
                _okButton.IsEnabled = checkedCount > 0;
        }

        #endregion

        #region private fields

        private const string AllTypesText = @"<All types>";

        private static readonly Thickness ItemPadding = new(6, 1, 6, 1);

        private const double CheckBoxContentPaddingLeft = 6;

        private readonly List<Item> _items;
        private readonly ObservableCollection<Item> _visibleItems = new();
        private TextBox? _filterTextBox;
        private ComboBox? _typeComboBox;
        private ListBox? _listBox;
        private TextBlock? _countTextBlock;
        private Button? _okButton;
        private bool _accepted;

        #endregion

        private class Item : INotifyPropertyChanged
        {
            public Item(DsPageDrawingInfo drawingInfo)
            {
                DrawingInfo = drawingInfo;
                Name = drawingInfo.Name;
                TypeName = drawingInfo.DsPageTypeObject?.Name ?? drawingInfo.DsPageTypeInfo.Name ?? @"";
                Group = drawingInfo.Group ?? @"";
                Desc = drawingInfo.Desc ?? @"";
            }

            public DsPageDrawingInfo DrawingInfo { get; }

            public string Name { get; }

            public string TypeName { get; }

            public string Group { get; }

            public string Desc { get; }

            public bool IsChecked
            {
                get => _isChecked;
                set
                {
                    if (_isChecked == value) return;
                    _isChecked = value;
                    OnPropertyChanged();
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;

            private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }

            private bool _isChecked;
        }
    }
}
