using Community.VisualStudio.Toolkit;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;

namespace XamlPreviewWith
{
  public class XPWViewModel : BindableBase
  {
    public XPWViewModel( )
    {
    }

    internal void OnDocumentSaved( string filePath )
    {
      if ( !string.IsNullOrEmpty( filePath ) && filePath.EndsWith( ".xaml", StringComparison.OrdinalIgnoreCase ) )
      {
        ParseActiveDocument( );
      }
    }

    internal void OnActiveFrameChanged( ActiveFrameChangeEventArgs args )
    {
      ParseActiveDocument( );
    }

    internal void OnBuildDone( bool obj )
    {
      ParseActiveDocument( );
    }

    internal async Task RefreshPreviewAsync( )
    {
      ParseActiveDocument( );
    }


    public ObservableCollection<FrameworkElement> PreviewElements { get; } = new ObservableCollection<FrameworkElement>( );

    public string ErrorMessage
    {
      get => _errorMessage;
      set => SetProperty( ref _errorMessage, value );
    }
    private string _errorMessage = null;

    private void ParseActiveDocument( )
    {
      ThreadHelper.ThrowIfNotOnUIThread( );

      try
      {
        var dte = (EnvDTE80.DTE2)Package.GetGlobalService(typeof(EnvDTE.DTE));
        string fullName = dte?.ActiveDocument?.FullName;

        // Ignore non-XAML files (keeps the last valid XAML preview on screen when editing .cs files)
        if ( string.IsNullOrEmpty( fullName ) || !fullName.EndsWith( ".xaml", StringComparison.OrdinalIgnoreCase ) )
        {
          return;
        }

        TextDocument doc = (TextDocument)dte.ActiveDocument.Object("TextDocument");
        if ( doc != null )
        {
          var p = doc.StartPoint.CreateEditPoint();
          string xamlstring = p.GetText(doc.EndPoint);

          ErrorMessage = null;

          var ownerAssemblyName = AssemblyLoaderHelper.EnsureProjectAssembliesLoaded(fullName);
          var previewElements = ParsePreview(xamlstring, fullName, ownerAssemblyName).ToArray();

          PreviewElements.Clear( );
          foreach ( var element in previewElements )
          {
            PreviewElements.Add( element );
          }
          OnPropertyChanged( nameof( PreviewElements ) );
        }
      }
      catch ( Exception e )
      {
        var inner = e;
        while ( inner.InnerException != null )
          inner = inner.InnerException;

        ErrorMessage = $"{inner.GetType( ).Name}: {inner.Message}";
      }
    }

    private static readonly XNamespace PreviewNs = "urn:wpf-preview";
    private static readonly XNamespace WpfNs   = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    public IEnumerable<FrameworkElement> ParsePreview( string activeXamlText, string activeFilePath, string ownerAssemblyName )
    {
      var doc = XDocument.Parse(activeXamlText);
      var root = doc.Root;
      if ( root == null || root.Name != WpfNs + "ResourceDictionary" )
        yield break;

      var previewNode = root.Element(PreviewNs + "PreviewWith");
      if ( previewNode == null || !previewNode.HasElements )
        yield break;

      string baseDir = Path.GetDirectoryName(activeFilePath) ?? string.Empty;

      // 1. Extract <d:PreviewTheme> declarations (if none, render a single default column)
      // Inside your theme parsing step:
      var themeNodes = previewNode.Elements(PreviewNs + "PreviewTheme").ToList();
      var themes = themeNodes.Count > 0
    ? themeNodes.Select(t =>
    {
      var sources = new List<string>();

      // 1. Support single or semicolon-separated Source="..." attribute
      string attrSource = (string)t.Attribute("Source");
      if (!string.IsNullOrWhiteSpace(attrSource))
      {
        sources.AddRange(attrSource
                  .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                  .Select(s => s.Trim()));
      }

      // 2. Support nested <p:Resource Source="..." /> elements
      sources.AddRange(t.Elements(PreviewNs + "Resource")
              .Select(r => (string)r.Attribute("Source"))
              .Where(s => !string.IsNullOrWhiteSpace(s)));

      return new
      {
        Title   = (string)t.Attribute("Title") ?? "",
        Sources = sources,
        Bg      = (string)t.Attribute("Background")
      };
    }).ToList()
    : new[] { new { Title = "", Sources = new List<string>(), Bg = (string)null } }.ToList();


      // 2. Grab actual preview UI elements (everything inside <d:PreviewWith> except <d:PreviewTheme>)
      var rootNamespaces = root.Attributes().Where(a => a.IsNamespaceDeclaration).ToList();
      var uiElements = previewNode.Elements()
              .Where(el => el.Name != PreviewNs + "PreviewTheme")
              .Select(el =>
              {
                var clone = new XElement(el);
                foreach (var ns in rootNamespaces)
                {
                  if (clone.Attribute(ns.Name) == null)
                    clone.Add(ns);
                }
                return clone;
              }).ToList();

      if ( uiElements.Count == 0 )
        yield break;

      XElement contentElement = uiElements.Count == 1
              ? uiElements[0]
              : new XElement(WpfNs + "StackPanel", uiElements);

      string contentXaml = NormalizeResources(contentElement.ToString());

      // 3. Remove <d:PreviewWith> from the active ResourceDictionary (do NOT run NormalizeResources on it!)
      previewNode.Remove( );

      // 4. Build one column per <d:PreviewTheme>
      foreach ( var theme in themes )
      {
        var border = new Border
        {
          Padding = new Thickness(16),
          Background = ParseBrush(theme.Bg)
        };

        var precedingXmls = new List<XElement>();
        foreach ( string src in theme.Sources )
        {
          string resolvedPath = Path.GetFullPath(Path.Combine(baseDir, src));
          if ( File.Exists( resolvedPath ) )
          {
            CollectExpandedDictionaryXml( resolvedPath, ownerAssemblyName, precedingXmls );
          }
        }

        // Clone the clean active XDocument for this theme
        var themedStyleDoc = new XDocument(doc);
        var styleRoot = themedStyleDoc.Root;
        if ( styleRoot != null )
        {
          var mergedDictionariesElement = styleRoot.Element(WpfNs + "ResourceDictionary.MergedDictionaries");
          if ( mergedDictionariesElement == null )
          {
            mergedDictionariesElement = new XElement( WpfNs + "ResourceDictionary.MergedDictionaries" );
            styleRoot.AddFirst( mergedDictionariesElement );
          }

          // Insert in reverse so order matches <p:Resource> declarations
          for ( int i = precedingXmls.Count - 1; i >= 0; i-- )
          {
            var clone = new XElement(precedingXmls[i]);
            foreach ( var attr in clone.Attributes( ).Where( a => a.IsNamespaceDeclaration ) )
            {
              if ( styleRoot.Attribute( attr.Name ) == null )
                styleRoot.Add( new XAttribute( attr ) );
            }
            mergedDictionariesElement.AddFirst( clone );
          }
        }

        string finalStyleXaml = EnsureAssemblyInClrNamespaces(themedStyleDoc.ToString(), ownerAssemblyName);
        var styleDict = (ResourceDictionary)XamlReader.Parse(finalStyleXaml);
        border.Resources.MergedDictionaries.Add( styleDict );

        // Instantiate the preview controls
        border.Child = (UIElement)XamlReader.Parse( EnsureAssemblyInClrNamespaces( contentXaml, ownerAssemblyName ) );

        // Force template expansion & resource resolution BEFORE adding to the live UI tree
        border.Measure( new Size( double.PositiveInfinity, double.PositiveInfinity ) );
        border.Arrange( new Rect( border.DesiredSize ) );
        border.UpdateLayout( );

        yield return WrapWithTitleFooter( border, theme.Title );
      }
    }

    private FrameworkElement WrapWithTitleFooter( Border border, string title )
    {
      // Inside your per-theme loop in ParsePreview:
      var columnContainer = new Grid
      {
        Margin = new Thickness(4)
      };
      columnContainer.RowDefinitions.Add( new RowDefinition { Height = new GridLength( 1, GridUnitType.Star ) } );
      columnContainer.RowDefinitions.Add( new RowDefinition { Height = GridLength.Auto } );

      // Row 0: Your themed preview Border (with Background, Padding, and merged dictionaries)
      Grid.SetRow( border, 0 );
      columnContainer.Children.Add( border );

      // Row 1: Theme title label underneath (only shown if Title is provided)
      if ( !string.IsNullOrWhiteSpace( title ) )
      {
        var titleBlock = new TextBlock
        {
          Text = title,
          HorizontalAlignment = HorizontalAlignment.Center,
          Margin = new Thickness(0, 6, 0, 2),
          FontSize = 12,
          Opacity = 0.8
          // Inherits Visual Studio's Tool Window foreground automatically!
        };

        Grid.SetRow( titleBlock, 1 );
        columnContainer.Children.Add( titleBlock );
      }

      return columnContainer;
    }

    private Border BuildThemedColumn(
    XDocument activeStyleDoc,
    List<string> themeSources,
    string baseDir,
    string previewContentXaml,
    Brush background )
    {
      // 1. Clone the active Style XDocument for this specific theme (Light or Dark)
      var themedStyleDoc = new XDocument(activeStyleDoc);
      var styleRoot = themedStyleDoc.Root;

      // 2. Ensure <ResourceDictionary.MergedDictionaries> exists at the very top
      var mergedDictsNode = styleRoot.Element(WpfNs + "ResourceDictionary.MergedDictionaries");
      if ( mergedDictsNode == null )
      {
        mergedDictsNode = new XElement( WpfNs + "ResourceDictionary.MergedDictionaries" );
        styleRoot.AddFirst( mergedDictsNode );
      }

      // 3. Inject your color/theme files in reverse order using AddFirst 
      //    so they appear at the top in the exact order declared in <p:PreviewTheme>
      foreach ( string src in themeSources.AsEnumerable( ).Reverse( ) )
      {
        string resolvedPath = Path.GetFullPath(Path.Combine(baseDir, src));
        if ( File.Exists( resolvedPath ) )
        {
          var dictElement = new XElement(WpfNs + "ResourceDictionary",
                new XAttribute("Source", new Uri(resolvedPath).AbsoluteUri));
          mergedDictsNode.AddFirst( dictElement );
        }
      }

      // 4. Parse the combined ResourceDictionary!
      //    Because Colors.xaml is inside MergedDictionaries, every {StaticResource} 
      //    in Styles.xaml (including BasedOn and Brushes) resolves natively at parse time.
      var combinedDictionary = (ResourceDictionary)XamlReader.Parse(themedStyleDoc.ToString());

      // 5. Build the host Border and attach the combined dictionary BEFORE parsing the preview controls
      var border = new Border
      {
        Background = background,
        Padding = new Thickness(16)
      };

      border.Resources.MergedDictionaries.Add( combinedDictionary );

      // 6. Parse your <p:PreviewWith> controls
      border.Child = (UIElement)XamlReader.Parse( previewContentXaml );

      return border;
    }

    private static string EnsureAssemblyInClrNamespaces( string xaml, string ownerAssemblyName )
    {
      if ( string.IsNullOrEmpty( ownerAssemblyName ) )
        return xaml;

      // Matches clr-namespace:Some.Namespace" (without ;assembly=...) and appends ;assembly=OwnerAssemblyName
      return Regex.Replace(
          xaml,
          @"clr-namespace:([A-Za-z0-9_.]+)(?=[""'])",
          $"clr-namespace:$1;assembly={ownerAssemblyName}" );
    }

    private static string NormalizeResources( string xaml )
    {
      return xaml.Replace( "{StaticResource ", "{DynamicResource " );

    }

    private static Brush ParseBrush( string colorString )
    {
      if ( string.IsNullOrWhiteSpace( colorString ) )
        return Brushes.Transparent;

      try
      {
        return (Brush)new BrushConverter( ).ConvertFromString( colorString );
      }
      catch
      {
        return Brushes.Transparent;
      }
    }


    #region nested dicts

    private void CollectExpandedDictionaryXml(
        string filePath,
        string ownerAssemblyName,
        IList<XElement> precedingResourceElements )
    {
      string xaml = File.ReadAllText(filePath);
      xaml = EnsureAssemblyInClrNamespaces( xaml, ownerAssemblyName );

      var doc = XDocument.Parse(xaml);
      var root = doc.Root;

      if ( root == null || root.Name != WpfNs + "ResourceDictionary" )
        return;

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
              var nestedList = new List<XElement>();
              CollectExpandedDictionaryXml( childPath, ownerAssemblyName, nestedList );
              expandedChildren.AddRange( nestedList );
              continue;
            }
          }
          expandedChildren.Add( dictEl );
        }

        mergedNode.ReplaceNodes( expandedChildren );
      }

      precedingResourceElements.Add( root );
    }

    #endregion

  }
}
