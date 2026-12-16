using System;
using System.Windows;

namespace CcDataGridKit.MaterialDesign
{
    /// <summary>
    /// Entry point of the Material Design adapter. Merge <see cref="ResourceUri"/> into the application resources
    /// after the MaterialDesignInXamlToolkit dictionaries:
    /// <code>
    /// &lt;ResourceDictionary Source="pack://application:,,,/CcDataGridKit.MaterialDesign;component/Themes/MaterialDesign.xaml" /&gt;
    /// </code>
    /// All brushes are DynamicResource references to MaterialDesign 5.x keys, so runtime Light / Dark switches apply.
    /// </summary>
    public static class CcMaterialDesignTheme
    {
        public static readonly Uri ResourceUri =
            new Uri("pack://application:,,,/CcDataGridKit.MaterialDesign;component/Themes/MaterialDesign.xaml", UriKind.Absolute);

        /// <summary>Creates the adapter dictionary (to merge from code).</summary>
        public static ResourceDictionary CreateDictionary()
        {
            return new ResourceDictionary { Source = ResourceUri };
        }

        /// <summary>The minimum MaterialDesignThemes version this adapter targets.</summary>
        public static readonly Version MinimumMaterialDesignVersion = new Version(5, 3, 0);
    }
}
