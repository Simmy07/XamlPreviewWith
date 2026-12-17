using Community.VisualStudio.Toolkit;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace XamlPreviewWith
{
  /// <summary>
  /// Provides preview state and XAML parsing behavior for the active document.
  /// </summary>
  /// <remarks>
  /// Keeps the current preview when the active document is not XAML and exposes parsing failures through the view model.
  /// </remarks>
  public class XPWViewModel : BindableBase
  {
    #region Parse Events

    /// <summary>
    /// Parses the active document when a saved file is a XAML document.
    /// </summary>
    /// <param name="filePath">The full path of the saved file.</param>
    internal void OnDocumentSaved( string filePath )
    {
      ThreadHelper.ThrowIfNotOnUIThread( );

      if ( !string.IsNullOrEmpty( filePath ) && filePath.EndsWith( ".xaml", StringComparison.OrdinalIgnoreCase ) )
      {
        ParseActiveDocument( );
      }
    }

    /// <summary>
    /// Handles a change to the active frame.
    /// </summary>
    /// <param name="args">The event data describing the active frame change.</param>
    internal void OnActiveFrameChanged( ActiveFrameChangeEventArgs args )
    {
      ThreadHelper.ThrowIfNotOnUIThread( );

      ParseActiveDocument( );
    }

    /// <summary>
    /// Processes the active document after a build completes.
    /// </summary>
    /// <param name="obj">A value indicating whether the build completed successfully.</param>
    internal void OnBuildDone( bool obj )
    {
      ThreadHelper.ThrowIfNotOnUIThread( );

      ParseActiveDocument( );
    }

    /// <summary>
    /// Refreshes the preview by parsing the active document.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    internal async Task RefreshPreviewAsync( )
    {
      await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync( );

      ParseActiveDocument( );
    }

    #endregion

    #region Parsing

    /// <summary>
    /// Gets the collection of framework elements used for preview.
    /// </summary>
    public ObservableCollection<HeaderedPreviewItem> PreviewElements { get; } = new ObservableCollection<HeaderedPreviewItem>( );

    /// <summary>
    /// Gets or sets the error message.
    /// </summary>
    public string ErrorMessage
    {
      get => _errorMessage;
      set => SetProperty( ref _errorMessage, value );
    }
    private string _errorMessage = null;

    /// <summary>
    /// Parses the active XAML document and updates the preview elements.
    /// </summary>
    /// <remarks>
    /// Ignores documents that are not XAML and reports parsing errors through the view model.
    /// </remarks>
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
          var previewElements = PreviewGenerator.ParsePreview(xamlstring, fullName, ownerAssemblyName).ToArray();

          PreviewElements.Clear( );
          foreach ( var element in previewElements )
          {
            PreviewElements.Add( element );
          }
        }
      }
      catch ( Exception e )
      {
        var inner = e;
        while ( inner.InnerException != null )
        {
          inner = inner.InnerException;
        }

        ErrorMessage = $"{inner.GetType( ).Name}: {inner.Message}";
      }
    }

    #endregion
  }
}
