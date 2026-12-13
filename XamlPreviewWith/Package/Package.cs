using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Shell;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace ResourceDictionaryPreviewer
{
  [PackageRegistration( UseManagedResourcesOnly = true, AllowsBackgroundLoading = true )]
  [ProvideAutoLoad( VSConstants.UICONTEXT.ShellInitialized_string, PackageAutoLoadFlags.BackgroundLoad )]
  [ProvideToolWindow( typeof( PreviewToolWindow.Pane ), Style = VsDockStyle.Float )]
  [Guid( "45e731fe-9385-4ff6-9f1e-45bfb7d42982" )]
  [ProvideMenuResource("Menus.ctmenu", 1)]
  public sealed class PreviewerPackage : ToolkitPackage
  {
    protected override async Task InitializeAsync( CancellationToken cancellationToken, IProgress<ServiceProgressData> progress )
    {
      await JoinableTaskFactory.SwitchToMainThreadAsync( cancellationToken );
      this.RegisterToolWindows( );

      // Yield to ApplicationIdle so VS finishes creating its main window frame before ShowAsync() runs
      _ = System.Windows.Application.Current.Dispatcher.BeginInvoke(
        System.Windows.Threading.DispatcherPriority.ApplicationIdle,
        new Action( ( ) =>
        {
          _ = JoinableTaskFactory.RunAsync( async delegate
          {
            var pane = await PreviewToolWindow.ShowAsync( );
            VS.Events.DocumentEvents.Saved += _ => ((pane?.Content as RDPView)?.DataContext as RDPViewModel)?.NotifyDocumentSaved( );
            VS.Events.WindowEvents.ActiveFrameChanged += _ => ((pane?.Content as RDPView)?.DataContext as RDPViewModel)?.NotifyDocumentShown( );

            VS.Events.BuildEvents.SolutionBuildDone += succeeded =>
            {
              if ( succeeded )
              {
                // Re-runs RefreshPreviewAsync on the active XAML document with the newly compiled DLL
                ((pane?.Content as RDPView)?.DataContext as RDPViewModel)?.RefreshActiveDocument( );
              }
            };

          } );
        } ) );
        await RDPCommand.InitializeAsync(this);
    }
  }

  public class PreviewToolWindow : BaseToolWindow<PreviewToolWindow>
  {
    public override string GetTitle( int toolWindowId ) => "Resource Dictionary Viewer";

    public override Type PaneType => typeof( Pane );

    public override Task<FrameworkElement> CreateAsync( int toolWindowId, CancellationToken cancellationToken )
    {
      return Task.FromResult<FrameworkElement>( new RDPView( ) );
    }

    [Guid( "66666666-7777-8888-9999-000000000000" )]
    public class Pane : ToolkitToolWindowPane
    {
      public Pane( )
      {
        BitmapImageMoniker = KnownMonikers.Image;
      }
    }
  }
}