using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml.Linq;

namespace XamlPreviewWith
{
  /// <summary>
  /// Generates WPF preview elements from XAML resource dictionaries and preview metadata.
  /// </summary>
  /// <remarks>
  /// The generated previews include configured themes, resolved resource dictionaries, and normalized preview content.
  /// </remarks>
  public static class PreviewGenerator
  {
    /// <summary>
    /// Defines the namespace for WPF preview elements and attributes.
    /// </summary>
    private static readonly XNamespace PreviewNs = "urn:wpf-preview";

    /// <summary>
    /// Defines a theme title, source paths, and background value.
    /// </summary>
    private sealed class ThemeDefinition
    {
      public ThemeDefinition( string title, IReadOnlyList<string> sources, string background )
      {
        Title = title;
        Sources = sources;
        Background = background;
      }

      public string Title { get; }
      public IReadOnlyList<string> Sources { get; }
      public string Background { get; }
    }

    /// <summary>
    /// Parses XAML preview metadata and creates preview items for each configured theme.
    /// </summary>
    /// <remarks>
    /// Returns no items when the XAML is not a resource dictionary, preview metadata is missing, or
    /// normalized preview content cannot be extracted.
    /// </remarks>
    /// <param name="activeXamlText">The XAML text containing the resource dictionary and preview configuration.</param>
    /// <param name="activeFilePath">The path of the active XAML file, used to resolve theme resource paths.</param>
    /// <param name="ownerAssemblyName">The name of the assembly that owns the preview content.</param>
    /// <returns>A collection of preview items containing the theme title and corresponding preview border.</returns>
    public static IEnumerable<HeaderedPreviewItem> ParsePreview( string activeXamlText, string activeFilePath, string ownerAssemblyName )
    {
      var doc = XDocument.Parse(activeXamlText);
      var root = doc.Root;

      if ( root == null || root.Name != XamlHelpers.WpfNs + "ResourceDictionary" )
      {
        yield break;
      }

      var previewNode = root.Element(PreviewNs + "PreviewWith");
      if ( previewNode == null || !previewNode.HasElements )
      {
        yield break;
      }

      var themes = ExtractThemes(previewNode);
      string normalizedContentXaml = ExtractNormalizedPreviewContentXaml(root, previewNode);

      if ( normalizedContentXaml == null )
      {
        yield break;
      }

      // Remove <d:PreviewWith> from the active ResourceDictionary before cloning for themes
      previewNode.Remove( );

      string baseDir = Path.GetDirectoryName(activeFilePath) ?? string.Empty;
      string finalContentXaml = XamlHelpers.EnsureAssemblyInClrNamespaces(normalizedContentXaml, ownerAssemblyName);

      foreach ( var theme in themes )
      {
        var themeDictionary = XamlHelpers.BuildThemeResourceDictionary(doc, theme.Sources, baseDir, ownerAssemblyName);
        var border = CreatePreviewBorder(theme.Background, themeDictionary, finalContentXaml);

        yield return new HeaderedPreviewItem( theme.Title, border );
      }
    }

    /// <summary>
    /// Extracts theme definitions from the preview node.
    /// </summary>
    /// <remarks>
    /// Returns a default theme definition with no title or resource sources when no preview theme nodes are present.
    /// </remarks>
    /// <param name="previewNode">The preview element containing theme nodes.</param>
    /// <returns>A list of theme definitions extracted from the preview node.</returns>
    private static List<ThemeDefinition> ExtractThemes( XElement previewNode )
    {
      var themeNodes = previewNode.Elements(PreviewNs + "PreviewTheme").ToList();

      if ( themeNodes.Count == 0 )
      {
        return new List<ThemeDefinition> { new( string.Empty, Array.Empty<string>( ), null ) };
      }

      return themeNodes.Select( t =>
      {
        var sources = new List<string>();
        string attrSource = (string)t.Attribute("Source");

        if ( !string.IsNullOrWhiteSpace( attrSource ) )
        {
          sources.AddRange( attrSource.Split( new[ ] { ';' }, StringSplitOptions.RemoveEmptyEntries ).Select( s => s.Trim( ) ) );
        }

        sources.AddRange( t.Elements( PreviewNs + "Resource" ).Select( r => (string)r.Attribute( "Source" ) ).Where( s => !string.IsNullOrWhiteSpace( s ) ) );

        return new ThemeDefinition( (string)t.Attribute( "Title" ) ?? string.Empty, sources, (string)t.Attribute( "Background" ) );
      } ).ToList( );
    }

    /// <summary>
    /// Extracts and normalizes the preview content XAML.
    /// </summary>
    /// <remarks>
    /// Multiple UI elements are wrapped in a WPF <see cref="StackPanel"/> before resources are normalized.
    /// </remarks>
    /// <param name="root">The root XAML element from which missing namespaces are copied.</param>
    /// <param name="previewNode">The preview element containing the UI elements to extract.</param>
    /// <returns>The normalized preview content XAML; otherwise, <see langword="null"/> when no UI elements are present.</returns>
    private static string ExtractNormalizedPreviewContentXaml( XElement root, XElement previewNode )
    {
      var uiElements = previewNode.Elements()
        .Where(el => el.Name != PreviewNs + "PreviewTheme")
        .Select(el =>
        {
          var clone = new XElement(el);
          XamlHelpers.CopyMissingNamespaces(root, clone);
          return clone;
        }).ToList();

      if ( uiElements.Count == 0 )
      {
        return null;
      }

      XElement contentElement = uiElements.Count == 1 ? uiElements[0] : new XElement(XamlHelpers.WpfNs + "StackPanel", uiElements);

      return XamlHelpers.NormalizeResources( contentElement.ToString( ) );
    }

    /// <summary>
    /// Creates a preview border with a parsed background brush and resolved XAML content.
    /// </summary>
    /// <remarks>The border is measured, arranged, and laid out before it is returned.</remarks>
    /// <param name="backgroundValue">The background brush value to parse.</param>
    /// <param name="styleDictionary">The resource dictionary to merge into the preview border.</param>
    /// <param name="finalContentXaml">The XAML content to parse and place in the preview border.</param>
    /// <returns>A border containing the parsed XAML content with resources and layout resolved.</returns>
    private static Border CreatePreviewBorder( string backgroundValue, ResourceDictionary styleDictionary, string finalContentXaml )
    {
      var border = new Border
      {
        Padding = new Thickness(16),
        Background = XamlHelpers.ParseBrush(backgroundValue)
      };

      border.Resources.MergedDictionaries.Add( styleDictionary );
      border.Child = (UIElement)XamlReader.Parse( finalContentXaml );

      // Force template expansion & resource resolution BEFORE adding to the live UI tree
      border.Measure( new Size( double.PositiveInfinity, double.PositiveInfinity ) );
      border.Arrange( new Rect( border.DesiredSize ) );
      border.UpdateLayout( );

      return border;
    }
  }
}
