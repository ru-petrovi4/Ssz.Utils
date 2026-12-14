using Ssz.Operator.Core.VisualEditors;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Ssz.Operator.Core.ControlsPlay;
using Ssz.Operator.Core.ControlsPlay.VirtualKeyboards;
using Ssz.Operator.Core.CustomAttributes;
using Ssz.Operator.Core.DsPageTypes;
using Ssz.Operator.Core.Properties;
using Ssz.Operator.Core.Utils;
//using Ssz.Xceed.Wpf.Toolkit.PropertyGrid.Attributes;

namespace Ssz.Operator.Core.Addons
{
    [Serializable]
    public abstract class AddonBase : OwnedDataSerializable
    {
        #region public functions

        public const string CoreLibraryVersionConst = @"1";

        [Browsable(false)] public abstract Guid Guid { get; }

        /// <summary>
        ///     Must be correct file name.
        /// </summary>
        [Browsable(false)] public abstract string Name { get; }

        [DsCategory(ResourceStrings.SystemCategory)]
        [DsDisplayName(ResourceStrings.AddonBaseDescription)]
        [PropertyOrder(1)]
        public abstract string Desc { get; }

        [DsCategory(ResourceStrings.SystemCategory)]
        [DsDisplayName(ResourceStrings.AddonBaseVersion)]
        [PropertyOrder(2)]
        public abstract string Version { get; }

        [DsCategory(ResourceStrings.SystemCategory)]
        [DsDisplayName(ResourceStrings.AddonBaseSszOperatorVersion)]
        [PropertyOrder(3)]
        public abstract string CoreLibraryVersion { get; }

        [DsCategory(ResourceStrings.SystemCategory)]
        [DsDisplayName(ResourceStrings.AddonBaseDllFileFullName)]
        [ReadOnlyInEditor]
        [PropertyOrder(4)]
        public string DllFileFullName { get; set; } = @"";

        /// <summary>
        ///     The licence option this addon needs to work. For now every addon shares <c>DSOA</c>; later an
        ///     addon may override this with its own code. Checked the same way in the designer and in play.
        /// </summary>
        [Browsable(false)] public virtual string LicenseOptionCode => @"DSOA";

        /// <summary>
        ///     Whether the addon may contribute anything (pages, shapes, commands, play controls, keyboards,
        ///     toolkit operations). A built-in addon compiled into the core is always on; an addon loaded from
        ///     a DLL works only while its option is held - and, in a developer build with no native library,
        ///     always (see <see cref="Ssz.Operator.Core.Licensing.OperatorLicensing" />).
        /// </summary>
        [Browsable(false)] public bool IsLicensed =>
            string.IsNullOrEmpty(DllFileFullName) ||
            Ssz.Operator.Core.Licensing.OperatorLicensing.IsOptionLicensed(LicenseOptionCode);

        [Browsable(false)] public virtual bool Is64BitProcessSupported => true;

        [Browsable(false)] public virtual bool IsAutoSwitchOnForNewDsProjects => false;

        public virtual void InitializeInPlayMode()
        {
        }

        public virtual void CloseInPlayMode()
        {
        }

        public virtual IEnumerable<DsPageTypeBase>? GetDsPageTypes()
        {
            return null;
        }

        public virtual PlayControlBase? NewPlayControl(Guid typeGuid, IPlayWindow window)
        {
            return null;
        }

        public virtual IEnumerable<VirtualKeyboardInfo>? GetVirtualKeyboardsInfo()
        {
            return null;
        }

        public virtual Control? NewVirtualKeyboardControl(string virtualKeyboardType)
        {
            return null;
        }        

        #endregion
    }
}