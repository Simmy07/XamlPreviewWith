using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Shell;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace XamlPreviewWith
{
  [PackageRegistration( UseManagedResourcesOnly = true, AllowsBackgroundLoading = true )]
  [ProvideToolWindow( typeof( PreviewToolWindow.Pane ), Style = VsDockStyle.Tabbed, Window = EnvDTE.Constants.vsWindowKindSolutionExplorer )]
  [Guid( "45e731fe-9385-4ff6-9f1e-45bfb7d42982" )]
  [ProvideMenuResource( "Menus.ctmenu", 1 )]
  public sealed class XPWPackage : ToolkitPackage
  {
    protected override async Task InitializeAsync( CancellationToken cancellationToken, IProgress<ServiceProgressData> progress )
    {
      await JoinableTaskFactory.SwitchToMainThreadAsync( cancellationToken );
      this.RegisterToolWindows( );
      await this.RegisterCommandsAsync( );
    }
  }

  public class PreviewToolWindow : BaseToolWindow<PreviewToolWindow>
  {
    public override string GetTitle( int toolWindowId ) => "Xaml PreviewWith";

    public override Type PaneType => typeof( Pane );

    public override Task<FrameworkElement> CreateAsync( int toolWindowId, CancellationToken cancellationToken )
    {
      return Task.FromResult<FrameworkElement>( new XPWView( ) );
    }

    [Guid( "359F3C58-218E-4C50-A5B8-BE4696E7EE5E" )]
    public class Pane : ToolkitToolWindowPane
    {
      public Pane( )
      {
        BitmapImageMoniker = KnownMonikers.Image;
      }
    }
  }

  [Command( "9e1699e3-5ab6-4cf1-bbfa-d2004f26c4d6", 0x0100 )]
  internal sealed class ShowPreviewWindowCommand : BaseCommand<ShowPreviewWindowCommand>
  {
    protected override async Task ExecuteAsync( OleMenuCmdEventArgs e )
    {
      await PreviewToolWindow.ShowAsync( );
    }
  }
}