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
    /// <summary>
    /// The view model used by the view.
    /// </summary>
    private readonly XPWViewModel XPWViewModel;

    /// <summary>
    /// Gets or sets a value indicating whether the object is subscribed.
    /// </summary>
    private bool IsSubscribed;

    /// <summary>
    /// Initializes a new instance of the XPWView class.
    /// </summary>
    /// <remarks>
    /// Initializes component bindings and the view model, sets the data context, and registers load and unload handlers.
    /// </remarks>
    public XPWView( )
    {
      InitializeComponent( );
      XPWViewModel = new XPWViewModel( );
      DataContext = XPWViewModel;

      Loaded += OnLoaded;
      Unloaded += OnUnloaded;
    }

    /// <summary>
    /// Handles the event raised when the tool window is loaded.
    /// </summary>
    /// <param name="sender">The object that raised the event.</param>
    /// <param name="e">The event data.</param>
    private void OnLoaded( object sender, RoutedEventArgs e )
    {
      if ( IsSubscribed )
      {
        return;
      }

      IsSubscribed = true;
      Dispatcher.UnhandledException += OnDispatcherUnhandledException;

      VS.Events.DocumentEvents.Saved += XPWViewModel.OnDocumentSaved;
      VS.Events.WindowEvents.ActiveFrameChanged += XPWViewModel.OnActiveFrameChanged;
      VS.Events.BuildEvents.SolutionBuildDone += XPWViewModel.OnBuildDone;

      // Refresh immediately when the tool window becomes visible
      _ = XPWViewModel.RefreshPreviewAsync( );
    }

    /// <summary>
    /// Unsubscribes from document, window, build, and dispatcher events when the associated view is unloaded.
    /// </summary>
    /// <param name="sender">The object that raised the unloaded event.</param>
    /// <param name="e">The event data.</param>
    private void OnUnloaded( object sender, RoutedEventArgs e )
    {
      if ( !IsSubscribed )
      {
        return;
      }

      IsSubscribed = false;
      Dispatcher.UnhandledException -= OnDispatcherUnhandledException;

      VS.Events.DocumentEvents.Saved -= XPWViewModel.OnDocumentSaved;
      VS.Events.WindowEvents.ActiveFrameChanged -= XPWViewModel.OnActiveFrameChanged;
      VS.Events.BuildEvents.SolutionBuildDone -= XPWViewModel.OnBuildDone;
    }

    /// <summary>
    /// Handles unhandled dispatcher exceptions that originate from XAML parsing.
    /// </summary>
    /// <remarks>
    /// Sets the view model error message to the inner XAML parse exception message and marks the exception as handled.
    /// </remarks>
    /// <param name="sender">The source of the exception.</param>
    /// <param name="e">The event data that contains the exception.</param>
    private void OnDispatcherUnhandledException( object sender, DispatcherUnhandledExceptionEventArgs e )
    {
      if ( e.Exception is XamlParseException xamlEx )
      {
        var inner = xamlEx.InnerException ?? xamlEx;
        XPWViewModel.ErrorMessage = inner.Message;
        e.Handled = true;
      }
    }
  }
}