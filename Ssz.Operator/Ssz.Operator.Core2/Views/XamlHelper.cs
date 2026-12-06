using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Svg.Skia;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.VisualBasic;
using Microsoft.Win32;
using OxyPlot;
using Ssz.Operator.Core.ControlsCommon;
using Ssz.Operator.Core.Properties;
using Ssz.Operator.Core.Utils;
using Ssz.Utils;
using Svg;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using StringHelper = Ssz.Utils.StringHelper;

namespace Ssz.Operator.Core
{
    public static class XamlHelper
    {
        #region public functions

        public const string XamlDescBegin = @"<!--Desc:";
        public const string XamlDescV2Begin = @"<!--DescV2:";
        public const string XamlDescEnd = @"-->";

        public static string GetXamlWithAbsolutePaths(string? xamlWithRelativePaths, string? filesDirectoryFullName)
        {
            if (string.IsNullOrWhiteSpace(xamlWithRelativePaths) || string.IsNullOrEmpty(filesDirectoryFullName))
                return xamlWithRelativePaths ?? "";

            xamlWithRelativePaths = UpdateXamlWithRelativePathsVersion(xamlWithRelativePaths!);

            var xamlWithRelativePaths_Desc = GetXamlDesc(xamlWithRelativePaths);
            var xamlWithRelativePaths_WithoutDesc = GetXamlWithoutDesc(xamlWithRelativePaths);

            if (string.IsNullOrWhiteSpace(xamlWithRelativePaths_WithoutDesc))
            {
                var defaultValue = xamlWithRelativePaths_Desc.TryGetValue(@"");
                if (String.IsNullOrEmpty(defaultValue))
                    return @"";
                string relativePath = Uri.UnescapeDataString(defaultValue);
                if (Path.HasExtension(relativePath) && IsRelativePath(relativePath))
                {
                    string fileFullName = Path.Combine(filesDirectoryFullName, relativePath);
                    xamlWithRelativePaths_Desc[@""] = Uri.EscapeDataString(fileFullName);
                }

                return AddXamlDesc(null, xamlWithRelativePaths_Desc);
            }
            else
            {
                var result = new StringBuilder();

                var lastIndex = 0;
                for (; ; )
                {
                    if (lastIndex >= xamlWithRelativePaths_WithoutDesc!.Length) break;
                    var i = xamlWithRelativePaths_WithoutDesc.IndexOf(@"=""file:./", lastIndex,
                        StringComparison.InvariantCultureIgnoreCase);

                    if (i >= 0)
                    {
                        i = i + 9;
                        result.Append(xamlWithRelativePaths_WithoutDesc, lastIndex, i - 9 - lastIndex);
                        var quoteIndex = xamlWithRelativePaths_WithoutDesc.IndexOf('"', i);
                        if (quoteIndex == -1) break;
                        string relativePath = Uri.UnescapeDataString(xamlWithRelativePaths_WithoutDesc.Substring(i, quoteIndex - i));
                        lastIndex = quoteIndex + 1;
                        result.Append(@"=""");
                        string fileFullName = Path.Combine(filesDirectoryFullName, relativePath);
                        result.Append(GetFileUriStringWithAbsolutePath(fileFullName));
                        result.Append('"');
                    }
                    else
                    {
                        result.Append(xamlWithRelativePaths_WithoutDesc, lastIndex, xamlWithRelativePaths_WithoutDesc.Length - lastIndex);
                        break;
                    }
                }

                return AddXamlDesc(result.ToString(), xamlWithRelativePaths_Desc);
            }
        }

        public static string? GetXamlWithRelativePathsAndCopyFiles(
            string? xamlWithAbsolutePaths,
            string? filesDirectoryFullName)
        {
            if (string.IsNullOrWhiteSpace(xamlWithAbsolutePaths))
                return @"";

            Dictionary<byte[], FileInfo>? filesStoreInfo = null;

            //xamlWithAbsolutePaths = UpdateXamlWithAbsolutePathsVersion(xamlWithAbsolutePaths!);

            var xamlWithAbsolutePaths_Desc = GetXamlDesc(xamlWithAbsolutePaths);
            var xamlWithAbsolutePaths_WithoutDesc = GetXamlWithoutDesc(xamlWithAbsolutePaths);

            if (string.IsNullOrWhiteSpace(xamlWithAbsolutePaths_WithoutDesc))
            {
                var defaultValue = xamlWithAbsolutePaths_Desc.TryGetValue(@"");
                if (String.IsNullOrEmpty(defaultValue))
                    return @"";
                string absolutePath = Uri.UnescapeDataString(defaultValue);
                if (Path.HasExtension(absolutePath) && !IsRelativePath(absolutePath))
                {
                    if (string.IsNullOrEmpty(filesDirectoryFullName))
                        return null; // Failed to convert                    

                    var filesStoreDirectoryInfo = new DirectoryInfo(filesDirectoryFullName);
                    var sourceFileInfo = new FileInfo(absolutePath);
                    var destinationFileInfo =
                        GetDestinationFileInfoAndCopyFile(sourceFileInfo, filesStoreDirectoryInfo, ref filesStoreInfo);

                    xamlWithAbsolutePaths_Desc[@""] = Uri.EscapeDataString(destinationFileInfo.Name);
                }

                return AddXamlDesc(null, xamlWithAbsolutePaths_Desc);
            }
            else
            {
                var result = new StringBuilder();

                DirectoryInfo? filesStoreDirectoryInfo = null;

                var lastIndex = 0;
                for (; ; )
                {
                    if (lastIndex >= xamlWithAbsolutePaths_WithoutDesc!.Length) break;
                    var i = xamlWithAbsolutePaths_WithoutDesc.IndexOf(@"=""file:///", lastIndex,
                        StringComparison.InvariantCultureIgnoreCase);

                    if (i >= 0)
                    {
                        if (string.IsNullOrEmpty(filesDirectoryFullName))
                            return null; // Failed to convert                    

                        if (filesStoreDirectoryInfo is null)
                            filesStoreDirectoryInfo = new DirectoryInfo(filesDirectoryFullName);

                        result.Append(xamlWithAbsolutePaths_WithoutDesc, lastIndex, i - lastIndex);

                        i = i + 10;

                        var quoteIndex = xamlWithAbsolutePaths_WithoutDesc.IndexOf('"', i);
                        if (quoteIndex == -1) break;
                        string absolutePath = Uri.UnescapeDataString(xamlWithAbsolutePaths_WithoutDesc.Substring(i, quoteIndex - i));
                        var sourceFileInfo = new FileInfo(absolutePath);
                        var destinationFileInfo =
                            GetDestinationFileInfoAndCopyFile(sourceFileInfo, filesStoreDirectoryInfo, ref filesStoreInfo);

                        lastIndex = quoteIndex + 1;
                        result.Append(@"=""");
                        result.Append(GetFileUriStringWithRelativePath(destinationFileInfo.Name));
                        result.Append('"');
                    }
                    else
                    {
                        result.Append(xamlWithAbsolutePaths_WithoutDesc, lastIndex, xamlWithAbsolutePaths_WithoutDesc.Length - lastIndex);
                        break;
                    }
                }

                return AddXamlDesc(result.ToString(), xamlWithAbsolutePaths_Desc);
            }
        }

        public static string GetXamlWithRelativePaths(string xamlWithAbsolutePaths, string filesDirectoryFullName)
        {
            if (string.IsNullOrWhiteSpace(xamlWithAbsolutePaths)) return "";

            xamlWithAbsolutePaths = UpdateXamlWithAbsolutePathsVersion(xamlWithAbsolutePaths!);

            var xamlWithAbsolutePaths_Desc = GetXamlDesc(xamlWithAbsolutePaths);
            string xamlWithAbsolutePaths_WithoutDesc = GetXamlWithoutDesc(xamlWithAbsolutePaths) ?? @"";

            if (string.IsNullOrWhiteSpace(xamlWithAbsolutePaths_WithoutDesc))
            {
                var defaultValue = xamlWithAbsolutePaths_Desc.TryGetValue(@"");
                if (String.IsNullOrEmpty(defaultValue))
                    return @"";
                string absolutePath = Uri.UnescapeDataString(defaultValue);
                if (Path.HasExtension(absolutePath) && !IsRelativePath(absolutePath))
                {
                    if (string.IsNullOrEmpty(filesDirectoryFullName))
                        return @""; // Failed to convert                    
                    
                    StringHelper.ReplaceIgnoreCase(ref absolutePath,
                        filesDirectoryFullName + Path.DirectorySeparatorChar,
                        @"");                    

                    xamlWithAbsolutePaths_Desc[@""] = Uri.EscapeDataString(absolutePath);
                }

                return AddXamlDesc(null, xamlWithAbsolutePaths_Desc);
            }
            else
            {                
                StringHelper.ReplaceIgnoreCase(ref xamlWithAbsolutePaths_WithoutDesc,
                    @"file:///" + Uri.EscapeDataString(filesDirectoryFullName + Path.DirectorySeparatorChar),
                    @"file:./");
                StringHelper.ReplaceIgnoreCase(ref xamlWithAbsolutePaths_WithoutDesc,
                    @"file:///" + filesDirectoryFullName + Path.DirectorySeparatorChar,
                    @"file:./");
                return AddXamlDesc(xamlWithAbsolutePaths_WithoutDesc, xamlWithAbsolutePaths_Desc);
            }
        }

        /// <summary>
        ///     The object as XAML, which <see cref="Load" /> reads back.
        ///     <para>
        ///         WPF wrote this with XamlWriter.Save. Avalonia has a reader and no writer, so the
        ///         editor brings its own - see <see cref="XamlObjectWriter" />.
        ///     </para>
        /// </summary>
        public static string Save(object obj)
        {
            return XamlObjectWriter.Save(obj);
        }

        public static void Save(object obj, XmlTextWriter xmlTextWriter)
        {
            XamlObjectWriter.Save(obj, xmlTextWriter);
        }

        public static object? Load(string? xaml)
        {
            if (string.IsNullOrWhiteSpace(xaml))
                return null;

            return UIDispatcherInvoke(() =>
            {
                try
                {
                    return ParseCached(xaml, true);
                }
                catch (Exception ex)
                {
                    DsProject.LoggersSet.Logger.LogError(ex, @"");
                    return null;
                }
            });
        }

        /// <summary>
        ///    Может быть:
        ///    <para>XAML</para>
        ///    <para>file_name.ext&Stretch=stretch_type</para>
        /// </summary>
        /// <param name="xamlWithDesc"></param>
        /// <param name="filesDirectoryFullName"></param>
        /// <returns></returns>
        public static async Task<object?> LoadFromXamlWithDescAsync(string xamlWithDesc, string? filesDirectoryFullName)
        {
            if (string.IsNullOrWhiteSpace(xamlWithDesc))
                return null;

            try
            {
                // XAML
                string? xamlWithoutDesc = GetXamlWithoutDesc(xamlWithDesc);
                if (!string.IsNullOrWhiteSpace(xamlWithoutDesc))
                {
                    xamlWithoutDesc = PrepareObsoleteXaml(xamlWithoutDesc);
                    if (string.IsNullOrWhiteSpace(xamlWithoutDesc))
                        return null;

                    return UIDispatcherInvoke<object?>(() => ParseCached(xamlWithoutDesc, false));
                }

                var xamlDesc = GetXamlDesc(xamlWithDesc);
                var defaultValue = xamlDesc.TryGetValue(@"");
                if (string.IsNullOrWhiteSpace(defaultValue))
                    return null;
                string path = Uri.UnescapeDataString(defaultValue);

                if (!String.IsNullOrEmpty(filesDirectoryFullName) && IsRelativePath(path))
                    path = Path.Combine(filesDirectoryFullName!, path);
                var stream = await DsProject.GetStreamAsync(path);
                if (stream is null)
                    return null;

                return UIDispatcherInvoke<object?>(() =>
                    LoadFileContent(stream, Path.GetExtension(defaultValue) ?? @"", GetDescStretch(xamlDesc)));
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"");
                return null;
            }            
        }

        public static void GetUsedFileNames(string xamlWithRelativePaths, HashSet<string> usedFileNames)
        {
            if (string.IsNullOrWhiteSpace(xamlWithRelativePaths))
                return;

            var xamlWithRelativePaths_WithoutDesc = GetXamlWithoutDesc(xamlWithRelativePaths);

            if (string.IsNullOrWhiteSpace(xamlWithRelativePaths_WithoutDesc))
            {
                var xamlWithRelativePaths_Desc = GetXamlDesc(xamlWithRelativePaths);

                var defaultValue = xamlWithRelativePaths_Desc.TryGetValue(@"");
                if (String.IsNullOrEmpty(defaultValue))
                    return;
                string relativePath = Uri.UnescapeDataString(defaultValue);
                if (Path.HasExtension(relativePath))
                    usedFileNames.Add(Path.GetFileName(relativePath));
            }
            else
            {
                var lastIndex = 0;
                for (; ; )
                {
                    if (lastIndex >= xamlWithRelativePaths_WithoutDesc!.Length) break;
                    var i = xamlWithRelativePaths_WithoutDesc.IndexOf(@"=""file:./", lastIndex,
                        StringComparison.InvariantCultureIgnoreCase);

                    if (i >= 0)
                    {
                        i = i + 9;
                        var quoteIndex = xamlWithRelativePaths_WithoutDesc.IndexOf('"', i);
                        if (quoteIndex == -1) break;
                        string relativePath = Uri.UnescapeDataString(xamlWithRelativePaths_WithoutDesc.Substring(i, quoteIndex - i));
                        lastIndex = quoteIndex + 1;
                        usedFileNames.Add(relativePath);
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        ///     Says how the content of a shape is to fill it, by writing the choice into the XAML
        ///     itself: an image carries its own stretch, and anything else is wrapped in a viewbox.
        /// </summary>
        public static string SetXamlContentStretch(string xaml, Stretch stretch)
        {
            if (String.IsNullOrWhiteSpace(xaml)) return xaml;

            try
            {
                CaseInsensitiveOrderedDictionary<string?> desc = GetXamlDesc(xaml);

                desc[@"Stretch"] = new Any(stretch).ValueAsString(false);

                // A picture named by its file carries its stretch in what names it.
                if (String.IsNullOrWhiteSpace(GetXamlWithoutDesc(xaml)))
                    return AddXamlDesc(null, desc);

                var previewContent = Load(xaml) as Control;
                if (previewContent is null) return xaml;

                if (previewContent is Image image)
                {
                    image.Stretch = stretch;
                    xaml = AddXamlDesc(Save(image), desc);
                }
                else if (previewContent is Viewbox viewbox)
                {
                    if (stretch == Stretch.None)
                    {
                        xaml = AddXamlDesc(Save(viewbox.Child!), desc);
                    }
                    else
                    {
                        viewbox.Stretch = stretch;
                        xaml = AddXamlDesc(Save(viewbox), desc);
                    }
                }
                else if (stretch != Stretch.None)
                {
                    var newViewbox = new Viewbox
                    {
                        Child = previewContent,
                        Stretch = stretch
                    };
                    xaml = AddXamlDesc(Save(newViewbox), desc);
                }

                return xaml;
            }
            catch (Exception)
            {
                return xaml;
            }
        }

        public static string Save(Brush? brush)
        {
            return XamlObjectWriter.Save(brush);
        }

        /// <summary>
        ///     The content of a shape made from a file: a picture or a XAML file.
        ///     <para>
        ///         A picture is not written as XAML, as WPF did: the content only names the file and how
        ///         it fills the shape (<see cref="LoadFromXamlWithDescAsync" /> reads it), and the file
        ///         is copied into the files of the drawing when the drawing is saved. A XAML file is
        ///         taken as it is. Anything else is refused.
        ///     </para>
        /// </summary>
        public static string GetXamlWithAbsolutePaths(FileInfo fileInfo, Stretch stretch, out Size? contentOriginalSize)
        {
            contentOriginalSize = null;

            string extension = fileInfo.Extension.ToUpperInvariant();
            if (extension == @".XAML" || extension == @".AXAML")
            {
                string xaml;
                Control? content;
                try
                {
                    xaml = File.ReadAllText(fileInfo.FullName);
                    content = Load(xaml) as Control;
                }
                catch (Exception ex)
                {
                    DsProject.LoggersSet.Logger.LogError(ex, @"Cannot read XAML file " + fileInfo.FullName);
                    content = null;
                    xaml = @"";
                }

                if (content is null)
                {
                    MessageBoxHelper.ShowError(Resources.XamlFileReadError + @": " + fileInfo.FullName);
                    return @"";
                }

                if (!Double.IsNaN(content.Width) && !Double.IsNaN(content.Height))
                    contentOriginalSize = new Size(content.Width, content.Height);

                xaml = AddXamlDesc(GetXamlWithoutDesc(xaml), new CaseInsensitiveOrderedDictionary<string?>
                {
                    { @"", fileInfo.Name }
                });
                return SetXamlContentStretch(xaml, stretch);
            }

            if (!ImageFileExtensions.Contains(extension))
            {
                MessageBoxHelper.ShowError(Resources.ImageFileReadError + @": " + fileInfo.FullName);
                return @"";
            }

            contentOriginalSize = GetImageSize(fileInfo.FullName, extension);
            if (contentOriginalSize is null)
            {
                MessageBoxHelper.ShowError(Resources.ImageFileReadError + @": " + fileInfo.FullName);
                return @"";
            }

            return AddXamlDesc(null, new CaseInsensitiveOrderedDictionary<string?>
            {
                { @"", Uri.EscapeDataString(fileInfo.FullName) },
                { @"Stretch", new Any(stretch).ValueAsString(false) }
            });
        }

        /// <summary>
        ///     The kinds of picture a shape can show, as the extensions of their files.
        /// </summary>
        public static readonly string[] ImageFileExtensions =
        {
            @".PNG", @".JPG", @".JPEG", @".BMP", @".GIF", @".SVG", @".ICO", @".TIF", @".TIFF", @".WEBP"
        };

        /// <summary>
        ///     What the content of a shape looks like, for the dialog that edits it: the content
        ///     itself, what to call it, and how it fills the shape.
        /// </summary>
        public static object? GetContentPreview(string xaml, out string contentDesc, out Stretch contentStretch)
        {
            if (String.IsNullOrWhiteSpace(xaml))
            {
                contentDesc = @"<null>";
                contentStretch = Stretch.None;
                return null;
            }

            if (String.IsNullOrWhiteSpace(GetXamlWithoutDesc(xaml)))
                return GetFileContentPreview(xaml, out contentDesc, out contentStretch);

            var desc = NameValueCollectionHelper.GetNameValueCollectionStringToDisplay(GetXamlDesc(xaml));

            try
            {
                var contentPreview = Load(xaml) as Control;

                if (contentPreview is null)
                {
                    contentDesc = @"<null>";
                    contentStretch = Stretch.None;
                    return null;
                }

                if (contentPreview is Image image)
                {
                    contentDesc = @"Image File" + (!String.IsNullOrWhiteSpace(desc) ? @": " + desc : @"");
                    contentStretch = image.Stretch;
                    return image;
                }

                // Anything else is shown over a chequerboard, so that what is transparent in it shows.
                var border = new Border
                {
                    Background = VisualEditors.PropertyGridTypeEditors.BrushAndNameControl.CheckerBrush,
                    Child = contentPreview
                };

                contentDesc = @"XAML" + (!String.IsNullOrWhiteSpace(desc) ? @": " + desc : @"");
                contentStretch = contentPreview is Viewbox viewbox ? viewbox.Stretch : Stretch.None;
                return border;
            }
            catch (Exception)
            {
                contentDesc = @"XAML with Error" + (!String.IsNullOrWhiteSpace(desc) ? @": " + desc : @"");
                contentStretch = Stretch.None;
                return null;
            }
        }

        public static object? GetContentPreviewSmall(string? xamlWithAbsolutePaths)
        {
            if (string.IsNullOrWhiteSpace(xamlWithAbsolutePaths)) 
                return "<null>";

            if (String.IsNullOrWhiteSpace(GetXamlWithoutDesc(xamlWithAbsolutePaths)))
                return @"Image File: " + GetFileContentDescToDisplay(GetXamlDesc(xamlWithAbsolutePaths!));

            var desc = NameValueCollectionHelper.GetNameValueCollectionStringToDisplay(GetXamlDesc(xamlWithAbsolutePaths));
            return "XAML" + (!string.IsNullOrWhiteSpace(desc) ? @": " + desc : "");

            //if (xamlWithAbsolutePaths!.Length >= 64 * 1024)
            //{
            //    var desc = NameValueCollectionHelper.GetNameValueCollectionStringToDisplay(GetXamlDesc(xamlWithAbsolutePaths));
            //    return "XAML" + (!string.IsNullOrWhiteSpace(desc) ? @": " + desc : "");
            //}

            //string contentDesc;
            //Stretch contentStretch;
            //var contentPreview = GetContentPreview(xamlWithAbsolutePaths, out contentDesc, out contentStretch);

            ////if (contentPreview is BrowserControl)
            ////{
            ////    return contentDesc;
            ////}

            //var image = contentPreview as Image;
            //if (image is not null)
            //{
            //    if (image.Source is not null && (image.Source.Width > 640 || image.Source.Height > 640)) return contentDesc;
            //    image.Stretch = Stretch.Uniform;
            //}

            //return contentPreview;
        }

        public static CaseInsensitiveOrderedDictionary<string?> GetXamlDesc(string xaml)
        {
            if (String.IsNullOrEmpty(xaml))
            {
                return new CaseInsensitiveOrderedDictionary<string?>();
            }
            if (xaml.StartsWith(XamlDescV2Begin))
            {
                string desc = @"";
                var i = xaml.IndexOf(XamlDescEnd);
                var xamlDescV2BeginLength = XamlDescV2Begin.Length;
                if (i > xamlDescV2BeginLength)
                    desc = xaml.Substring(xamlDescV2BeginLength, i - xamlDescV2BeginLength);
                return NameValueCollectionHelper.Parse(desc);
            }
            if (xaml.StartsWith(XamlDescBegin))
            {
                string desc = @"";
                var i = xaml.IndexOf(XamlDescEnd);
                var xamlDescBeginLength = XamlDescBegin.Length;
                if (i > xamlDescBeginLength)
                    desc = xaml.Substring(xamlDescBeginLength, i - xamlDescBeginLength);
                return new CaseInsensitiveOrderedDictionary<string?> { { @"", desc } };
            }
            if (xaml.StartsWith("<!--"))
            {
                string desc = @"";
                var i = xaml.IndexOf(XamlDescEnd);
                var xamlDescBeginLength = "<!--".Length;
                if (i > xamlDescBeginLength)
                    desc = xaml.Substring(xamlDescBeginLength, i - xamlDescBeginLength);
                var descParts = desc.Split(',');
                var result = new CaseInsensitiveOrderedDictionary<string?> { { @"", descParts[0] } };
                if (descParts.Length > 1)
                    result["Stretch"] = descParts[1];
                return result;
            }
            return new CaseInsensitiveOrderedDictionary<string?>();
        }

#if NET5_0_OR_GREATER
        [return: NotNullIfNotNull("xaml")]
#endif
        public static string? GetXamlWithoutDesc(string? xaml)
        {
            if (String.IsNullOrEmpty(xaml))
                return xaml;
            if (xaml!.StartsWith("<!--"))
            {
                var i = xaml.IndexOf(XamlDescEnd);
                if (i != -1)
                    return GetXamlWithoutDesc(xaml.Substring(i + XamlDescEnd.Length).Trim());
            }
            return xaml.Trim();
        }

        public static string AddXamlDesc(string? xamlWithNoDesc, IReadOnlyDictionary<string, string?> nameValueCollection)
        {
            if (nameValueCollection.Count == 0 ||
                    (nameValueCollection.Count == 1 && nameValueCollection.ContainsKey("") && String.IsNullOrEmpty(nameValueCollection[@""])))
                return xamlWithNoDesc ?? @"";
            return XamlDescV2Begin + NameValueCollectionHelper.GetNameValueCollectionString(nameValueCollection) + XamlDescEnd + xamlWithNoDesc;
        }

        //public static byte[]? CreatePreviewImageBytes(Control? frameworkElement, double previewWidth,
        //    double previewHeight)
        //{
        //    if (frameworkElement is null) return null;

        //    byte[] result;
        //    try
        //    {
        //        Window? w = null;
        //        if (!frameworkElement.IsLoaded)
        //        {
        //            w = new Window
        //            {
        //                AllowsTransparency = true,
        //                Background = Brushes.Transparent,
        //                WindowStyle = WindowStyle.None,
        //                Top = 0,
        //                Left = 0,
        //                Width = 1,
        //                Height = 1,
        //                ShowInTaskbar = false,
        //                ShowActivated = false
        //            };
        //            w.Content = frameworkElement;
        //            w.Show();
        //        }

        //        var actualWidth = frameworkElement.Bounds.Width;
        //        var actualHeight = frameworkElement.Bounds.Height;
        //        var scaleX = previewWidth / actualWidth;
        //        var scaleY = previewHeight / actualHeight;

        //        var renderTargetBitmap = new RenderTargetBitmap((int) previewWidth, (int) previewHeight, 96,
        //            96,
        //            PixelFormats.Pbgra32);

        //        var drawingVisual = new DrawingVisual();
        //        DrawingContext drawingContext = drawingVisual.RenderOpen();
        //        using (drawingContext)
        //        {
        //            drawingContext.PushTransform(new ScaleTransform(scaleX, scaleY));
        //            drawingContext.DrawRectangle(new VisualBrush(frameworkElement), null,
        //                new Rect(new Point(0, 0), new Point(actualWidth, actualHeight)));
        //        }

        //        renderTargetBitmap.Render(drawingVisual);

        //        using (var stream = new MemoryStream())
        //        {
        //            var encoder = new PngBitmapEncoder();
        //            encoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
        //            encoder.Save(stream);
        //            result = stream.ToArray();
        //        }

        //        if (w is not null) w.Close();
        //    }
        //    catch (Exception ex)
        //    {
        //        DsProject.LoggersSet.Logger.LogError(ex, "Cannot create preview image");
        //        return null;
        //    }

        //    return result;
        //}

        /// <summary>
        ///     Writes the content of a shape back out: the picture it came from when it is a picture,
        ///     and otherwise the XAML itself.
        ///     <para>
        ///         Ported from the WPF editor; the dialogs are awaited, which is also what lets this
        ///         work in the browser.
        ///     </para>
        /// </summary>
        public static async Task SaveToXamlOrImageFileAsync(string xaml)
        {
            try
            {
                var image = Load(xaml) as Image;
                var bitmap = image?.Source as Bitmap;

                if (bitmap is not null)
                {
                    IStorageFile? pictureFile = await FileDialogHelper.SaveFileAsync(
                        Resources.SaveOriginalContentToFileButtonText, null,
                        FileDialogHelper.AllFilesFileType);
                    if (pictureFile is null) return;

                    var picturePath = pictureFile.TryGetLocalPath();
                    if (String.IsNullOrEmpty(picturePath)) return;

                    try
                    {
                        bitmap.Save(picturePath);
                    }
                    catch (Exception ex)
                    {
                        DsProject.LoggersSet.Logger.LogError(ex, Resources.CannotSaveFileMessage);
                        MessageBoxHelper.ShowError(Resources.CannotSaveFileMessage + @" " +
                                                   Resources.SeeErrorLogForDetails);
                    }

                    return;
                }
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"");
            }

            var desc = GetXamlDesc(xaml).TryGetValue(@"");

            IStorageFile? xamlFile = await FileDialogHelper.SaveFileAsync(
                Resources.SaveOriginalContentToFileButtonText,
                desc is not null && desc.EndsWith(@".axaml") ? desc : null,
                new FilePickerFileType(@"XAML files") { Patterns = new[] { @"*.axaml" } });
            if (xamlFile is null) return;

            var xamlPath = xamlFile.TryGetLocalPath();
            if (String.IsNullOrEmpty(xamlPath)) return;

            try
            {
                using (var textWriter = new StreamWriter(File.Create(xamlPath), Encoding.UTF8))
                {
                    textWriter.Write(xaml);
                }
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"");
            }
        }

        /// <summary>
        ///     Draws the content of a shape into a picture file. A content that does not say how big it
        ///     is is asked about.
        /// </summary>
        public static async Task SaveAsPngFileAsync(string xaml)
        {
            IStorageFile? file = await FileDialogHelper.SaveFileAsync(
                Resources.SaveAsPngFileButtonText, null,
                new FilePickerFileType(@"PNG files") { Patterns = new[] { @"*.png" } });
            if (file is null) return;

            var path = file.TryGetLocalPath();
            if (String.IsNullOrEmpty(path)) return;

            var content = Load(xaml) as Control;
            var width = Double.NaN;
            var height = Double.NaN;

            if (content is Viewbox viewBox && viewBox.Child is Control child)
            {
                width = child.Width;
                height = child.Height;
            }

            if (Double.IsNaN(width) || Double.IsNaN(height))
            {
                string? widthHeight = await InputBoxHelper.ShowAsync(
                    Resources.SaveAsImageFileInputImageDimensions, @"", @"1024,768");
                if (String.IsNullOrWhiteSpace(widthHeight)) return;

                string[] widthHeightArray = widthHeight.Split(',');
                if (widthHeightArray.Length != 2) return;
                if (!Double.TryParse(widthHeightArray[0], NumberStyles.Any, CultureInfo.InvariantCulture,
                        out width)) return;
                if (width < 1 || width > 65534) return;
                if (!Double.TryParse(widthHeightArray[1], NumberStyles.Any, CultureInfo.InvariantCulture,
                        out height)) return;
                if (height < 1 || height > 65534) return;
            }

            byte[]? bytes = PreviewImageHelper.CreatePreviewImageBytes(content, width, height);
            if (bytes is null) return;

            try
            {
                using (FileStream fileStream = File.Create(path))
                {
                    fileStream.Write(bytes, 0, bytes.Length);
                }
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"");
            }
        }

        //public static void SaveAsEmfFile(string xaml)
        //{
        //    var dialog = new SaveFileDialog
        //    {
        //        Filter = @"EMF files (*.emf)|*.emf"
        //    };
        //    if (dialog.ShowDialog() != true)
        //        return;
        //    var fileInfo = new FileInfo(dialog.FileName);

        //    var content = Load(xaml) as UIElement;
        //    var viewBox = content as Viewbox;
        //    if (viewBox is not null) content = viewBox.Child;

        //    try
        //    {
        //        var drawing = Xaml2Emf.GetDrawingFromObj(content);
        //        if (drawing is null)
        //        {
        //            DsProject.LoggersSet.Logger.LogError("Error: Unable to create Drawing from Xaml");
        //            return;
        //        }

        //        Xaml2Emf.CreateEmf(fileInfo.FullName, drawing);
        //    }
        //    catch (Exception ex)
        //    {
        //        DsProject.LoggersSet.Logger.LogError(ex, @"");
        //    }
        //}

        public static bool IsEmptyObject(object obj)
        {
            if (obj is null) return true;

            return UIDispatcherInvoke(() =>
            {
                var underlyingPanel = obj as Panel;
                if (underlyingPanel is not null && underlyingPanel.Background is null &&
                    underlyingPanel.Children.Count == 0) return true;

                var underlyingDecorator = obj as Decorator;
                if (underlyingDecorator is not null && underlyingDecorator.Child is null) return true;

                return false;
            });
        }

        /// <summary>
        ///     Preconditions: xaml must have an absolute paths.
        /// </summary>
        /// <param name="xaml"></param>
        /// <returns></returns>
        public static string UpdateXamlWithAbsolutePathsVersion(string xaml)
        {
            try
            {
                var xamlDesc = GetXamlDesc(xaml);
                var xamlWithoutDesc = GetXamlWithoutDesc(xaml) ?? @"";

                if (string.IsNullOrWhiteSpace(xamlWithoutDesc) || !xamlWithoutDesc.StartsWith(@"<"))
                {
                    return AddXamlDesc(xamlWithoutDesc, xamlDesc);
                }
                else
                {
                    return xaml;

                    //var content = Load(xamlWithoutDesc) as UIElement;

                    //if (content is null)
                    //    return @"";

                    //if (content is Image image)
                    //{
                    //    var bitmapImage = image.Source as BitmapImage;
                    //    if (bitmapImage is not null)
                    //    {
                    //        string? imagePath = bitmapImage!.UriSource?.LocalPath;
                    //        if (imagePath is not null)
                    //        {
                    //            xamlDesc[@""] = Path.GetFileName(imagePath);
                    //            xamlDesc[@"Stretch"] = new Any(image.Stretch).ValueAsString(false);
                    //        }
                    //        return AddXamlDesc(null, xamlDesc);
                    //    }

                    //    var animatedSource = ImageBehavior.GetAnimatedSource(image) as BitmapFrame;
                    //    if (animatedSource is not null)
                    //    {
                    //        string? imagePath = (animatedSource.Decoder.GetType().GetField("_uri", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(animatedSource.Decoder) as Uri)?.LocalPath;
                    //        if (imagePath is not null)
                    //        {
                    //            xamlDesc[@""] = Path.GetFileName(imagePath);
                    //            xamlDesc[@"Stretch"] = new Any(image.Stretch).ValueAsString(false);
                    //        }
                    //        return AddXamlDesc(null, xamlDesc);
                    //    }

                    //    xamlDesc[@"Stretch"] = new Any(image.Stretch).ValueAsString(false);
                    //    return AddXamlDesc(xamlWithoutDesc, xamlDesc);
                    //}
                    //if (content is SvgViewbox svgViewbox)
                    //{
                    //    string? imagePath = svgViewbox.Source?.LocalPath;
                    //    if (imagePath is not null)
                    //    {
                    //        xamlDesc[@""] = Path.GetFileName(imagePath);
                    //        xamlDesc[@"Stretch"] = new Any(svgViewbox.Stretch).ValueAsString(false);
                    //    }
                    //    return AddXamlDesc(null, xamlDesc);
                    //}
                    ////if (contentPreview is BrowserControl)
                    ////{
                    ////    contentDesc = "HTML" + (!String.IsNullOrWhiteSpace(desc) ? @": " + desc : "");
                    ////    contentStretch = ((BrowserControl) contentPreview).Stretch;
                    ////    return contentPreview;
                    ////}                

                    //if (content is Viewbox viewbox)
                    //{
                    //    xamlDesc[@""] = @"XAML";
                    //    xamlDesc[@"Stretch"] = new Any(viewbox.Stretch).ValueAsString(false);

                    //    return AddXamlDesc(xamlWithoutDesc, xamlDesc);
                    //}

                    //xamlDesc[@""] = @"XAML";
                    //xamlDesc[@"Stretch"] = new Any(Stretch.None).ValueAsString(false);
                    //return AddXamlDesc(xamlWithoutDesc, xamlDesc);
                }
            }
            catch (Exception)
            {
            }

            return xaml;
        }

        /// <summary>
        ///     Preconditions: xaml must have an relative paths.
        /// </summary>
        /// <param name="xaml"></param>
        /// <returns></returns>
        public static string UpdateXamlWithRelativePathsVersion(string xaml)
        {
            try
            {
                var xamlDesc = GetXamlDesc(xaml);
                var xamlWithoutDesc = GetXamlWithoutDesc(xaml) ?? @"";

                if (string.IsNullOrWhiteSpace(xamlWithoutDesc) || !xamlWithoutDesc.StartsWith(@"<"))
                {
                    return AddXamlDesc(xamlWithoutDesc, xamlDesc);
                }
                else
                {
                    var defaultValue = xamlDesc.TryGetValue(@"");
                    if (!String.IsNullOrEmpty(defaultValue))
                    {
                        string path = Uri.UnescapeDataString(defaultValue);
                        var extensionLower = Path.GetExtension(path).ToLower();
                        if (!String.IsNullOrEmpty(extensionLower) && extensionLower != @".xaml")
                            return AddXamlDesc(null, xamlDesc);
                    }

                    return AddXamlDesc(xamlWithoutDesc, xamlDesc);
                }
            }
            catch (Exception)
            {
            }

            return xaml;
        }

        #endregion

        #region internal functions

        internal static bool CheckXamlForDsShapeExtraction(string? xaml)
        {
            if (string.IsNullOrWhiteSpace(xaml)) return false;
            xaml = GetXamlWithoutDesc(xaml)!.TrimStart();
            if (xaml.StartsWith("<Image")) return false;
            return true;
        }

        #endregion

        #region private functions

        /// <summary>
        ///     Makes the object the XAML describes, compiling the XAML only the first time it is met.
        ///     <para>
        ///         Avalonia compiles XAML loaded at run time into IL, in a dynamic assembly of its own
        ///         each time, which takes long and is never given back. The pages have many shapes with
        ///         the same content (the buttons of one complex shape on every page, say), so compiling
        ///         it anew for each of them made every jump to a page take seconds, and longer with
        ///         every jump. So the XAML is compiled once as the content of a data template, and the
        ///         template then builds a new instance of the content for each shape. A theme or a style
        ///         (the look of the buttons of the project, say) is shared as it is. Anything else that a
        ///         template cannot build is parsed each time, as before.
        ///     </para>
        /// </summary>
        /// <param name="xaml">The XAML as stored.</param>
        /// <param name="prepare">Whether it is still to go through <see cref="PrepareObsoleteXaml"/>.</param>
        private static object? ParseCached(string xaml, bool prepare)
        {
            Func<object?>? factory;
            lock (ParsedXamlFactories)
                ParsedXamlFactories.TryGetValue(xaml, out factory);
            if (factory is not null)
                return factory();

            string? preparedXaml;
            try
            {
                preparedXaml = prepare ? PrepareObsoleteXaml(xaml) : xaml;
            }
            catch (System.Xml.XmlException ex)
            {
                // Not XML: said once, with the beginning of the text to find it by, and then taken
                // for nothing wherever it is met again.
                DsProject.LoggersSet.Logger.LogError(ex, @"XAML that is not XML: " +
                    (xaml.Length > 200 ? xaml.Substring(0, 200) + @"..." : xaml));
                preparedXaml = null;
            }
            if (string.IsNullOrWhiteSpace(preparedXaml))
            {
                factory = () => null;
            }
            else
            {
                Avalonia.Controls.Templates.IDataTemplate? template = null;
                try
                {
                    XDocument doc = XDocument.Parse(preparedXaml);
                    XElement? root = doc.Root;
                    if (root is not null && !IsKnownNonControlElement(root))
                    {
                        // Avalonia takes the declarations of the namespaces only on the root
                        // element, so those of the content go up to the template.
                        XNamespace avaloniaNamespace = @"https://github.com/avaloniaui";
                        var namespaceDeclarations = root.Attributes().Where(a => a.IsNamespaceDeclaration).ToList();
                        foreach (XAttribute declaration in namespaceDeclarations)
                            declaration.Remove();
                        var templateElement = new XElement(avaloniaNamespace + @"DataTemplate");
                        foreach (XAttribute declaration in namespaceDeclarations)
                            templateElement.Add(new XAttribute(declaration));
                        if (!namespaceDeclarations.Any(d => d.Name == XNamespace.Xmlns + @"x"))
                            templateElement.Add(new XAttribute(XNamespace.Xmlns + @"x", @"http://schemas.microsoft.com/winfx/2006/xaml"));
                        if (!namespaceDeclarations.Any(d => d.Name.LocalName == @"xmlns" && d.Name.Namespace == XNamespace.None))
                            templateElement.Add(new XAttribute(@"xmlns", avaloniaNamespace.NamespaceName));
                        templateElement.Add(root);
                        template = AvaloniaRuntimeXamlLoader.Parse(
                            templateElement.ToString(SaveOptions.DisableFormatting)) as Avalonia.Controls.Templates.IDataTemplate;
                    }
                }
                catch (Exception)
                {
                    // Not something a template can hold; it is parsed each time below.
                }

                Control? first = null;
                if (template is not null)
                    try
                    {
                        first = template.Build(null);
                    }
                    catch (Exception)
                    {
                        first = null;
                    }

                if (first is not null)
                {
                    lock (ParsedXamlFactories)
                        ParsedXamlFactories[xaml] = () => template!.Build(null);
                    return first;
                }

                // A theme or a style is made to be shared by all the controls it is set to, so the one
                // instance does for all of them.
                object? parsed = AvaloniaRuntimeXamlLoader.Parse(preparedXaml);
                if (parsed is Avalonia.Styling.ControlTheme || parsed is Avalonia.Styling.Style)
                {
                    lock (ParsedXamlFactories)
                        ParsedXamlFactories[xaml] = () => parsed;
                    return parsed;
                }

                factory = () => AvaloniaRuntimeXamlLoader.Parse(preparedXaml);
                lock (ParsedXamlFactories)
                    ParsedXamlFactories[xaml] = factory;
                return parsed;
            }

            lock (ParsedXamlFactories)
                ParsedXamlFactories[xaml] = factory;
            return factory();
        }

        private static readonly Dictionary<string, Func<object?>> ParsedXamlFactories = new();

        /// <summary>
        ///     Whether the element is one of Avalonia's that is not a control (a theme, a style, a brush,
        ///     a geometry...), which a data template cannot build. Trying would only throw and catch
        ///     an exception, which the debugger shows each time. Elements of other namespaces are
        ///     not known here and are tried.
        /// </summary>
        private static bool IsKnownNonControlElement(XElement element)
        {
            if (element.Name.NamespaceName != @"https://github.com/avaloniaui")
                return false;

            Type? type = FindAvaloniaType(element.Name.LocalName);
            return type is not null && !typeof(Control).IsAssignableFrom(type);
        }

        private static Type? FindAvaloniaType(string name)
        {
            lock (AvaloniaTypesByName)
            {
                if (AvaloniaTypesByName.Count == 0)
                    foreach (System.Reflection.Assembly assembly in new[]
                             {
                                 typeof(Control).Assembly, typeof(AvaloniaObject).Assembly,
                                 typeof(Avalonia.Styling.ControlTheme).Assembly, typeof(IBrush).Assembly
                             }.Distinct())
                    foreach (Type t in assembly.GetExportedTypes())
                        if (t.Namespace is not null && t.Namespace.StartsWith(@"Avalonia") && !t.IsNested)
                            AvaloniaTypesByName.TryAdd(t.Name, t);

                return AvaloniaTypesByName.TryGetValue(name, out Type? type) ? type : null;
            }
        }

        private static readonly Dictionary<string, Type> AvaloniaTypesByName = new();

        private static T? UIDispatcherInvoke<T>(Func<T> func)
        {
            if (OperatingSystem.IsBrowser())
                return func();
            else
                return Dispatcher.UIThread.Invoke(func);
        }

        private static void UIDispatcherInvoke(Action action)
        {
            if (OperatingSystem.IsBrowser())
                action();
            else
                Dispatcher.UIThread.Invoke(action);
        }

        private static bool IsRelativePath(string? defaultValue)
        {
            if (String.IsNullOrEmpty(defaultValue))
                return true;

            return !defaultValue.Contains(Path.DirectorySeparatorChar);
        }

        private static string GetDestinationFileNameAndCopyFile(string sourceFileFullName,
            string? filesDirectoryFullName, ref Dictionary<byte[], string>? filesStoreInfo)
        {
            if (filesDirectoryFullName is null ||
                    FileSystemHelper.Compare(Path.GetDirectoryName(sourceFileFullName), filesDirectoryFullName)) 
                return Path.GetFileName(sourceFileFullName);

            if (!DsProject.Instance.IsReadOnly && DsProject.Instance.Mode != DsProject.DsProjectModeEnum.BrowserPlayMode)
            {
                var sourceFileInfo = new FileInfo(sourceFileFullName);
                var destinationFileInfo = new FileInfo(Path.Combine(filesDirectoryFullName, Path.GetFileName(sourceFileFullName)));
                DirectoryInfo filesDirectoryInfo = new(filesDirectoryFullName);

                try
                {
                    if (!filesDirectoryInfo.Exists)
                    {
                        filesStoreInfo = null;
                        filesDirectoryInfo.Create();
                        sourceFileInfo.CopyTo(destinationFileInfo.FullName, false);
                        return destinationFileInfo.Name;
                    }

                    byte[]? sourceFileHash = null;
                    using (HashAlgorithm hashAlgorithm = SHA256.Create())
                    {
                        if (filesStoreInfo is null)
                        {
                            filesStoreInfo = new Dictionary<byte[], string>(BytesArrayEqualityComparer.Instance);
                            foreach (FileInfo fi in filesDirectoryInfo.GetFiles())
                                using (FileStream stream = File.OpenRead(fi.FullName))
                                {
                                    filesStoreInfo[hashAlgorithm.ComputeHash(stream)] = fi.FullName;
                                }
                        }

                        using (FileStream stream = File.OpenRead(sourceFileInfo.FullName))
                        {
                            sourceFileHash = hashAlgorithm.ComputeHash(stream);
                        }
                    }
                    
                    if (filesStoreInfo.TryGetValue(sourceFileHash, out string? existingFileFullName)) 
                        return Path.GetFileName(existingFileFullName);
                    for (var fileIndex = 2; ; fileIndex += 1)
                    {
                        if (!destinationFileInfo.Exists)
                        {
                            sourceFileInfo.CopyTo(destinationFileInfo.FullName, false);
                            filesStoreInfo[sourceFileHash] = destinationFileInfo.FullName;
                            return destinationFileInfo.Name;
                        }

                        destinationFileInfo =
                            new FileInfo(Path.Combine(filesDirectoryInfo.FullName,
                                         Path.GetFileNameWithoutExtension(sourceFileInfo.Name) +
                                         @"." +
                                         fileIndex + sourceFileInfo.Extension));
                    }
                }
                catch (Exception ex)
                {
                    DsProject.LoggersSet.Logger.LogError(ex, @"Copy content file to local drawing directory error: ");
                }

                return destinationFileInfo.Name;
            }            
            else
            {
                return @"";
            }
        }
        
        private static readonly string[] SizeAttributeNames =
        {
            @"Width", @"Height", @"MinWidth", @"MinHeight", @"MaxWidth", @"MaxHeight"
        };

        private static string? PrepareObsoleteXaml(string? xaml)
        {
            if (string.IsNullOrEmpty(xaml))
                return null;

            // A WPF Style, kept by the drawings of the WPF editor in the Custom styles of their shapes:
            // the plain ones become ControlThemes, the others are left out as before.
            if (xaml.StartsWith("<Style "))
                return WpfStyleConverter.TryConvert(xaml);

            xaml = xaml.Replace("xmlns=\"http://schemas.microsoft.com/" + "winfx/2006/xaml/presentation\"", "xmlns=\"https://github.com/avaloniaui\""); // Splitted because of replace issues in VS Editor

            // The drawings the WPF editor exported name the list they keep their shapes in, and that
            // list lives in another assembly on .NET than it did on the framework.
            xaml = xaml.Replace("assembly=mscorlib", "assembly=System.Private.CoreLib");

            //if (xaml.Contains("<SolidColorBrush") || 
            //    xaml.Contains("<LinearGradientBrush") || 
            //    xaml.Contains("<RadialGradientBrush") ||
            //    xaml.Contains("<ConicGradientBrush") ||
            //    xaml.Contains("LineCap")) // Not full list
            {
                XDocument doc = XDocument.Parse(xaml);
                XNamespace ns = "https://github.com/avaloniaui";

                foreach (var brush in doc.Descendants(ns + "SolidColorBrush"))
                {
                    if (!String.IsNullOrEmpty(brush.Value))
                    {
                        brush.SetAttributeValue("Color", brush.Value);
                        brush.Value = string.Empty; // Убираем текстовое содержимое
                    }
                }

                // WPF wrote the matrix as the content of the element, because Matrix is the content
                // property of its MatrixTransform. Avalonia has no content property there, so the text
                // is moved into the attribute.
                foreach (var matrixTransform in doc.Descendants(ns + "MatrixTransform"))
                {
                    if (!String.IsNullOrWhiteSpace(matrixTransform.Value) &&
                        matrixTransform.Attribute("Matrix") is null)
                    {
                        matrixTransform.SetAttributeValue("Matrix", matrixTransform.Value.Trim());
                        matrixTransform.Value = string.Empty;
                    }
                }

                foreach (var brush in doc.Descendants(ns + "LinearGradientBrush"))
                {
                    ConvertToPercentage(brush, "StartPoint");
                    ConvertToPercentage(brush, "EndPoint");

                    Vector2 startPoint = ParsePoint(brush.Attribute("StartPoint")?.Value ?? @"");
                    Vector2 endPoint = ParsePoint(brush.Attribute("EndPoint")?.Value ?? @"");

                    foreach (var transform in brush.Descendants(ns + "SkewTransform").Concat(brush.Descendants(ns + "RotateTransform")))
                    {
                        string type = transform.Name.LocalName;
                        float centerX = float.Parse(transform.Attribute("CenterX")?.Value ?? @"", CultureInfo.InvariantCulture);
                        float centerY = float.Parse(transform.Attribute("CenterY")?.Value ?? @"", CultureInfo.InvariantCulture);

                        if (type == "SkewTransform")
                        {
                            float angleX = float.Parse(transform.Attribute("AngleX")?.Value ?? @"", CultureInfo.InvariantCulture);
                            startPoint = ApplySkew(startPoint, angleX, centerX, centerY);
                            endPoint = ApplySkew(endPoint, angleX, centerX, centerY);
                        }
                        else if (type == "RotateTransform")
                        {
                            float angle = float.Parse(transform.Attribute("Angle")?.Value ?? @"", CultureInfo.InvariantCulture);
                            startPoint = ApplyRotation(startPoint, angle, centerX, centerY);
                            endPoint = ApplyRotation(endPoint, angle, centerX, centerY);
                        }
                    }

                    brush.SetAttributeValue("StartPoint", FormatPoint(startPoint));
                    brush.SetAttributeValue("EndPoint", FormatPoint(endPoint));
                    brush.Descendants(ns + "LinearGradientBrush.RelativeTransform").Remove();
                }

                foreach (var brush in doc.Descendants(ns + "RadialGradientBrush"))
                {
                    ConvertToPercentage(brush, "Center");
                    ConvertToPercentage(brush, "GradientOrigin");                    

                    brush.Descendants(ns + "RadialGradientBrush.RelativeTransform").Remove();
                }

                //foreach (var brush in doc.Descendants(ns + "RadialGradientBrush"))
                //{
                //    ConvertToPercentage(brush, "Center");
                //    ConvertToPercentage(brush, "GradientOrigin");

                //    XAttribute? attr = brush.Attribute("RadiusX");
                //    if (attr != null)
                //    {
                //        brush.SetAttributeValue("Radius", attr.Value);
                //        brush.SetAttributeValue("RadiusX", null);
                //        brush.SetAttributeValue("RadiusY", null);
                //    }

                //    brush.Descendants(ns + "RadialGradientBrush.RelativeTransform").Remove();
                //}

                foreach (var element in doc.Descendants())
                {
                    // WPF read Auto as "no size given"; Avalonia parses these attributes as plain
                    // numbers and fails on the word, so it is dropped - a missing attribute means the
                    // same thing there.
                    foreach (string sizeAttributeName in SizeAttributeNames)
                    {
                        XAttribute? sizeAttribute = element.Attribute(sizeAttributeName);
                        if (sizeAttribute is not null &&
                            String.Equals(sizeAttribute.Value.Trim(), @"Auto", StringComparison.OrdinalIgnoreCase))
                            sizeAttribute.Remove();
                    }

                    // Переименовываем атрибут StrokeStartLineCap в StrokeLineCap
                    var strokeStartLineCapAttr = element.Attribute("StrokeStartLineCap");
                    if (strokeStartLineCapAttr != null)
                    {
                        // Создаем новый атрибут с нужным именем и значением
                        element.SetAttributeValue("StrokeLineCap", strokeStartLineCapAttr.Value);
                        // Удаляем старый атрибут
                        strokeStartLineCapAttr.Remove();
                    }

                    // Переименовываем атрибут StrokeLineJoin в StrokeJoin
                    var strokeLineJoinAttr = element.Attribute("StrokeLineJoin");
                    if (strokeLineJoinAttr != null)
                    {
                        // Создаем новый атрибут с нужным именем и значением
                        element.SetAttributeValue("StrokeJoin", strokeLineJoinAttr.Value);
                        // Удаляем старый атрибут
                        strokeLineJoinAttr.Remove();
                    }

                    // Удаляем атрибут StrokeEndLineCap
                    var strokeEndLineCapAttr = element.Attribute("StrokeEndLineCap");
                    if (strokeEndLineCapAttr != null)
                    {
                        strokeEndLineCapAttr.Remove();
                    }

                    // WPF's TileBrush (DrawingBrush, ImageBrush, VisualBrush) described the tile
                    // with Viewport/Viewbox plus separate ViewportUnits/ViewboxUnits attributes.
                    // Avalonia has DestinationRect/SourceRect instead, and carries the unit in the
                    // value itself.
                    ConvertTileBrushRect(element, "Viewport", "ViewportUnits", "DestinationRect");
                    ConvertTileBrushRect(element, "Viewbox", "ViewboxUnits", "SourceRect");
                }

                xaml = doc.ToString(SaveOptions.DisableFormatting) ;
            }

            return xaml;
        }

        /// <summary>
        ///     WPF: Viewport/Viewbox, sized by ViewportUnits/ViewboxUnits, which default to
        ///     RelativeToBoundingBox.
        ///     Avalonia: DestinationRect/SourceRect, whose unit is part of the value - a plain
        ///     "x,y,w,h" is absolute, "x%,y%,w%,h%" is relative to the bounding box.
        /// </summary>
        private static void ConvertTileBrushRect(XElement element, string rectAttributeName,
            string unitsAttributeName, string newAttributeName)
        {
            XAttribute? rectAttr = element.Attribute(rectAttributeName);
            XAttribute? unitsAttr = element.Attribute(unitsAttributeName);

            if (rectAttr is null)
            {
                // Avalonia has no such property, so it cannot be left behind on its own.
                unitsAttr?.Remove();
                return;
            }

            string[] parts = rectAttr.Value.Split(',');
            if (parts.Length == 4)
            {
                var values = new double[4];
                bool parsed = true;
                for (int i = 0; i < 4; i += 1)
                    if (!double.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture,
                            out values[i]))
                        parsed = false;

                if (parsed)
                {
                    bool isAbsolute = StringHelper.CompareIgnoreCase(unitsAttr?.Value, @"Absolute");

                    element.SetAttributeValue(newAttributeName, String.Join(@",", values.Select(v =>
                        isAbsolute
                            ? v.ToString(CultureInfo.InvariantCulture)
                            : (v * 100).ToString(CultureInfo.InvariantCulture) + @"%")));
                }
            }

            rectAttr.Remove();
            unitsAttr?.Remove();
        }

        private static void ConvertToPercentage(XElement element, string attributeName)
        {
            XAttribute? attr = element.Attribute(attributeName);
            if (attr != null)
            {
                string[] parts = attr.Value.Split(',');
                if (parts.Length == 2 &&
                    double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) &&
                    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                {
                    string newValue = $"{x * 100}%,{y * 100}%";
                    attr.Value = newValue;
                }
            }
        }

        private static Vector2 ParsePoint(string value)
        {
            var parts = value.Split(',').Select(p => float.Parse(p.TrimEnd('%'), CultureInfo.InvariantCulture) / 100f).ToArray();
            return new Vector2(parts[0], parts[1]);
        }

        private static string FormatPoint(Vector2 point) => $"{point.X * 100}%,{point.Y * 100}%";

        private static Vector2 ApplySkew(Vector2 point, float angleX, float centerX, float centerY)
        {
            float skewRad = angleX * (float)(Math.PI / 180);
            float offsetX = (point.Y - centerY) * (float)Math.Tan(skewRad);
            return new Vector2(point.X + offsetX, point.Y);
        }

        private static Vector2 ApplyRotation(Vector2 point, float angle, float centerX, float centerY)
        {
            float rad = angle * (float)(Math.PI / 180);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);

            float x = point.X - centerX;
            float y = point.Y - centerY;

            return new Vector2(
                centerX + (x * cos - y * sin),
                centerY + (x * sin + y * cos)
            );
        }        

        /// <summary>
        ///     The control that shows a picture read from a stream, which it disposes of: an animation
        ///     for a GIF, a drawing for an SVG, a bitmap for anything else. Null when it cannot be read.
        /// </summary>
        private static Control? LoadFileContent(Stream stream, string extension, Stretch stretch)
        {
            try
            {
                switch (extension.ToUpperInvariant())
                {
                    case ".GIF":
                    {
                        // Not Avalonia.Labs.Gif: that one animates through the compositor, and a
                        // rendering into a bitmap never sees it - the panorama draws its whole
                        // page into one.
                        var image = new AnimatedImage
                        {
                            Stretch = stretch,
                            Source = stream
                        };
                        return image;
                    }
                    case ".SVG":
                    {
                        var svgSource = SvgSource.LoadFromStream(stream);
                        stream.Dispose();
                        return new Image
                        {
                            Source = new Avalonia.Svg.Skia.SvgImage { Source = svgSource },
                            Stretch = stretch
                        };
                    }
                    default:
                    {
                        var bitmap = new Bitmap(stream);
                        stream.Dispose();
                        return new Image
                        {
                            Source = bitmap,
                            Stretch = stretch
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                stream.Dispose();
                DsProject.LoggersSet.Logger.LogError(ex, @"");
                return null;
            }
        }

        private static Stretch GetDescStretch(CaseInsensitiveOrderedDictionary<string?> xamlDesc)
        {
            if (xamlDesc.TryGetValue(@"Stretch", out string? stretchString) && !String.IsNullOrEmpty(stretchString))
                return new Any(stretchString).ValueAs<Stretch>(false);
            return Stretch.Fill;
        }

        /// <summary>
        ///     The preview of a picture the content names by its file, as the content editor shows it.
        ///     The file is read from where it is, so a picture just chosen shows before it is saved.
        /// </summary>
        private static object? GetFileContentPreview(string xaml, out string contentDesc, out Stretch contentStretch)
        {
            CaseInsensitiveOrderedDictionary<string?> xamlDesc = GetXamlDesc(xaml);
            contentStretch = GetDescStretch(xamlDesc);
            contentDesc = @"Image File: " + GetFileContentDescToDisplay(xamlDesc);

            string? defaultValue = xamlDesc.TryGetValue(@"");
            if (String.IsNullOrWhiteSpace(defaultValue))
            {
                contentDesc = @"<null>";
                contentStretch = Stretch.None;
                return null;
            }

            string path = Uri.UnescapeDataString(defaultValue);
            if (!File.Exists(path)) return null;

            Stretch stretch = contentStretch;
            return UIDispatcherInvoke<object?>(() =>
                LoadFileContent(File.OpenRead(path), Path.GetExtension(path), stretch));
        }

        /// <summary>
        ///     What names a picture to the author: the name of its file and how it fills the shape.
        /// </summary>
        private static string GetFileContentDescToDisplay(CaseInsensitiveOrderedDictionary<string?> xamlDesc)
        {
            var toDisplay = new CaseInsensitiveOrderedDictionary<string?>();
            foreach (var kvp in xamlDesc)
                toDisplay[kvp.Key] = kvp.Key == @"" && !String.IsNullOrEmpty(kvp.Value)
                    ? Path.GetFileName(Uri.UnescapeDataString(kvp.Value))
                    : kvp.Value;
            return NameValueCollectionHelper.GetNameValueCollectionStringToDisplay(toDisplay);
        }

        /// <summary>
        ///     How big a picture is in itself, or null when its file cannot be read as one.
        /// </summary>
        private static Size? GetImageSize(string fileFullName, string extension)
        {
            try
            {
                if (extension == @".SVG")
                {
                    var svgSource = SvgSource.Load(fileFullName);
                    var picture = svgSource.Picture;
                    if (picture is null) return null;
                    return new Size(picture.CullRect.Width, picture.CullRect.Height);
                }

                using var bitmap = new Bitmap(fileFullName);
                return bitmap.Size;
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"Cannot read image file " + fileFullName);
                return null;
            }
        }

        private static string GetFileUriStringWithAbsolutePath(string fileFullName)
        {
            if (fileFullName.StartsWith("pack:")) return fileFullName;
            return @"file:///" + Uri.EscapeDataString(fileFullName);
        }

        private static string GetFileUriStringWithRelativePath(string fileRelativePath)
        {
            return @"file:./" + Uri.EscapeDataString(fileRelativePath);
        }

        private static FileInfo GetDestinationFileInfoAndCopyFile(FileInfo sourceFileInfo,
            DirectoryInfo filesStoreDirectoryInfo, ref Dictionary<byte[], FileInfo>? filesStoreInfo)
        {
            if (filesStoreDirectoryInfo is null ||
                FileSystemHelper.Compare(sourceFileInfo.Directory?.FullName, filesStoreDirectoryInfo?.FullName)) return sourceFileInfo;

            var destinationFileInfo = new FileInfo(Path.Combine(filesStoreDirectoryInfo!.FullName, sourceFileInfo.Name));
            try
            {
                if (!filesStoreDirectoryInfo.Exists)
                {
                    filesStoreInfo = null;
                    filesStoreDirectoryInfo.Create();
                    sourceFileInfo.CopyTo(destinationFileInfo.FullName, false);
                    return destinationFileInfo;
                }

                byte[]? sourceFileHash = null;
                using (HashAlgorithm hashAlgorithm = SHA256.Create())
                {
                    if (filesStoreInfo is null)
                    {
                        filesStoreInfo = new Dictionary<byte[], FileInfo>(BytesArrayEqualityComparer.Instance);
                        foreach (FileInfo fi in filesStoreDirectoryInfo.GetFiles())
                            using (FileStream stream = File.OpenRead(fi.FullName))
                            {
                                filesStoreInfo[hashAlgorithm.ComputeHash(stream)] = fi;
                            }
                    }

                    using (FileStream stream = File.OpenRead(sourceFileInfo.FullName))
                    {
                        sourceFileHash = hashAlgorithm.ComputeHash(stream);
                    }
                }

                FileInfo? existingFileInfo;
                if (filesStoreInfo.TryGetValue(sourceFileHash, out existingFileInfo)) return existingFileInfo;
                for (var fileIndex = 2; ; fileIndex += 1)
                {
                    if (!destinationFileInfo.Exists)
                    {
                        sourceFileInfo.CopyTo(destinationFileInfo.FullName, false);
                        filesStoreInfo[sourceFileHash] = destinationFileInfo;
                        return destinationFileInfo;
                    }

                    destinationFileInfo =
                        new FileInfo(filesStoreDirectoryInfo.FullName + @"\" +
                                     Path.GetFileNameWithoutExtension(sourceFileInfo.Name) +
                                     @"." +
                                     fileIndex + sourceFileInfo.Extension);
                }
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet.Logger.LogError(ex, @"Copy content file to local drawing directory error: ");
            }

            return destinationFileInfo;
        }

        //private static string GetXamlWithAbsolutePathsFromXamlFile(List<FileInfo> fileInfos,
        //    string parserContextDirectoryName, Stretch stretch,
        //    out Size? contentOriginalSize)
        //{
        //    Size? contentOriginalSize_ = null;

        //    string result = WpfDispatcherInvoke(() =>
        //    {
        //        var resultUIElements = new List<UIElement>();
        //        foreach (FileInfo fileInfo in fileInfos)
        //            try
        //            {
        //                using (var xmlTextReader = new XmlTextReader(File.OpenRead(fileInfo.FullName)))
        //                {
        //                    xmlTextReader.MoveToContent();

        //                    string xaml = xmlTextReader.ReadOuterXml();
        //                    if (StringHelper.CompareIgnoreCase(fileInfo.Extension, @".fpage"))
        //                    {
        //                        string fileDirectoryFullName = fileInfo.DirectoryName + @"\";

        //                        StringHelper.ReplaceIgnoreCase(ref xaml, @".dict""", @".axaml""");
        //                        StringHelper.ReplaceIgnoreCase(ref xaml, @".odttf""", @".ttf""");

        //                        xaml = xaml.Replace(@"Source=""../../../", @"Source=""" +
        //                                                                   GetFileUriStringWithAbsolutePath(
        //                                                                       Path.Combine(fileDirectoryFullName,
        //                                                                           @"..\..\..")
        //                                                                   ) + @"/");
        //                        xaml = xaml.Replace(@"Source=""../../", @"Source=""" + GetFileUriStringWithAbsolutePath(
        //                            Path.Combine(fileDirectoryFullName, @"..\..")
        //                        ) + @"/");
        //                        xaml = xaml.Replace(@"Source=""../", @"Source=""" + GetFileUriStringWithAbsolutePath(
        //                            Path.Combine(fileDirectoryFullName, @"..")
        //                        ) + @"/");
        //                        xaml = xaml.Replace(@"Source=""/",
        //                            @"Source=""" + GetFileUriStringWithAbsolutePath(parserContextDirectoryName) + @"/");

        //                        xaml = xaml.Replace(@"Uri=""../../../", @"Uri=""" + GetFileUriStringWithAbsolutePath(
        //                            Path.Combine(fileDirectoryFullName, @"..\..\..")
        //                        ) + @"/");
        //                        xaml = xaml.Replace(@"Uri=""../../", @"Uri=""" + GetFileUriStringWithAbsolutePath(
        //                            Path.Combine(fileDirectoryFullName, @"..\..")
        //                        ) + @"/");
        //                        xaml = xaml.Replace(@"Uri=""../", @"Uri=""" + GetFileUriStringWithAbsolutePath(
        //                            Path.Combine(fileDirectoryFullName, @"..")
        //                        ) + @"/");
        //                        xaml = xaml.Replace(@"Uri=""/",
        //                            @"Uri=""" + GetFileUriStringWithAbsolutePath(parserContextDirectoryName) + @"/");

        //                        xaml = xaml.Replace(@"http://schemas.openxps.org/oxps/v1.0",
        //                            @"http://schemas.microsoft.com/xps/2005/06");
        //                    }

        //                    var parserContext = new ParserContext
        //                    {
        //                        BaseUri =
        //                            new Uri(Uri.EscapeDataString(parserContextDirectoryName) + @"/",
        //                                UriKind.Absolute)
        //                    };
        //                    UIElement? content;
        //                    using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xaml)))
        //                    {
        //                        var xamlReader = new AvaloniaXamlLoader();
        //                        content = xamlReader.LoadAsync(stream, parserContext) as UIElement;
        //                    }

        //                    if (content is not null) resultUIElements.Add(content);
        //                }
        //            }
        //            catch (Exception ex)
        //            {
        //                DsProject.LoggersSet.Logger.LogError(ex, "XAML parse error");
        //            }

        //        if (resultUIElements.Count == 0)
        //        {
        //            return null;
        //        }

        //        if (resultUIElements.Count == 1)
        //        {
        //            if (stretch == Stretch.None)
        //            {
        //                return Save(resultUIElements[0]);
        //            }
        //            else
        //            {
        //                var viewBox = resultUIElements[0] as Viewbox;
        //                if (viewBox is null)
        //                {
        //                    var frameworkElement = resultUIElements[0] as Control;
        //                    if (frameworkElement is not null && !double.IsNaN(frameworkElement.Width) &&
        //                        !double.IsNaN(frameworkElement.Height))
        //                        contentOriginalSize_ = new Size(frameworkElement.Width, frameworkElement.Height);

        //                    viewBox = new Viewbox
        //                    {
        //                        Child = resultUIElements[0]
        //                    };
        //                }
        //                else
        //                {
        //                    var frameworkElement = viewBox.Child as Control;
        //                    if (frameworkElement is not null && !double.IsNaN(frameworkElement.Width) &&
        //                        !double.IsNaN(frameworkElement.Height))
        //                        contentOriginalSize_ = new Size(frameworkElement.Width, frameworkElement.Height);
        //                }

        //                viewBox.Stretch = stretch;

        //                return Save(viewBox);
        //            }
        //        }
        //        else
        //        {
        //            var stackPanel = new StackPanel {Orientation = Orientation.Vertical};
        //            foreach (var uiElement in resultUIElements) stackPanel.Children.Add(uiElement);
        //            var viewBox = new Viewbox
        //            {
        //                Child = stackPanel,
        //                Stretch = stretch
        //            };
        //            return Save(viewBox);
        //        }
        //    }) ?? "";
        //    contentOriginalSize = contentOriginalSize_;

        //    return result;
        //}

        //private static string GetXamlWithAbsolutePathsFromXpsFile(FileInfo fileInfo, Stretch stretch,
        //    out Size? contentOriginalSize)
        //{
        //    var dsPageFileInfos = new List<FileInfo>();
        //    string tempDirectoryName = Path.GetTempPath() + Guid.NewGuid();

        //    using (var fileStream = File.OpenRead(fileInfo.FullName))
        //    using (var zipArchive = new ZipArchive(fileStream, ZipArchiveMode.Read))
        //    {
        //        foreach (var entry in zipArchive.Entries)
        //        {
        //            if (entry.FullName.EndsWith("/")) continue;
        //            using (Stream iStream = entry.Open())
        //            {
        //                string newExtension = "";
        //                if (StringHelper.EndsWithIgnoreCase(entry.FullName, @".dict")) newExtension = @".axaml";
        //                if (StringHelper.EndsWithIgnoreCase(entry.FullName, @".odttf")) newExtension = @".ttf";
        //                FileInfo oFileInfo;
        //                if (newExtension != "")
        //                    oFileInfo = new FileInfo(tempDirectoryName + @"\" + Path.GetDirectoryName(entry.FullName) +
        //                                             @"/" + Path.GetFileNameWithoutExtension(entry.FullName) +
        //                                             newExtension);
        //                else
        //                    oFileInfo = new FileInfo(tempDirectoryName + @"\" + entry.FullName);
        //                oFileInfo.Directory?.Create();
        //                using (var oStream = File.Create(oFileInfo.FullName))
        //                {
        //                    if (StringHelper.EndsWithIgnoreCase(entry.FullName, @".odttf"))
        //                    {
        //                        byte[] data;
        //                        using (var memoryStream = new MemoryStream())
        //                        {
        //                            iStream.CopyTo(memoryStream);
        //                            data = memoryStream.ToArray();
        //                        }

        //                        //if (font.IsObfuscated)
        //                        {
        //                            string guid =
        //                                new Guid(Path.GetFileNameWithoutExtension(entry.FullName)).ToString("N");
        //                            byte[] guidBytes = new byte[16];
        //                            for (var i = 0; i < guidBytes.Length; i += 1)
        //                                guidBytes[i] = Convert.ToByte(guid.Substring(i * 2, 2), 16);

        //                            for (var i = 0; i < 32; i += 1)
        //                            {
        //                                var gi = guidBytes.Length - i % guidBytes.Length - 1;
        //                                data[i] ^= guidBytes[gi];
        //                            }
        //                        }
        //                        oStream.Write(data, 0, data.Length);
        //                    }
        //                    else if (StringHelper.EndsWithIgnoreCase(entry.FullName, @".fpage"))
        //                    {
        //                        dsPageFileInfos.Add(oFileInfo);
        //                        iStream.CopyTo(oStream);
        //                    }
        //                    else if (StringHelper.EndsWithIgnoreCase(entry.FullName, @".dict"))
        //                    {
        //                        string text;
        //                        using (var sr = new StreamReader(iStream))
        //                        {
        //                            text = sr.ReadToEnd();
        //                        }

        //                        text = text.Replace(@"http://schemas.openxps.org/oxps/v1.0",
        //                            @"http://schemas.microsoft.com/xps/2005/06");
        //                        var bytes = Encoding.UTF8.GetBytes(text);
        //                        oStream.Write(bytes, 0, bytes.Length);
        //                    }
        //                    else
        //                    {
        //                        iStream.CopyTo(oStream);
        //                    }
        //                }
        //            }
        //        }
        //    }

        //    if (dsPageFileInfos.Count == 0)
        //    {
        //        contentOriginalSize = new Size();
        //        return "";
        //    }

        //    return GetXamlWithAbsolutePathsFromXamlFile(dsPageFileInfos, tempDirectoryName, stretch,
        //        out contentOriginalSize);
        //}

        #endregion
    }
}