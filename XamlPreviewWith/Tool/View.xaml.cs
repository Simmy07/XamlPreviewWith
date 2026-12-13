using Community.VisualStudio.Toolkit;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;

namespace XamlPreviewWith
{
  /// <summary>
  /// Interaction logic for XPWView.
  /// </summary>
  public partial class XPWView : UserControl
  {
    private readonly XPWViewModel _viewModel;
    private bool _isSubscribed;

    public XPWView( )
    {
      InitializeComponent( );
      _viewModel = new XPWViewModel( );
      DataContext = _viewModel;

      Loaded += OnLoaded;
      Unloaded += OnUnloaded;
    }

    private void OnLoaded( object sender, RoutedEventArgs e )
    {
      if ( _isSubscribed )
        return;

      _isSubscribed = true;
      Dispatcher.UnhandledException += OnDispatcherUnhandledException;

      VS.Events.DocumentEvents.Saved += _viewModel.OnDocumentSaved;
      VS.Events.WindowEvents.ActiveFrameChanged += _viewModel.OnActiveFrameChanged;
      VS.Events.BuildEvents.SolutionBuildDone += _viewModel.OnBuildDone;

      // Refresh immediately when the tool window becomes visible
      _ = _viewModel.RefreshPreviewAsync( );
    }

    private void OnUnloaded( object sender, RoutedEventArgs e )
    {
      if ( !_isSubscribed )
        return;

      _isSubscribed = false;
      Dispatcher.UnhandledException -= OnDispatcherUnhandledException;

      VS.Events.DocumentEvents.Saved -= _viewModel.OnDocumentSaved;
      VS.Events.WindowEvents.ActiveFrameChanged -= _viewModel.OnActiveFrameChanged;
      VS.Events.BuildEvents.SolutionBuildDone -= _viewModel.OnBuildDone;
    }

    private void OnDispatcherUnhandledException( object sender, DispatcherUnhandledExceptionEventArgs e )
    {
      if ( e.Exception is XamlParseException xamlEx )
      {
        var inner = xamlEx.InnerException ?? xamlEx;
        _viewModel.ErrorMessage = inner.Message;
        e.Handled = true;
      }
    }
  }
}