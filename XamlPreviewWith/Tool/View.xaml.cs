using Microsoft.VisualStudio.Shell;
using System.Windows.Controls;

namespace ResourceDictionaryPreviewer
{
  /// <summary>
  /// Interaction logic for ResourceDictionaryViewerControl.
  /// </summary>
  public partial class RDPView : UserControl
  {
    /// <summary>
    /// Initializes a new instance of the <see cref="RDPView"/> class.
    /// </summary>
    public RDPView( )
    {
      this.InitializeComponent( );
      this.DataContext = new RDPViewModel( );
      
      Loaded += ( s, e ) => Dispatcher.UnhandledException += OnDispatcherUnhandledException;
      Unloaded += ( s, e ) => Dispatcher.UnhandledException -= OnDispatcherUnhandledException;
    }

    private void OnDispatcherUnhandledException( object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e )
    {
      if ( e.Exception is System.Windows.Markup.XamlParseException xamlEx && DataContext is RDPViewModel vm )
      {
        var inner = xamlEx.InnerException ?? xamlEx;
        vm.ErrorMessage = inner.Message;
        e.Handled = true; // Prevents VS from crashing or showing an unhandled exception dialog
      }
    }

  }
}