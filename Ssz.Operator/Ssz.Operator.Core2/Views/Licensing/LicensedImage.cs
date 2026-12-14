using System;
using System.IO;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Ssz.Operator.Core.Licensing
{
    /// <summary>
    ///     Loads an image given its <c>avares://Assembly/path</c> URI, going through the licence when
    ///     one is plugged in. The lookup order:
    ///     <list type="number">
    ///         <item>the <see cref="OperatorLicensing.Provider"/>, which may decode a protected
    ///         (encrypted) copy of the resource;</item>
    ///         <item>the ordinary embedded <c>avares://</c> resource;</item>
    ///         <item>a loose file next to the application under
    ///         <c>_lic/&lt;Assembly&gt;/&lt;path&gt;</c>, as shipped unencrypted.</item>
    ///     </list>
    ///     With no provider (licensing off) images simply load the ordinary way, or from the loose
    ///     file when they were shipped loose rather than embedded.
    /// </summary>
    public static class LicensedImageLoader
    {
        /// <summary>Loads the image at an <c>avares://Assembly/path</c> URI, or null if it cannot be loaded.</summary>
        public static Bitmap? LoadBitmap(string? avaresUri)
        {
            byte[]? bytes = LoadBytes(avaresUri);
            if (bytes is not null)
            {
                try
                {
                    return new Bitmap(new MemoryStream(bytes));
                }
                catch (Exception)
                {
                    return null;
                }
            }

            // Ordinary embedded resource.
            try
            {
                if (TryParseAvares(avaresUri, out Uri? uri, out _, out _) &&
                    AssetLoader.Exists(uri!))
                    return new Bitmap(AssetLoader.Open(uri!));
            }
            catch (Exception)
            {
            }

            return null;
        }

        /// <summary>The bytes for an <c>avares://Assembly/path</c> resource: from the provider, else the loose file.</summary>
        public static byte[]? LoadBytes(string? avaresUri)
        {
            if (string.IsNullOrWhiteSpace(avaresUri))
                return null;

            // 1. Through the licence, if a provider is plugged in (it may decrypt the resource).
            byte[]? bytes = OperatorLicensing.TryGetResourceBytes(avaresUri);
            if (bytes is not null)
                return bytes;

            // 3. A loose, unencrypted file next to the application (how images are shipped when they
            //    are not embedded). Step 2 - the embedded resource - is handled by the caller.
            if (!TryParseAvares(avaresUri, out _, out string assembly, out string relative))
                return null;

            try
            {
                string loosePath = Path.Combine(AppContext.BaseDirectory, @"_lic", assembly,
                    relative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(loosePath))
                    return File.ReadAllBytes(loosePath);
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static bool TryParseAvares(string? avaresUri, out Uri? uri, out string assembly, out string relative)
        {
            uri = null;
            assembly = @"";
            relative = @"";
            if (string.IsNullOrWhiteSpace(avaresUri))
                return false;
            if (!Uri.TryCreate(avaresUri, UriKind.Absolute, out uri) ||
                !string.Equals(uri.Scheme, @"avares", StringComparison.OrdinalIgnoreCase))
                return false;

            assembly = uri.Authority; // avares://<Authority>/<path>
            relative = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
            return assembly.Length > 0 && relative.Length > 0;
        }
    }

    /// <summary>
    ///     XAML markup extension: <c>Source="{lic:LicensedImage avares://Assembly/path}"</c> loads an
    ///     image through <see cref="LicensedImageLoader"/>.
    /// </summary>
    public class LicensedImageExtension : MarkupExtension
    {
        public LicensedImageExtension()
        {
        }

        public LicensedImageExtension(string source)
        {
            Source = source;
        }

        /// <summary>The <c>avares://Assembly/path</c> of the image.</summary>
        public string? Source { get; set; }

        public override object? ProvideValue(IServiceProvider serviceProvider) =>
            LicensedImageLoader.LoadBitmap(Source);
    }
}
