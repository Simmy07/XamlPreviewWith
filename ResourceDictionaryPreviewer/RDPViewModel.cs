using MVVM;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace ResourceDictionaryPreviewer
{
  public class RDPViewModel : BindableBase
  {
    public RDPViewModel( )
    {
    }

    internal void NotifyDocumentShown( )
    {
      ParseActiveDocument( );
    }

    internal void NotifyDocumentSaved( )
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

      var dte = (EnvDTE80.DTE2) Package.GetGlobalService( typeof( EnvDTE.DTE ) );
      if ( dte?.ActiveDocument != null )
      {
        TextDocument doc = (TextDocument) ( dte.ActiveDocument.Object( "TextDocument" ) );

        if ( doc != null )
        {
          var p = doc.StartPoint.CreateEditPoint( );
          string xamlstring = p.GetText( doc.EndPoint );

          try
          {
            ErrorMessage = null;

            var previewElements = ParsePreview( xamlstring, dte.ActiveDocument.FullName );

            PreviewElements.Clear( );
            foreach ( var element in previewElements )
            {
              PreviewElements.Add( element );
            }
            OnPropertyChanged( nameof( PreviewElements ) );
          }
          catch ( Exception e )
          {
            var inner = e;
            while ( inner.InnerException != null )
              inner = inner.InnerException;

            ErrorMessage = $"{inner.GetType( ).Name}: {inner.Message}";
          }
        }
      }
    }

    private static readonly XNamespace BlendNs = "http://schemas.microsoft.com/expression/blend/2008";
    private static readonly XNamespace WpfNs   = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    public IEnumerable<FrameworkElement> ParsePreview( string activeXamlText, string activeFilePath )
    {
      var doc = XDocument.Parse(activeXamlText);
      var root = doc.Root;
      if ( root == null || root.Name != WpfNs + "ResourceDictionary" )
        yield break;

      var previewNode = root.Element(BlendNs + "PreviewWith");
      if ( previewNode == null || !previewNode.HasElements )
        yield break;

      string baseDir = Path.GetDirectoryName(activeFilePath) ?? string.Empty;

      // 1. Extract <d:PreviewTheme> declarations (if none, render a single default column)
      var themeNodes = previewNode.Elements(BlendNs + "PreviewTheme").ToList();
      var themes = themeNodes.Count > 0
              ? themeNodes.Select(t => new
              {
                Title  = (string)t.Attribute("Title") ?? "",
                Source = (string)t.Attribute("Source"),
                Bg     = (string)t.Attribute("Background")
              }).ToList()
              : new[] { new { Title = "", Source = (string)null, Bg = (string)null } }.ToList();

      // 2. Grab actual preview UI elements (everything inside <d:PreviewWith> except <d:PreviewTheme>)
      var rootNamespaces = root.Attributes().Where(a => a.IsNamespaceDeclaration).ToList();
      var uiElements = previewNode.Elements()
              .Where(el => el.Name != BlendNs + "PreviewTheme")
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

      // 3. Remove <d:PreviewWith> and normalize the active ResourceDictionary
      previewNode.Remove( );
      string styleDictXaml = NormalizeResources(doc.ToString());

      // 4. Build one column per <d:PreviewTheme>
      for ( int i = 0; i < themes.Count; i++ )
      {
        var theme = themes[i];
        var themedStyleDoc = new XDocument( doc );
        var styleRoot = themedStyleDoc.Root;

        var border = new Border
        {
          Padding = new Thickness(16),
          Background = ParseBrush(theme.Bg)
        };

        // Load the referenced theme dictionary (e.g., Light.xaml / Dark.xaml)
        if ( !string.IsNullOrWhiteSpace( theme.Source ) )
        {
          string resolvedPath = Path.GetFullPath( Path.Combine( baseDir, theme.Source ) );
          if ( File.Exists( resolvedPath ) )
          {
            // Inject <ResourceDictionary.MergedDictionaries><ResourceDictionary Source="file:///..." /></ResourceDictionary.MergedDictionaries>
            var mergedProps = styleRoot.Element( WpfNs + "ResourceDictionary.MergedDictionaries" );
            if ( mergedProps == null )
            {
              mergedProps = new XElement( WpfNs + "ResourceDictionary.MergedDictionaries" );
              styleRoot.AddFirst( mergedProps );
            }

            mergedProps.AddFirst( new XElement( WpfNs + "ResourceDictionary",
              new XAttribute( "Source", new Uri( resolvedPath ).AbsoluteUri ) ) );
          }
        }

        // Now you don't even need to convert StaticResource -> DynamicResource!
        // Both BasedOn="{StaticResource ...}" and brush StaticResources resolve natively per column!
        string finalStyleXaml = themedStyleDoc.ToString( );
        border.Resources.MergedDictionaries.Add( (ResourceDictionary)XamlReader.Parse( finalStyleXaml ) );

        // Load the active Style dictionary being edited
        //border.Resources.MergedDictionaries.Add( (ResourceDictionary)XamlReader.Parse( styleDictXaml ) );

        // Instantiate the preview controls
        border.Child = (UIElement)XamlReader.Parse( contentXaml );

        yield return border;
      }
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

  }
}
