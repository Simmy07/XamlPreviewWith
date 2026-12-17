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
  /// <summary>
  /// Provides the Visual Studio package integration for XamlPreviewWith.
  /// </summary>
  /// <remarks>
  /// Registers the preview tool window and package commands.
  /// </remarks>
  [PackageRegistration( UseManagedResourcesOnly = true, AllowsBackgroundLoading = true )]
  [ProvideToolWindow( typeof( PreviewToolWindow.Pane ), Style = VsDockStyle.Tabbed, Window = EnvDTE.Constants.vsWindowKindSolutionExplorer )]
  [Guid( "45e731fe-9385-4ff6-9f1e-45bfb7d42982" )]
  [ProvideMenuResource( "Menus.ctmenu", 1 )]
  public sealed class XPWPackage : ToolkitPackage
  {
    /// <summary>
    /// Initializes the package on the main thread.
    /// </summary>
    /// <param name="cancellationToken">Propagates notification that initialization should be canceled.</param>
    /// <param name="progress">Reports package initialization progress.</param>
    /// <returns>A task that represents the asynchronous initialization operation.</returns>
    protected override async Task InitializeAsync( CancellationToken cancellationToken, IProgress<ServiceProgressData> progress )
    {
      await JoinableTaskFactory.SwitchToMainThreadAsync( cancellationToken );
      this.RegisterToolWindows( );
      await this.RegisterCommandsAsync( );
    }
  }

  /// <summary>
  /// Provides the XAML PreviewWith tool window.
  /// </summary>
  public class PreviewToolWindow : BaseToolWindow<PreviewToolWindow>
  {
    /// <summary>
    /// Gets the title for the specified tool window.
    /// </summary>
    /// <remarks>
    /// The title is "Xaml PreviewWith" regardless of the tool window identifier.
    /// </remarks>
    /// <param name="toolWindowId">The identifier of the tool window.</param>
    /// <returns>The title used for the tool window.</returns>
    public override string GetTitle( int toolWindowId ) => "Xaml PreviewWith";

    /// <summary>
    /// Gets the pane type.
    /// </summary>
    public override Type PaneType => typeof( Pane );

    /// <summary>
    /// Creates the framework element for the specified tool window.
    /// </summary>
    /// <param name="toolWindowId">The identifier of the tool window.</param>
    /// <param name="cancellationToken">A token that can cancel the asynchronous operation.</param>
    /// <returns>A task that represents the asynchronous creation operation.</returns>
    public override Task<FrameworkElement> CreateAsync( int toolWindowId, CancellationToken cancellationToken )
    {
      return Task.FromResult<FrameworkElement>( new XPWView( ) );
    }

    /// <summary>
    /// Represents the XAML preview tool window pane.
    /// </summary>
    /// <remarks>
    /// Initializes the pane with the image moniker for its icon.
    /// </remarks>
    [Guid( "359F3C58-218E-4C50-A5B8-BE4696E7EE5E" )]
    public class Pane : ToolkitToolWindowPane
    {
      /// <summary>
      /// Initializes a new instance of the Pane class.
      /// </summary>
      public Pane( )
      {
        BitmapImageMoniker = KnownMonikers.Image;
      }
    }
  }

  /// <summary>
  /// Opens the XAML preview tool window.
  /// </summary>
  [Command( "9e1699e3-5ab6-4cf1-bbfa-d2004f26c4d6", 0x0100 )]
  internal sealed class ShowPreviewWindowCommand : BaseCommand<ShowPreviewWindowCommand>
  {
    /// <summary>
    /// Shows the preview tool window.
    /// </summary>
    /// <param name="e">The event arguments associated with the command.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    protected override async Task ExecuteAsync( OleMenuCmdEventArgs e )
    {
      await PreviewToolWindow.ShowAsync( );
    }
  }
}