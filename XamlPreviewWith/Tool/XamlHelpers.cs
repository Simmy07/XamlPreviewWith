using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;

namespace XamlPreviewWith
{
  /// <summary>
  /// Provides helper methods for processing WPF XAML markup and resource dictionaries.
  /// </summary>
  public static class XamlHelpers
  {
    /// <summary>
    /// Gets the XML namespace for WPF XAML presentation elements.
    /// </summary>
    public static readonly XNamespace WpfNs = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    /// <summary>
    /// Copies namespace declarations from a source element that are missing from a target element.
    /// </summary>
    /// <remarks>Existing namespace declarations on the target element remain unchanged.</remarks>
    /// <param name="source">The element containing namespace declarations to copy.</param>
    /// <param name="target">The element that receives missing namespace declarations.</param>
    public static void CopyMissingNamespaces( XElement source, XElement target )
    {
      foreach ( var attr in source.Attributes( ).Where( a => a.IsNamespaceDeclaration ) )
      {
        if ( target.Attribute( attr.Name ) == null )
        {
          target.Add( new XAttribute( attr ) );
        }
      }
    }

    /// <summary>
    /// Ensures CLR namespace declarations in XAML include the specified owning assembly.
    /// </summary>
    /// <param name="xaml">The XAML markup containing CLR namespace declarations.</param>
    /// <param name="ownerAssemblyName">The assembly name to append to CLR namespace declarations.</param>
    /// <returns>The XAML markup with assembly-qualified CLR namespace declarations, or the original markup when ownerAssemblyName is empty.</returns>
    public static string EnsureAssemblyInClrNamespaces( string xaml, string ownerAssemblyName )
    {
      if ( string.IsNullOrEmpty( ownerAssemblyName ) )
      {
        return xaml;
      }

      // Matches clr-namespace:Some.Namespace" (without ;assembly=...) and appends ;assembly=OwnerAssemblyName
      return Regex.Replace( xaml, @"clr-namespace:([A-Za-z0-9_.]+)(?=[""'])", $"clr-namespace:$1;assembly={ownerAssemblyName}" );
    }

    /// <summary>
    /// Replaces static resource references with dynamic resource references in XAML.
    /// </summary>
    /// <param name="xaml">The XAML content to normalize.</param>
    /// <returns>The XAML content with static resource references replaced by dynamic resource references.</returns>
    public static string NormalizeResources( string xaml )
    {
      return xaml.Replace( "{StaticResource ", "{DynamicResource " );
    }

    /// <summary>
    /// Converts a color string to a brush.
    /// </summary>
    /// <param name="colorString">The color string to convert.</param>
    /// <returns>The converted brush, or <see cref="Brushes.Transparent"/> if the string is empty or invalid.</returns>
    public static Brush ParseBrush( string colorString )
    {
      if ( string.IsNullOrWhiteSpace( colorString ) )
      {
        return Brushes.Transparent;
      }

      try
      {
        return (Brush)new BrushConverter( ).ConvertFromString( colorString );
      }
      catch
      {
        return Brushes.Transparent;
      }
    }

    /// <summary>
    /// Collects and expands a WPF resource dictionary XML document.
    /// </summary>
    /// <remarks>
    /// Recursively adds local merged resource dictionaries and retains ResourceDictionary entries that cannot be resolved locally.
    /// </remarks>
    /// <param name="filePath">The path of the resource dictionary file.</param>
    /// <param name="ownerAssemblyName">The assembly name used to complete CLR namespaces in the XAML.</param>
    /// <returns>
    /// A list containing the expanded resource dictionary root element, or an empty list when the root is not a resource dictionary.
    /// </returns>
    public static List<XElement> CollectExpandedDictionaryXml( string filePath, string ownerAssemblyName )
    {
      var result = new List<XElement>();

      string xaml = File.ReadAllText(filePath);
      xaml = EnsureAssemblyInClrNamespaces( xaml, ownerAssemblyName );

      var doc = XDocument.Parse(xaml);
      var root = doc.Root;

      if ( root == null || root.Name != WpfNs + "ResourceDictionary" )
      {
        return result;
      }

      string dir = Path.GetDirectoryName(filePath) ?? string.Empty;

      // Recursively inline any <ResourceDictionary Source="..."> declared inside this file
      var mergedNode = root.Element(WpfNs + "ResourceDictionary.MergedDictionaries");

      if ( mergedNode != null )
      {
        var expandedChildren = new List<XElement>();

        foreach ( var dictEl in mergedNode.Elements( WpfNs + "ResourceDictionary" ).ToList( ) )
        {
          string src = (string)dictEl.Attribute("Source");

          if ( !string.IsNullOrWhiteSpace( src ) && !src.StartsWith( "pack://", StringComparison.OrdinalIgnoreCase ) )
          {
            string cleanSrc = src.TrimStart('/');
            string childPath = Path.GetFullPath(Path.Combine(dir, cleanSrc));

            if ( File.Exists( childPath ) )
            {
              expandedChildren.AddRange( CollectExpandedDictionaryXml( childPath, ownerAssemblyName ) );
              continue;
            }
          }

          expandedChildren.Add( dictEl );
        }

        mergedNode.ReplaceNodes( expandedChildren );
      }

      result.Add( root );
      return result;
    }

    /// <summary>
    /// Builds a themed resource dictionary by merging source dictionaries into the active XAML document.
    /// </summary>
    /// <param name="cleanActiveDoc">The active XAML document used as the base for the themed resource dictionary.</param>
    /// <param name="sources">The paths of resource dictionaries to merge.</param>
    /// <param name="baseDir">The base directory used to resolve source paths.</param>
    /// <param name="ownerAssemblyName">The assembly name used to complete CLR namespace references.</param>
    /// <returns>A resource dictionary parsed from the themed XAML document.</returns>
    public static ResourceDictionary BuildThemeResourceDictionary( XDocument cleanActiveDoc, IReadOnlyList<string> sources, string baseDir, string ownerAssemblyName )
    {
      var precedingXmls = new List<XElement>();

      foreach ( string src in sources )
      {
        string resolvedPath = Path.GetFullPath(Path.Combine(baseDir, src));

        if ( File.Exists( resolvedPath ) )
        {
          precedingXmls.AddRange( CollectExpandedDictionaryXml( resolvedPath, ownerAssemblyName ) );
        }
      }

      var themedStyleDoc = new XDocument(cleanActiveDoc);
      var styleRoot = themedStyleDoc.Root;

      if ( styleRoot != null )
      {
        var mergedDictionariesElement = styleRoot.Element( WpfNs + "ResourceDictionary.MergedDictionaries" );
        if ( mergedDictionariesElement == null )
        {
          mergedDictionariesElement = new XElement( WpfNs + "ResourceDictionary.MergedDictionaries" );
          styleRoot.AddFirst( mergedDictionariesElement );
        }

        // Insert in reverse so order matches <p:Resource> declarations
        for ( int i = precedingXmls.Count - 1; i >= 0; i-- )
        {
          var clone = new XElement(precedingXmls[i]);
          CopyMissingNamespaces( clone, styleRoot );
          mergedDictionariesElement.AddFirst( clone );
        }
      }

      string finalStyleXaml = EnsureAssemblyInClrNamespaces(themedStyleDoc.ToString(), ownerAssemblyName);
      return (ResourceDictionary)XamlReader.Parse( finalStyleXaml );
    }
  }
}
