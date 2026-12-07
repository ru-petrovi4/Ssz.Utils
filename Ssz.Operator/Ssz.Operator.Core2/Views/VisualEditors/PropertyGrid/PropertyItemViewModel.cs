using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Ssz.Operator.Core.ViewModels;
using Ssz.Operator.Core.VisualEditors.PropertyGridTypeEditors;

namespace Ssz.Operator.Core.VisualEditors
{
    /// <summary>
    ///     One row of the property grid: what the property is called, what it holds now, and whether the
    ///     author may change it.
    ///     <para>
    ///         The value is read and written through the property itself, so everything the shapes
    ///         already do on assignment - validation, notification, redrawing - happens exactly as it
    ///         does from code.
    ///     </para>
    /// </summary>
    public class PropertyItemViewModel : ViewModelBase
    {
        #region construction and destruction

        public PropertyItemViewModel(object owner, PropertyDescriptor propertyDescriptor)
        {
            Owner = owner;
            PropertyDescriptor = propertyDescriptor;

            DisplayName = propertyDescriptor.DisplayName;
            Description = propertyDescriptor.Description;
            // A property with no category of its own joins the one the shapes call Advanced, which is
            // where the WPF grid also put what it could not place.
            Category = String.IsNullOrEmpty(propertyDescriptor.Category) ||
                       propertyDescriptor.Category == CategoryAttribute.Default.Category
                ? Properties.Resources.AdvancedCategory
                : propertyDescriptor.Category;

            var propertyOrderAttribute =
                propertyDescriptor.Attributes.OfType<PropertyOrderAttribute>().FirstOrDefault();
            Order = propertyOrderAttribute?.Order ?? Int32.MaxValue;

            PropertyType = propertyDescriptor.PropertyType;

            _valuePropertyPath = propertyDescriptor.Attributes.OfType<ValuePropertyPathAttribute>()
                .FirstOrDefault()?.Path;
            _isValueEditorEnabledPropertyPath = propertyDescriptor.Attributes
                .OfType<IsValueEditorEnabledPropertyPathAttribute>().FirstOrDefault()?.Path;

            // A row that edits a property of its value is read-only when that property is, as the WPF
            // grid had it; whether the property itself has a setter does not matter then.
            bool isEditedPropertyReadOnly = _valuePropertyPath is null
                ? propertyDescriptor.IsReadOnly
                : TypeDescriptor.GetProperties(PropertyType)[_valuePropertyPath]?.IsReadOnly ?? true;
            IsReadOnly = isEditedPropertyReadOnly ||
                         propertyDescriptor.Attributes.OfType<ReadOnlyInEditorAttribute>().Any();

            // What is shown follows the object, whoever changes it: the rows opened below this one,
            // an undo, the shape itself.
            if (owner is INotifyPropertyChanged notifyingOwner)
                WeakPropertyChangedListener.Subscribe(notifyingOwner, this,
                    static (item, e) => item.OnOwnerPropertyChanged(e));
            ObserveObjectValue();

            Editor = ResolveEditor();

            SourceItems = ResolveSourceItems(out _isSourceItemsEditable);
        }

        #endregion

        #region public functions

        public object Owner { get; }

        public PropertyDescriptor PropertyDescriptor { get; }

        public string DisplayName { get; }

        /// <summary>
        ///     Whether the row has a name to show. One without (the list of the addons, named " " as
        ///     in WPF) gives the whole width of the row to its editor.
        /// </summary>
        public bool HasDisplayName => !String.IsNullOrWhiteSpace(DisplayName);

        public int EditorColumn => HasDisplayName ? 2 : 0;

        public int EditorColumnSpan => HasDisplayName ? 1 : 3;

        public string? Description { get; }

        public string Category { get; }

        public int Order { get; }

        public bool IsReadOnly { get; }

        /// <summary>
        ///     Whether the text box of the row takes no typing: the property cannot be changed, or it
        ///     opens into properties of its own and its text only says what it holds. Such text can
        ///     still be selected and copied.
        /// </summary>
        public bool IsTextReadOnly => IsReadOnly || IsExpandable;

        /// <summary>
        ///     Which of the editors of the row is shown: the one the property asked for by name, or
        ///     else the check box, the drop-down or the text box its type calls for - exactly one.
        /// </summary>
        public bool ShowCheckBox => !HasEditor && IsBoolean;

        public bool ShowComboBox => !HasEditor && !IsBoolean && IsEnum && SourceItems is null;

        /// <summary>
        ///     The drop-down of a property whose values come from a list of their own
        ///     (<see cref="ItemsSourceAttribute" />), each shown by its name.
        /// </summary>
        public bool ShowSourceItemsComboBox => !HasEditor && SourceItems is not null && !_isSourceItemsEditable;

        public bool ShowTextBox => !HasEditor && !IsBoolean && !(IsEnum && SourceItems is null) &&
                                   !ShowSourceItemsComboBox;

        /// <summary>
        ///     Whether the text box of the row also offers the values of a list, to be picked and then
        ///     kept or changed.
        /// </summary>
        public bool HasEditableSourceItems => ShowTextBox && SourceItems is not null && !IsTextReadOnly;

        /// <summary>
        ///     The values the <see cref="ItemsSourceAttribute" /> of the property offers; null when it
        ///     has none.
        /// </summary>
        public IReadOnlyList<Item>? SourceItems { get; }

        /// <summary>
        ///     The item of <see cref="SourceItems" /> the property holds, for the drop-down; picking one
        ///     sets its value. Clearing the selection sets nothing.
        /// </summary>
        public Item? SelectedSourceItem
        {
            get
            {
                if (SourceItems is null) return null;
                object? value = Value;
                return SourceItems.FirstOrDefault(i => Equals(i.Value, value));
            }
            set
            {
                if (value is null || !ShowSourceItemsComboBox) return;
                if (Equals(value.Value, Value)) return;
                Value = value.Value;
            }
        }

        /// <summary>
        ///     Puts a value picked from the list of an editable row into its text.
        /// </summary>
        public void PickSourceItem(Item item)
        {
            ValueAsString = item.Value?.ToString() ?? @"";
        }

        public Type PropertyType { get; }

        /// <summary>
        ///     What the editor of the row edits: the value of the property, or, when the property names
        ///     a <see cref="ValuePropertyPathAttribute" />, that property of its value - the constant
        ///     value of a data binding, for one.
        /// </summary>
        public object? Value
        {
            get
            {
                (object? target, PropertyDescriptor? descriptor) = GetEdited();
                if (target is null || descriptor is null) return null;

                try
                {
                    return descriptor.GetValue(target);
                }
                catch (Exception)
                {
                    return null;
                }
            }
            set
            {
                if (IsReadOnly) return;

                (object? target, PropertyDescriptor? descriptor) = GetEdited();
                if (target is not null && descriptor is not null)
                    try
                    {
                        descriptor.SetValue(target, value);
                    }
                    catch (Exception)
                    {
                        // A value the property refuses is simply not taken; the grid shows what is there.
                    }

                RaiseValueChanged();
            }
        }

        /// <summary>
        ///     The value of the property itself, whatever the editor of the row edits: what the row
        ///     opens into.
        /// </summary>
        public object? ObjectValue => GetValueSafe();

        /// <summary>
        ///     Whether the editor of the row can be used now. The editor of a data binding cannot while
        ///     the binding takes its value from the data source; the binding is then edited below the row.
        /// </summary>
        public bool IsValueEditorEnabled
        {
            get
            {
                if (_isValueEditorEnabledPropertyPath is null) return true;

                object? objectValue = GetValueSafe();
                if (objectValue is null) return true;

                try
                {
                    return TypeDescriptor.GetProperties(objectValue)[_isValueEditorEnabledPropertyPath]
                        ?.GetValue(objectValue) as bool? ?? true;
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        /// <summary>
        ///     The value as the author types it. Anything that has a converter from text is edited as
        ///     text, which is what the WPF grid did for the great majority of the properties.
        /// </summary>
        public string ValueAsString
        {
            get
            {
                (object? target, PropertyDescriptor? descriptor) = GetEdited();
                if (target is null || descriptor is null) return @"";

                object? value;
                try
                {
                    value = descriptor.GetValue(target);
                }
                catch (Exception)
                {
                    return @"";
                }

                if (value is null) return @"";

                try
                {
                    return descriptor.Converter.ConvertToString(null, CultureInfo.CurrentCulture, value)
                           ?? value.ToString() ?? @"";
                }
                catch (Exception)
                {
                    return value.ToString() ?? @"";
                }
            }
            set
            {
                if (IsReadOnly) return;

                (object? target, PropertyDescriptor? descriptor) = GetEdited();
                if (target is not null && descriptor is not null)
                    try
                    {
                        object? converted =
                            descriptor.Converter.ConvertFromString(null, CultureInfo.CurrentCulture, value);
                        descriptor.SetValue(target, converted);
                    }
                    catch (Exception)
                    {
                        // Text that does not convert leaves the property as it was.
                    }

                RaiseValueChanged();
            }
        }

        /// <summary>
        ///     The values a property of an enumeration type may take, for the drop-down.
        /// </summary>
        public IReadOnlyList<object>? EnumValues =>
            PropertyType.IsEnum ? Enum.GetValues(PropertyType).Cast<object>().ToArray() : null;

        public bool IsBoolean => PropertyType == typeof(bool) || PropertyType == typeof(bool?);

        public bool IsEnum => PropertyType.IsEnum;

        /// <summary>
        ///     The colour of the name of the property, as in the WPF grid: blue when the property is
        ///     not a plain value - a data binding that takes its value from the data source, or a list
        ///     that holds something - grey when it cannot be changed, and the colour of the theme
        ///     otherwise.
        /// </summary>
        public object? NameForeground
        {
            get
            {
                if (GetValueSafe() is System.Collections.IList list)
                    return list.Count > 0 ? CompoundValueBrush : AvaloniaProperty.UnsetValue;

                if (IsExpandable)
                    return IsValueEditorEnabled ? AvaloniaProperty.UnsetValue : CompoundValueBrush;

                return IsReadOnly ? ReadOnlyValueBrush : AvaloniaProperty.UnsetValue;
            }
        }

        /// <summary>
        ///     Whether the row opens into the properties of the value itself, which is how the data
        ///     bindings and the brushes of a shape are edited.
        /// </summary>
        public bool IsExpandable
        {
            get
            {
                if (SourceItems is not null) return false;

                if (IsBoolean || IsEnum || PropertyType.IsPrimitive || PropertyType == typeof(string) ||
                    PropertyType == typeof(decimal) || PropertyType == typeof(DateTime))
                    return false;

                if (PropertyDescriptor.Attributes.OfType<ExpandableObjectAttribute>().Any())
                    return true;

                return PropertyType.GetCustomAttribute<ExpandableObjectAttribute>() is not null;
            }
        }

        /// <summary>
        ///     The control this property is edited with, when it asked for one of its own through an
        ///     Editor attribute; null leaves the grid to choose by the type of the property.
        /// </summary>
        public Control? Editor { get; }

        public bool HasEditor => Editor is not null;

        public bool HasNoEditor => Editor is null;

        /// <summary>
        ///     The value for the check box. Every row carries a check box, a drop-down and a text box and
        ///     shows the one its type calls for, so the hidden ones must neither read the value as their
        ///     own type nor write anything back: a property that is not a boolean reads as null here and
        ///     ignores what the check box sets.
        /// </summary>
        public bool? BoolValue
        {
            get => IsBoolean ? GetValueSafe() as bool? : null;
            set
            {
                if (!IsBoolean) return;
                if (value is null && PropertyType == typeof(bool)) return;
                Value = value;
            }
        }

        /// <summary>
        ///     The value for the drop-down, on the same terms as <see cref="BoolValue" />: only an
        ///     enumeration has one, and the drop-down clearing its selection sets nothing.
        /// </summary>
        public object? EnumValue
        {
            get => IsEnum ? GetValueSafe() : null;
            set
            {
                if (!IsEnum || value is null || !PropertyType.IsInstanceOfType(value)) return;
                Value = value;
            }
        }

        public void NotifyValueChanged()
        {
            RaiseValueChanged();
        }

        #endregion

        #region private functions

        /// <summary>
        ///     Builds the editor the property named, the way the WPF property grid did: the attribute
        ///     carries the name of a type, and a type that is one of ours is asked for its control.
        /// </summary>
        private Control? ResolveEditor()
        {
            EditorAttribute? editorAttribute =
                PropertyDescriptor.Attributes.OfType<EditorAttribute>().FirstOrDefault();
            if (editorAttribute is null) return null;

            try
            {
                Type? editorType = Type.GetType(editorAttribute.EditorTypeName);
                if (editorType is null) return null;

                if (Activator.CreateInstance(editorType) is not ITypeEditor typeEditor) return null;

                return typeEditor.ResolveEditor(this);
            }
            catch (Exception)
            {
                // An editor that cannot be built leaves the property to the plain one.
                return null;
            }
        }

        /// <summary>
        ///     Asks the <see cref="ItemsSourceAttribute" /> of the property, if it has one, for the
        ///     values to offer.
        /// </summary>
        private IReadOnlyList<Item>? ResolveSourceItems(out bool isEditable)
        {
            isEditable = false;

            ItemsSourceAttribute? itemsSourceAttribute =
                PropertyDescriptor.Attributes.OfType<ItemsSourceAttribute>().FirstOrDefault();
            if (itemsSourceAttribute is null) return null;

            isEditable = itemsSourceAttribute.IsEditable;
            try
            {
                if (Activator.CreateInstance(itemsSourceAttribute.Type) is not IItemsSource itemsSource)
                    return null;
                return itemsSource.GetValues();
            }
            catch (Exception)
            {
                // A list that cannot be had leaves the property to be typed.
                isEditable = true;
                return null;
            }
        }

        private void RaiseValueChanged()
        {
            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Post(RaiseValueChanged);
                return;
            }

            OnPropertyChanged(nameof(Value));
            OnPropertyChanged(nameof(ValueAsString));
            OnPropertyChanged(nameof(BoolValue));
            OnPropertyChanged(nameof(EnumValue));
            OnPropertyChanged(nameof(SelectedSourceItem));
            OnPropertyChanged(nameof(ObjectValue));
            OnPropertyChanged(nameof(IsValueEditorEnabled));
            OnPropertyChanged(nameof(NameForeground));
        }

        private object? GetValueSafe()
        {
            try
            {
                return PropertyDescriptor.GetValue(Owner);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        ///     The object and the property of it the editor of the row edits.
        /// </summary>
        private (object? target, PropertyDescriptor? descriptor) GetEdited()
        {
            if (_valuePropertyPath is null) return (Owner, PropertyDescriptor);

            object? objectValue = GetValueSafe();
            if (objectValue is null) return (null, null);

            return (objectValue, TypeDescriptor.GetProperties(objectValue)[_valuePropertyPath]);
        }

        private void OnOwnerPropertyChanged(PropertyChangedEventArgs e)
        {
            if (!String.IsNullOrEmpty(e.PropertyName) && e.PropertyName != PropertyDescriptor.Name) return;

            ObserveObjectValue();
            RaiseValueChanged();
        }

        /// <summary>
        ///     A row whose editor edits a property of the value, or is enabled by one, follows that
        ///     value too - a data binding whose constant value is typed in the rows opened below.
        /// </summary>
        private void ObserveObjectValue()
        {
            object? objectValue = GetValueSafe();
            // A list is followed too: the colour of its name says whether it holds anything.
            if (_valuePropertyPath is null && _isValueEditorEnabledPropertyPath is null &&
                objectValue is not System.Collections.IList) return;

            if (ReferenceEquals(objectValue, _observedObjectValue)) return;

            _objectValueSubscription?.Dispose();
            _objectValueSubscription = null;
            _observedObjectValue = objectValue;

            if (objectValue is INotifyPropertyChanged notifyingObjectValue)
                _objectValueSubscription = WeakPropertyChangedListener.Subscribe(notifyingObjectValue, this,
                    static (item, e) => item.OnObjectValuePropertyChanged(e));
        }

        /// <remarks>
        ///     Any change counts: what the row shows is often worked out from other properties - the
        ///     text of a command from its name and options - which do not announce it themselves.
        /// </remarks>
        private void OnObjectValuePropertyChanged(PropertyChangedEventArgs e)
        {
            RaiseValueChanged();
        }

        #endregion

        #region private fields

        private static readonly IBrush CompoundValueBrush = Brushes.Blue;
        private static readonly IBrush ReadOnlyValueBrush = Brushes.Gray;

        private readonly string? _valuePropertyPath;
        private readonly string? _isValueEditorEnabledPropertyPath;
        private object? _observedObjectValue;

        private readonly bool _isSourceItemsEditable;
        private IDisposable? _objectValueSubscription;

        #endregion
    }

    /// <summary>
    ///     Listens to an object for a row of the property grid without keeping the row alive: the
    ///     objects outlive the properties window, and the rows must not live as long as they do.
    /// </summary>
    internal sealed class WeakPropertyChangedListener : IDisposable
    {
        #region construction and destruction

        private WeakPropertyChangedListener(INotifyPropertyChanged source, object target,
            Action<object, PropertyChangedEventArgs> handler)
        {
            _source = source;
            _target = new WeakReference<object>(target);
            _handler = handler;
            _source.PropertyChanged += OnPropertyChanged;
        }

        public void Dispose()
        {
            _source.PropertyChanged -= OnPropertyChanged;
        }

        #endregion

        #region public functions

        /// <param name="handler">Must not hold the target itself; it is handed the target.</param>
        public static IDisposable Subscribe<T>(INotifyPropertyChanged source, T target,
            Action<T, PropertyChangedEventArgs> handler)
            where T : class
        {
            return new WeakPropertyChangedListener(source, target, (t, e) => handler((T) t, e));
        }

        #endregion

        #region private functions

        private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_target.TryGetTarget(out object? target))
                _handler(target, e);
            else
                Dispose();
        }

        #endregion

        #region private fields

        private readonly INotifyPropertyChanged _source;
        private readonly WeakReference<object> _target;
        private readonly Action<object, PropertyChangedEventArgs> _handler;

        #endregion
    }
}
