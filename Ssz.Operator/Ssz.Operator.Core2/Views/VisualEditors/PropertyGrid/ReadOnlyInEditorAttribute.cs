using System;

namespace Ssz.Operator.Core.VisualEditors
{
    /// <summary>
    ///     Marks a property the property grid shows but does not let the author change.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class ReadOnlyInEditorAttribute : Attribute
    {
    }

    /// <summary>
    ///     Marks a property whose own properties the grid shows as a nested group.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class)]
    public class ExpandableObjectAttribute : Attribute
    {
    }

    /// <summary>
    ///     Makes the editor in the row of a property edit a property of its value rather than the value
    ///     itself: the editor of a data binding shows and sets its constant value, for one, while the
    ///     binding as a whole is opened below the row.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class ValuePropertyPathAttribute : Attribute
    {
        public ValuePropertyPathAttribute(string path)
        {
            Path = path;
        }

        public string Path { get; }
    }

    /// <summary>
    ///     A boolean property of the value of a property that says whether the editor in its row can be
    ///     used: that of a data binding only while the binding is constant, for one.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class IsValueEditorEnabledPropertyPathAttribute : Attribute
    {
        public IsValueEditorEnabledPropertyPathAttribute(string path)
        {
            Path = path;
        }

        public string Path { get; }
    }

    /// <summary>
    ///     The kinds of item the collection editor offers to add to a collection property. Without it
    ///     the editor adds items of the element type of the collection.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class NewItemTypesAttribute : Attribute
    {
        public NewItemTypesAttribute(params Type[] types)
        {
            Types = types;
        }

        public Type[] Types { get; }
    }

    /// <summary>
    ///     The order of a property inside its category. Properties without one follow those with one,
    ///     in the order their names give.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public class PropertyOrderAttribute : Attribute
    {
        public PropertyOrderAttribute(int order)
        {
            Order = order;
        }

        public int Order { get; }
    }
}
