using System;
using System.Collections.Generic;

namespace Ssz.Operator.Core.VisualEditors
{
    /// <summary>
    ///     Makes the grid offer a property's values from a list rather than leave them to be typed.
    ///     <para>
    ///         Ported from the WPF property grid. A list that is not editable is a drop-down whose
    ///         items show names of their own and set values of their own (the model engine is shown by
    ///         its name and set by its guid, for one). An editable one is a box to type into that also
    ///         offers the values of the list; the value picked is put into the box as text.
    ///     </para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class ItemsSourceAttribute : Attribute
    {
        public ItemsSourceAttribute(Type type, bool isEditable = false)
        {
            if (!typeof(IItemsSource).IsAssignableFrom(type))
                throw new ArgumentException(@"Type must implement the IItemsSource interface.", nameof(type));

            Type = type;
            IsEditable = isEditable;
        }

        /// <summary>
        ///     The <see cref="IItemsSource" /> the values come from. It is asked each time the row is
        ///     built, so the list follows what the project has at the time.
        /// </summary>
        public Type Type { get; }

        public bool IsEditable { get; }
    }

    public interface IItemsSource
    {
        ItemCollection GetValues();
    }

    /// <summary>
    ///     One of the values offered, with the name it is shown by.
    /// </summary>
    public class Item
    {
        public string DisplayName { get; set; } = @"";

        public object? Value { get; set; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    public class ItemCollection : List<Item>
    {
        public void Add(object value)
        {
            base.Add(new Item { DisplayName = value.ToString() ?? @"", Value = value });
        }

        public void Add(object value, string displayName)
        {
            base.Add(new Item { DisplayName = displayName, Value = value });
        }
    }
}
