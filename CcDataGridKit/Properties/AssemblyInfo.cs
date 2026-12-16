using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Markup;

[assembly: AssemblyTitle("CcDataGridKit")]
[assembly: AssemblyDescription("High performance general purpose WPF DataGrid with filter, undo/redo and clipboard support.")]
[assembly: AssemblyProduct("CcDataGridKit")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Ninekuga")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

[assembly: ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)]

[assembly: XmlnsDefinition("urn:ccdatagridkit", "CcDataGridKit")]
[assembly: XmlnsDefinition("urn:ccdatagridkit", "CcDataGridKit.IO")]
[assembly: XmlnsPrefix("urn:ccdatagridkit", "cc")]

[assembly: InternalsVisibleTo("CcDataGridKit.Tests")]
