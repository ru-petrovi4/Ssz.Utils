using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml;
using Avalonia;
using Avalonia.Media;
using Avalonia.Metadata;

namespace Ssz.Operator.Core
{
    /// <summary>
    ///     Writes an object out as XAML, which is what <see cref="XamlHelper.Load" /> reads back.
    ///     <para>
    ///         WPF did this with its own XamlWriter, and the editor leant on it in several places: to
    ///         export the drawings of a project, to keep the drawings of a project as XAML rather than
    ///         in the binary form, to remember a brush or a piece of geometry the author drew, and to
    ///         copy a control out of imported markup. Avalonia has a reader and no writer, so this is
    ///         it.
    ///     </para>
    ///     <para>
    ///         What is written of an object is what has been set on it and nothing else, so that the
    ///         markup stays as short as what WPF wrote. For a control, that is the Avalonia properties
    ///         that hold a value of their own; for everything else, the properties whose value differs
    ///         from the one a new object of that kind starts with. A property that WPF was told to
    ///         leave out, by <see cref="DesignerSerializationVisibilityAttribute" />, is left out here
    ///         as well - the editor's own objects are marked up that way throughout.
    ///     </para>
    ///     <para>
    ///         The markup is built up as a tree first and written afterwards, because the reader
    ///         refuses a namespace declared anywhere but on the first element, so all of them have to
    ///         be known before the first element is written.
    ///     </para>
    /// </summary>
    internal static class XamlObjectWriter
    {
        #region public functions

        public const string AvaloniaXmlNamespace = @"https://github.com/avaloniaui";

        /// <summary>
        ///     The object as a piece of XAML, or an empty string when there is nothing to write.
        /// </summary>
        public static string Save(object? obj)
        {
            if (obj is null) return @"";

            Node? node = TryBuild(obj);
            if (node is null) return @"";

            var stringBuilder = new StringBuilder();
            var settings = new XmlWriterSettings
            {
                OmitXmlDeclaration = true,
                ConformanceLevel = ConformanceLevel.Fragment,
                Indent = false
            };

            using (XmlWriter xmlWriter = XmlWriter.Create(stringBuilder, settings))
            {
                Write(xmlWriter, node);
            }

            return stringBuilder.ToString();
        }

        /// <summary>
        ///     The same, written into markup that is already being built - the file the drawings of a
        ///     project are exported to, where every drawing is an element of one document.
        /// </summary>
        public static void Save(object? obj, XmlWriter xmlWriter)
        {
            if (obj is null) return;

            Node? node = TryBuild(obj);
            if (node is null) return;

            Write(xmlWriter, node);
        }

        #endregion

        #region private functions

        private static Node? TryBuild(object obj)
        {
            try
            {
                return BuildNode(obj, new HashSet<object>(ReferenceEqualityComparer.Instance), 0);
            }
            catch (Exception)
            {
                // Nothing of the editor is worth failing over because one object could not be
                // written; the caller is left with an empty string, as it was before.
                return null;
            }
        }

        /// <summary>
        ///     The element standing for one object: what goes in its attributes, what goes in an
        ///     element of its own, and what goes inside it.
        /// </summary>
        private static Node? BuildNode(object obj, HashSet<object> onTheWay, int depth)
        {
            if (depth > MaxDepth) return null;
            if (!onTheWay.Add(obj)) return null; // An object holding itself, directly or not.

            try
            {
                Type type = obj.GetType();
                var node = new Node { Type = type };

                // A geometry of its own says itself in the path markup the reader takes; the figures
                // it is made of are not a value anybody set, so nothing below would find them.
                if (obj is Geometry geometry && TryFormatGeometry(geometry, out string? figures))
                {
                    node.Attributes.Add(new Attribute(@"Figures", figures!, null));
                    return node;
                }

                // A list is written as itself, with what is in it inside it: that is how the reader
                // puts a list back together where the property it belongs to is not one it can add to.
                if (obj is IEnumerable enumerable && obj is not string)
                {
                    foreach (object? item in enumerable)
                    {
                        if (item is null) continue;
                        Node? itemNode = BuildNode(item, onTheWay, depth + 1);
                        if (itemNode is not null) node.Children.Add(itemNode);
                    }

                    return node;
                }

                PropertyInfo? contentProperty = GetContentProperty(type);
                var contentWritten = false;

                foreach (MemberValue member in GetMembers(obj))
                {
                    if (contentProperty is not null && member.Name == contentProperty.Name)
                    {
                        AddValues(node.Children, member, onTheWay, depth);
                        contentWritten = true;
                        continue;
                    }

                    if (TryFormat(member.Value, out string? text))
                    {
                        node.Attributes.Add(new Attribute(
                            member.OwnerType is null ? member.Name : member.OwnerType.Name + @"." + member.Name,
                            text!, member.OwnerType));
                        continue;
                    }

                    var propertyNode = new PropertyNode
                    {
                        Name = (member.OwnerType ?? type).Name + @"." + member.Name,
                        OwnerType = member.OwnerType ?? type
                    };
                    AddValues(propertyNode.Values, member, onTheWay, depth);
                    if (propertyNode.Values.Count > 0) node.PropertyElements.Add(propertyNode);
                }

                // What is inside a control - the children of a panel, say - is held in a property
                // nobody sets and Avalonia therefore does not count among the ones with a value of
                // their own. It is read here for itself.
                if (contentProperty is not null && !contentWritten)
                {
                    object? content = null;
                    try
                    {
                        content = contentProperty.GetValue(obj);
                    }
                    catch (Exception)
                    {
                    }

                    if (content is not null && !ReferenceEquals(content, obj))
                        AddValues(node.Children,
                            new MemberValue(contentProperty.Name, content, contentProperty.PropertyType, null),
                            onTheWay, depth);
                }

                return node;
            }
            finally
            {
                onTheWay.Remove(obj);
            }
        }

        /// <summary>
        ///     A property holding a list is written as the things in the list, when the reader can add
        ///     to that property, and as the list itself when it cannot - when the property is declared
        ///     as nothing more than an object, as the drawings of this editor declare their shapes.
        /// </summary>
        private static void AddValues(List<Node> into, MemberValue member, HashSet<object> onTheWay, int depth)
        {
            if (member.Value is null) return;

            if (member.Value is IEnumerable enumerable && member.Value is not string &&
                member.DeclaredType != typeof(object) &&
                typeof(IEnumerable).IsAssignableFrom(member.DeclaredType))
            {
                foreach (object? item in enumerable)
                {
                    if (item is null) continue;
                    Node? itemNode = BuildNode(item, onTheWay, depth + 1);
                    if (itemNode is not null) into.Add(itemNode);
                }

                return;
            }

            Node? node = BuildNode(member.Value, onTheWay, depth + 1);
            if (node is not null) into.Add(node);
        }

        #endregion

        #region what is written of an object

        /// <summary>
        ///     What a control holds is what has been set on it: Avalonia answers that itself, which is
        ///     better than guessing from what a new one of its kind would look like. Everything else is
        ///     looked at property by property.
        /// </summary>
        private static IEnumerable<MemberValue> GetMembers(object obj)
        {
            if (obj is AvaloniaObject avaloniaObject) return GetAvaloniaMembers(avaloniaObject);

            return GetClrMembers(obj);
        }

        private static IEnumerable<MemberValue> GetAvaloniaMembers(AvaloniaObject avaloniaObject)
        {
            var result = new List<MemberValue>();
            var seen = new HashSet<AvaloniaProperty>();

            IEnumerable<AvaloniaProperty> properties =
                AvaloniaPropertyRegistry.Instance.GetRegistered(avaloniaObject)
                    .Concat(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(avaloniaObject.GetType()));

            foreach (AvaloniaProperty avaloniaProperty in properties)
            {
                if (avaloniaProperty.IsReadOnly) continue;
                if (!seen.Add(avaloniaProperty)) continue;

                bool isSet;
                object? value;
                try
                {
                    isSet = avaloniaObject.IsSet(avaloniaProperty);
                    if (!isSet) continue;
                    value = avaloniaObject.GetValue(avaloniaProperty);
                }
                catch (Exception)
                {
                    continue;
                }

                if (value is null) continue;
                if (value is AvaloniaObject && ReferenceEquals(value, avaloniaObject)) continue;

                // An attached property belongs to whoever declared it - Canvas.Left and the like -
                // and its name has to say so.
                result.Add(new MemberValue(
                    avaloniaProperty.Name,
                    value,
                    avaloniaProperty.PropertyType,
                    avaloniaProperty.IsAttached ? avaloniaProperty.OwnerType : null));
            }

            return result;
        }

        private static IEnumerable<MemberValue> GetClrMembers(object obj)
        {
            Type type = obj.GetType();
            object? defaultInstance = GetDefaultInstance(type);

            foreach (PropertyInfo property in GetSerializableProperties(type))
            {
                object? value;
                try
                {
                    value = property.GetValue(obj);
                }
                catch (Exception)
                {
                    continue;
                }

                if (value is null) continue;
                if (ReferenceEquals(value, obj)) continue;

                if (!ShouldSerialize(obj, property)) continue;

                // Writing what an object of this kind starts with says nothing and makes the markup
                // longer, which is what WPF's writer left out as well.
                if (IsDefaultValue(property, value, defaultInstance)) continue;

                yield return new MemberValue(property.Name, value, property.PropertyType, null);
            }
        }

        private static IEnumerable<PropertyInfo> GetSerializableProperties(Type type)
        {
            return SerializableProperties.GetOrAdd(type, static t =>
            {
                var result = new List<PropertyInfo>();

                foreach (PropertyInfo property in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (property.GetIndexParameters().Length > 0) continue;
                    if (property.GetMethod is null || !property.GetMethod.IsPublic) continue;

                    var visibility = property.GetCustomAttribute<DesignerSerializationVisibilityAttribute>();
                    if (visibility is not null &&
                        visibility.Visibility == DesignerSerializationVisibility.Hidden) continue;

                    // A property with no setter is still worth writing when it holds a list the
                    // reader can add to - a collection of constants, say.
                    var isSettable = property.SetMethod is not null && property.SetMethod.IsPublic;
                    var isAddable = typeof(IEnumerable).IsAssignableFrom(property.PropertyType) &&
                                    property.PropertyType != typeof(string);
                    if (!isSettable && !isAddable) continue;

                    result.Add(property);
                }

                return result;
            });
        }

        /// <summary>
        ///     Honours the ShouldSerializeXxx() an object may have, which is how WPF asked an object
        ///     whether a property of it was worth writing.
        /// </summary>
        private static bool ShouldSerialize(object obj, PropertyInfo property)
        {
            MethodInfo? method = ShouldSerializeMethods.GetOrAdd(
                (obj.GetType(), property.Name),
                static key => key.Item1.GetMethod(@"ShouldSerialize" + key.Item2,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null, Type.EmptyTypes, null));

            if (method is null || method.ReturnType != typeof(bool)) return true;

            try
            {
                return (bool) (method.Invoke(obj, null) ?? true);
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static bool IsDefaultValue(PropertyInfo property, object value, object? defaultInstance)
        {
            var defaultValueAttribute = property.GetCustomAttribute<DefaultValueAttribute>();
            if (defaultValueAttribute is not null) return Equals(value, defaultValueAttribute.Value);

            if (defaultInstance is null) return false;

            object? defaultValue;
            try
            {
                defaultValue = property.GetValue(defaultInstance);
            }
            catch (Exception)
            {
                return false;
            }

            // Something where an object of this kind starts with nothing is worth writing, even an
            // empty piece of text: the editor tells the two apart.
            if (defaultValue is null) return false;
            if (ReferenceEquals(defaultValue, value)) return true;

            // An empty list says no more than no list at all.
            if (value is ICollection collection && collection.Count == 0) return true;

            try
            {
                return Equals(defaultValue, value);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static object? GetDefaultInstance(Type type)
        {
            return DefaultInstances.GetOrAdd(type, static t =>
            {
                try
                {
                    if (t.GetConstructor(Type.EmptyTypes) is null) return null;
                    return Activator.CreateInstance(t);
                }
                catch (Exception)
                {
                    return null;
                }
            });
        }

        private static PropertyInfo? GetContentProperty(Type type)
        {
            return ContentProperties.GetOrAdd(type, static t =>
            {
                foreach (PropertyInfo property in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    if (property.GetCustomAttribute<ContentAttribute>() is not null)
                        return property;

                return null;
            });
        }

        #endregion

        #region values written as text

        /// <summary>
        ///     Whether the value says everything about itself in one piece of text, which is what lets
        ///     it be written as an attribute rather than an element of its own.
        /// </summary>
        private static bool TryFormat(object? value, out string? text)
        {
            text = null;
            if (value is null) return false;

            switch (value)
            {
                case string s:
                    text = s;
                    return true;
                case bool b:
                    text = b ? @"True" : @"False";
                    return true;
                case char c:
                    text = c.ToString();
                    return true;
                case double d:
                    text = d.ToString(@"R", CultureInfo.InvariantCulture);
                    return true;
                case float f:
                    text = f.ToString(@"R", CultureInfo.InvariantCulture);
                    return true;
                case decimal m:
                    text = m.ToString(CultureInfo.InvariantCulture);
                    return true;
                case DateTime dateTime:
                    text = dateTime.ToString(@"o", CultureInfo.InvariantCulture);
                    return true;
                case TimeSpan timeSpan:
                    text = timeSpan.ToString(null, CultureInfo.InvariantCulture);
                    return true;
                case Guid guid:
                    text = guid.ToString();
                    return true;
                case Uri uri:
                    text = uri.ToString();
                    return true;
                case Enum:
                    text = value.ToString();
                    return true;
                // The reader wants six numbers; what a matrix says of itself is a table of them.
                case Matrix matrix:
                    text = String.Join(@",", new[]
                        {
                            matrix.M11, matrix.M12, matrix.M21, matrix.M22, matrix.M31, matrix.M32
                        }
                        .Select(v => v.ToString(@"R", CultureInfo.InvariantCulture)));
                    return true;
                case PathGeometry pathGeometry:
                    return TryFormatGeometry(pathGeometry, out text);
                case StreamGeometry streamGeometry:
                    return TryFormatGeometry(streamGeometry, out text);
                case ISolidColorBrush solidColorBrush when IsPlainBrush(solidColorBrush):
                    text = solidColorBrush.Color.ToString();
                    return true;
            }

            Type type = value.GetType();

            if (type.IsPrimitive)
            {
                text = Convert.ToString(value, CultureInfo.InvariantCulture);
                return text is not null;
            }

            if (SimpleAvaloniaTypes.Contains(type))
            {
                text = value.ToString();
                return !String.IsNullOrEmpty(text);
            }

            // Anything else is written out as an element of its own, property by property. A good
            // many of the editor's own objects can say themselves in one piece of text - a data
            // binding, a font - but the reader does not take them back that way, and what it cannot
            // read is worse than markup that is longer than it need be.
            return false;
        }

        /// <summary>
        ///     A geometry says itself in the same path markup the reader takes, which is shorter by far
        ///     than its figures one by one. A geometry that does not - one of the shapes Avalonia has
        ///     for a rectangle or an ellipse - is written as an element instead.
        /// </summary>
        private static bool TryFormatGeometry(Geometry geometry, out string? text)
        {
            text = null;

            string? markup;
            try
            {
                markup = geometry.ToString();
            }
            catch (Exception)
            {
                return false;
            }

            if (String.IsNullOrWhiteSpace(markup)) return false;
            if (markup!.StartsWith(geometry.GetType().Namespace ?? @"Avalonia", StringComparison.Ordinal))
                return false; // Nothing but the name of its kind.

            var first = markup.TrimStart().FirstOrDefault();
            if (first != 'M' && first != 'm') return false;

            text = markup;
            return true;
        }

        private static bool IsPlainBrush(ISolidColorBrush brush)
        {
            if (brush is Brush b)
                return Math.Abs(b.Opacity - 1.0) < Double.Epsilon && b.Transform is null;

            return Math.Abs(brush.Opacity - 1.0) < Double.Epsilon;
        }

        #endregion

        #region writing it out

        private static void Write(XmlWriter xmlWriter, Node root)
        {
            var namespaces = new NamespaceTable();
            namespaces.Collect(root, true);

            WriteNode(xmlWriter, root, namespaces, true);
        }

        private static void WriteNode(XmlWriter xmlWriter, Node node, NamespaceTable namespaces, bool isRoot)
        {
            (string prefix, string xmlNamespace) = namespaces.Get(node.Type);
            xmlWriter.WriteStartElement(prefix, node.Type.Name, xmlNamespace);

            if (isRoot) namespaces.WriteDeclarations(xmlWriter);

            foreach (Attribute attribute in node.Attributes)
                if (attribute.OwnerType is null)
                {
                    xmlWriter.WriteAttributeString(attribute.Name, attribute.Value);
                }
                else
                {
                    (string ownerPrefix, string ownerNamespace) = namespaces.Get(attribute.OwnerType);
                    if (String.IsNullOrEmpty(ownerPrefix))
                        xmlWriter.WriteAttributeString(attribute.Name, attribute.Value);
                    else
                        xmlWriter.WriteAttributeString(ownerPrefix, attribute.Name, ownerNamespace, attribute.Value);
                }

            foreach (PropertyNode propertyNode in node.PropertyElements)
            {
                (string ownerPrefix, string ownerNamespace) = namespaces.Get(propertyNode.OwnerType);
                xmlWriter.WriteStartElement(ownerPrefix, propertyNode.Name, ownerNamespace);
                foreach (Node value in propertyNode.Values) WriteNode(xmlWriter, value, namespaces, false);
                xmlWriter.WriteEndElement();
            }

            foreach (Node child in node.Children) WriteNode(xmlWriter, child, namespaces, false);

            xmlWriter.WriteEndElement();
        }

        /// <summary>
        ///     The namespaces of everything in the markup, with the one of the first element as the
        ///     plain one. They all go on the first element, because the reader allows them nowhere
        ///     else.
        /// </summary>
        private sealed class NamespaceTable
        {
            public void Collect(Node node, bool isRoot)
            {
                Add(node.Type, isRoot);

                foreach (Attribute attribute in node.Attributes)
                    if (attribute.OwnerType is not null)
                        Add(attribute.OwnerType, false);

                foreach (PropertyNode propertyNode in node.PropertyElements)
                {
                    Add(propertyNode.OwnerType, false);
                    foreach (Node value in propertyNode.Values) Collect(value, false);
                }

                foreach (Node child in node.Children) Collect(child, false);
            }

            public (string Prefix, string XmlNamespace) Get(Type type)
            {
                var xmlNamespace = GetXmlNamespace(type);
                return (_prefixes.TryGetValue(xmlNamespace, out string? prefix) ? prefix : @"", xmlNamespace);
            }

            public void WriteDeclarations(XmlWriter xmlWriter)
            {
                foreach (KeyValuePair<string, string> pair in _prefixes)
                    if (!String.IsNullOrEmpty(pair.Value))
                        xmlWriter.WriteAttributeString(@"xmlns", pair.Value, null, pair.Key);
            }

            private void Add(Type type, bool isRoot)
            {
                var xmlNamespace = GetXmlNamespace(type);
                if (_prefixes.ContainsKey(xmlNamespace)) return;

                if (isRoot)
                {
                    _prefixes.Add(xmlNamespace, @"");
                    return;
                }

                _prefixes.Add(xmlNamespace, MakePrefix(type));
            }

            private string MakePrefix(Type type)
            {
                var candidate = type.Assembly.GetName().Name?.StartsWith(@"Avalonia", StringComparison.Ordinal) == true
                    ? @"av"
                    : new string((type.Namespace ?? @"n").Split('.').Last()
                        .Where(Char.IsLetter).Select(Char.ToLowerInvariant).ToArray());
                if (String.IsNullOrEmpty(candidate)) candidate = @"n";

                var prefix = candidate;
                var i = 1;
                while (_prefixes.ContainsValue(prefix))
                {
                    prefix = candidate + i.ToString(CultureInfo.InvariantCulture);
                    i += 1;
                }

                return prefix;
            }

            private readonly Dictionary<string, string> _prefixes = new();
        }

        private static string GetXmlNamespace(Type type)
        {
            var assemblyName = type.Assembly.GetName().Name ?? @"";
            if (assemblyName.StartsWith(@"Avalonia", StringComparison.Ordinal)) return AvaloniaXmlNamespace;

            return @"clr-namespace:" + type.Namespace + @";assembly=" + assemblyName;
        }

        #endregion

        #region private fields

        private const int MaxDepth = 64;

        private static readonly ConcurrentDictionary<Type, List<PropertyInfo>> SerializableProperties = new();
        private static readonly ConcurrentDictionary<Type, object?> DefaultInstances = new();
        private static readonly ConcurrentDictionary<Type, PropertyInfo?> ContentProperties = new();
        private static readonly ConcurrentDictionary<(Type, string), MethodInfo?> ShouldSerializeMethods = new();

        /// <summary>
        ///     The kinds of value Avalonia says as text of its own accord, in the very form its reader
        ///     takes back. They have no type converter to ask, so they are named here.
        /// </summary>
        private static readonly HashSet<Type> SimpleAvaloniaTypes = new()
        {
            typeof(Point), typeof(Size), typeof(Rect), typeof(Vector),
            typeof(Thickness), typeof(CornerRadius),
            typeof(RelativePoint), typeof(RelativeRect),
            typeof(PixelPoint), typeof(PixelSize), typeof(PixelRect),
            typeof(Color), typeof(HslColor), typeof(HsvColor),
            typeof(FontFamily),
            typeof(Avalonia.Controls.GridLength)
        };

        #endregion

        #region private types

        private sealed class Node
        {
            public Type Type = null!;
            public readonly List<Attribute> Attributes = new();
            public readonly List<PropertyNode> PropertyElements = new();
            public readonly List<Node> Children = new();
        }

        private sealed class PropertyNode
        {
            public string Name = null!;
            public Type OwnerType = null!;
            public readonly List<Node> Values = new();
        }

        private readonly struct Attribute
        {
            public Attribute(string name, string value, Type? ownerType)
            {
                Name = name;
                Value = value;
                OwnerType = ownerType;
            }

            public string Name { get; }

            public string Value { get; }

            /// <summary>
            ///     Set for a property one kind of thing declares and another carries, such as the place
            ///     a canvas gives to what is in it. The name then needs saying where it came from.
            /// </summary>
            public Type? OwnerType { get; }
        }

        private readonly struct MemberValue
        {
            public MemberValue(string name, object? value, Type declaredType, Type? ownerType)
            {
                Name = name;
                Value = value;
                DeclaredType = declaredType;
                OwnerType = ownerType;
            }

            public string Name { get; }

            public object? Value { get; }

            public Type DeclaredType { get; }

            public Type? OwnerType { get; }
        }

        #endregion
    }
}
